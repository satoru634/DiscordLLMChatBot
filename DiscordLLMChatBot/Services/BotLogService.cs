using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="IBotLogService"/> の実装。ログを <c>&lt;ログディレクトリ&gt;/yyyy-MM-dd.jsonl</c> に保存する（仕様 4.2）。
    /// </summary>
    public sealed class BotLogService : IBotLogService
    {
        /// <summary>ログファイル名の日付部分の書式。</summary>
        private const string DateFormat = "yyyy-MM-dd";

        /// <summary>ログファイルの拡張子。</summary>
        private const string Extension = ".jsonl";

        /// <summary>保持日数の最小値。</summary>
        public const int MinRetentionDays = 1;

        /// <summary>保持日数の最大値。</summary>
        public const int MaxRetentionDays = 365;

        /// <summary>保持日数の既定値（仕様 3.4）。</summary>
        public const int DefaultRetentionDays = 30;

        /// <summary>
        /// JSON のオプション。1 行に収めるためインデントせず、日本語をエスケープせず、null の項目は出力しない。
        /// </summary>
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
            Converters = { new JsonStringEnumConverter() },
        };

        /// <summary>BOM なしの UTF-8。</summary>
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        private readonly string _logDirectory;
        private readonly TimeProvider _timeProvider;
        private readonly SemaphoreSlim _writeLock = new SemaphoreSlim(1, 1);

        /// <inheritdoc />
        public event EventHandler<BotLogEntry>? EntryWritten;

        /// <summary>
        /// ログディレクトリと時刻の取得元を指定して初期化する。
        /// </summary>
        /// <param name="logDirectory">ログディレクトリ（存在しない場合は最初の書き込み時に作成する）</param>
        /// <param name="timeProvider">時刻の取得元（null の場合はシステム時刻。テストでの差し替え用）</param>
        public BotLogService(string logDirectory, TimeProvider? timeProvider = null)
        {
            _logDirectory = logDirectory;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        /// <summary>
        /// 例外を、ログのエラー詳細用の文字列（例外の種類とメッセージ。内部例外も含む）に整形する。
        /// </summary>
        /// <param name="exception">例外</param>
        /// <returns><c>種類: メッセージ ---&gt; 内部例外の種類: メッセージ</c> の形式の文字列</returns>
        public static string FormatException(Exception exception)
        {
            StringBuilder builder = new StringBuilder();
            for (Exception? current = exception; current != null; current = current.InnerException)
            {
                if (builder.Length > 0)
                {
                    builder.Append(" ---> ");
                }

                builder.Append(current.GetType().FullName).Append(": ").Append(current.Message);
            }

            return builder.ToString();
        }

        /// <inheritdoc />
        public async Task<BotLogEntry> WriteAsync(
            BotLogKind kind, string message,
            string? location = null, string? author = null, string? model = null, string? errorDetail = null,
            BotLogToolInfo? tool = null)
        {
            BotLogEntry entry;
            await _writeLock.WaitAsync();
            try
            {
                // 日時はロックの中で取得し、ファイル内の行の順序と日時の順序をそろえる
                entry = new BotLogEntry(_timeProvider.GetLocalNow(), kind, message, location, author, model, errorDetail, tool);
                string line = JsonSerializer.Serialize(entry, JsonOptions) + "\n";

                Directory.CreateDirectory(_logDirectory);
                string path = GetFilePath(DateOnly.FromDateTime(entry.Timestamp.DateTime));
                await using FileStream stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
                byte[] bytes = Utf8NoBom.GetBytes(line);
                await stream.WriteAsync(bytes);
            }
            finally
            {
                _writeLock.Release();
            }

            EntryWritten?.Invoke(this, entry);
            return entry;
        }

        /// <inheritdoc />
        public IReadOnlyList<DateOnly> GetAvailableDates()
        {
            return EnumerateLogFiles()
                .Select(file => file.Date)
                .OrderByDescending(date => date)
                .ToList();
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<BotLogEntry>> ReadAsync(DateOnly date, CancellationToken cancellationToken = default)
        {
            string path = GetFilePath(date);
            List<BotLogEntry> entries = new List<BotLogEntry>();
            if (!File.Exists(path))
            {
                return entries;
            }

            // 書き込み中のファイルも読めるよう、書き込みの共有を許可して開く
            await using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new StreamReader(stream, Utf8NoBom);
            while (await reader.ReadLineAsync(cancellationToken) is string line)
            {
                BotLogEntry? entry = TryParse(line);
                if (entry != null)
                {
                    entries.Add(entry);
                }
            }

            return entries;
        }

        /// <inheritdoc />
        public int DeleteExpiredLogs(int retentionDays)
        {
            if (retentionDays is < MinRetentionDays or > MaxRetentionDays)
            {
                throw new ArgumentOutOfRangeException(nameof(retentionDays), retentionDays, null);
            }

            DateOnly today = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
            DateOnly threshold = today.AddDays(-retentionDays);
            int deleted = 0;
            foreach ((string path, DateOnly date) in EnumerateLogFiles())
            {
                if (date < threshold)
                {
                    File.Delete(path);
                    deleted++;
                }
            }

            return deleted;
        }

        /// <summary>
        /// 指定した日付のログファイルのパスを返す。
        /// </summary>
        private string GetFilePath(DateOnly date)
        {
            return Path.Combine(_logDirectory, date.ToString(DateFormat, CultureInfo.InvariantCulture) + Extension);
        }

        /// <summary>
        /// ログディレクトリ内の、ファイル名が <c>yyyy-MM-dd.jsonl</c> の形式のファイルを列挙する。
        /// </summary>
        private IEnumerable<(string Path, DateOnly Date)> EnumerateLogFiles()
        {
            if (!Directory.Exists(_logDirectory))
            {
                yield break;
            }

            foreach (string path in Directory.EnumerateFiles(_logDirectory, "*" + Extension))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                if (Path.GetExtension(path) == Extension
                    && DateOnly.TryParseExact(name, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
                {
                    yield return (path, date);
                }
            }
        }

        /// <summary>
        /// 1 行を解釈する。空行や JSON として解釈できない行、必須項目がない行は null を返す。
        /// </summary>
        private static BotLogEntry? TryParse(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return null;
            }

            try
            {
                BotLogEntry? entry = JsonSerializer.Deserialize<BotLogEntry>(line, JsonOptions);
                return entry?.Message == null ? null : entry;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
