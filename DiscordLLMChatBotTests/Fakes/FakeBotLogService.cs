using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のログサービス。ファイルには書かず、記録したログをメモリ上に保持する。
    /// </summary>
    public sealed class FakeBotLogService : IBotLogService
    {
        private readonly object _lock = new object();
        private readonly List<BotLogEntry> _entries = new List<BotLogEntry>();

        /// <summary>true の場合、書き込みのたびに IOException を投げる。</summary>
        public bool ThrowOnWrite { get; set; }

        /// <summary>DeleteExpiredLogs が返す削除件数。</summary>
        public int DeletedCountToReturn { get; set; }

        /// <summary>DeleteExpiredLogs の処理（例外を投げると削除の失敗を再現できる）。null の場合は <see cref="DeletedCountToReturn"/> を返す。</summary>
        public Func<int, int>? OnDeleteExpiredLogs { get; set; }

        /// <summary>DeleteExpiredLogs に渡された保持日数の記録。</summary>
        public List<int> DeleteExpiredLogsCalls { get; } = new List<int>();

        /// <summary>GetAvailableDates が返す日付（null の場合は空）。</summary>
        public List<DateOnly>? AvailableDates { get; set; }

        /// <summary>ReadAsync の処理（null の場合は、記録したログのうち指定した日付のものを返す）。</summary>
        public Func<DateOnly, Task<IReadOnlyList<BotLogEntry>>>? OnRead { get; set; }

        /// <summary>ReadAsync に渡された日付の記録。</summary>
        public List<DateOnly> ReadCalls { get; } = new List<DateOnly>();

        /// <summary>
        /// ファイルには書かず、ログを記録したことにして EntryWritten を発生させる（日時を指定できる）。
        /// </summary>
        public BotLogEntry Raise(DateTimeOffset timestamp, BotLogKind kind, string message)
        {
            BotLogEntry entry = new BotLogEntry(timestamp, kind, message);
            lock (_lock)
            {
                _entries.Add(entry);
            }

            EntryWritten?.Invoke(this, entry);
            return entry;
        }

        public event EventHandler<BotLogEntry>? EntryWritten;

        /// <summary>記録したログのコピー。</summary>
        public IReadOnlyList<BotLogEntry> Entries
        {
            get { lock (_lock) { return _entries.ToArray(); } }
        }

        public Task<BotLogEntry> WriteAsync(
            BotLogKind kind, string message, string? location = null, string? author = null, string? model = null, string? errorDetail = null,
            BotLogToolInfo? tool = null)
        {
            if (ThrowOnWrite)
            {
                throw new System.IO.IOException("ログの書き込みに失敗しました（テスト）");
            }

            BotLogEntry entry = new BotLogEntry(DateTimeOffset.Now, kind, message, location, author, model, errorDetail, tool);
            lock (_lock)
            {
                _entries.Add(entry);
            }

            EntryWritten?.Invoke(this, entry);
            return Task.FromResult(entry);
        }

        public IReadOnlyList<DateOnly> GetAvailableDates()
            => (IReadOnlyList<DateOnly>?)AvailableDates?.ToArray() ?? Array.Empty<DateOnly>();

        public Task<IReadOnlyList<BotLogEntry>> ReadAsync(DateOnly date, CancellationToken cancellationToken = default)
        {
            ReadCalls.Add(date);
            if (OnRead != null)
            {
                return OnRead(date);
            }

            return Task.FromResult<IReadOnlyList<BotLogEntry>>(
                Entries.Where(e => DateOnly.FromDateTime(e.Timestamp.DateTime) == date).ToArray());
        }

        public int DeleteExpiredLogs(int retentionDays)
        {
            DeleteExpiredLogsCalls.Add(retentionDays);
            return OnDeleteExpiredLogs != null ? OnDeleteExpiredLogs(retentionDays) : DeletedCountToReturn;
        }
    }
}
