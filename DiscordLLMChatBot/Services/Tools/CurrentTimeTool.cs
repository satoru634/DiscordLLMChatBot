using System.Globalization;
using System.Text.Json;
using DiscordLLMChatBot.Resources;
using OllamaLib.Models;

namespace DiscordLLMChatBot.Services.Tools
{
    /// <summary>
    /// 組み込みツール <c>get_current_time</c>: 現在の日時（ボットを動かしている PC のローカル時刻）とタイムゾーンを返す（仕様 7.4.3）。
    /// </summary>
    public sealed class CurrentTimeTool : IChatTool
    {
        private readonly TimeProvider _timeProvider;

        /// <param name="timeProvider">現在時刻とタイムゾーンの取得元（null の場合は <see cref="TimeProvider.System"/>）</param>
        public CurrentTimeTool(TimeProvider? timeProvider = null)
        {
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        /// <inheritdoc />
        public string Name => BuiltInPermissions.CurrentTimeTool;

        /// <inheritdoc />
        public ToolDefinition GetDefinition(CultureInfo culture)
            => new ToolDefinition(Name, Strings.Get("Tool_CurrentTime_Description", culture));

        /// <inheritdoc />
        public Task<string> ExecuteAsync(JsonElement arguments, CultureInfo culture, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(culture);

            // 引数はないため、LLM が何か指定していても無視する
            TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
            DateTimeOffset now = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), timeZone);
            return Task.FromResult(Format(now, timeZone, culture));
        }

        /// <summary>
        /// 結果の文字列を作る（仕様 7.4.3）。1 行目は日時（ISO 8601 と表示言語の形）、2 行目はタイムゾーン。
        /// </summary>
        /// <param name="now">現在の日時（ローカル時刻）</param>
        /// <param name="timeZone">ローカルのタイムゾーン</param>
        /// <param name="culture">表示言語</param>
        public static string Format(DateTimeOffset now, TimeZoneInfo timeZone, CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(timeZone);
            ArgumentNullException.ThrowIfNull(culture);

            string iso = now.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
            string local = now.ToString("D", culture) + " " + now.ToString("T", culture);
            return Strings.Format("Tool_CurrentTime_DateTime", culture, iso, local)
                + "\n"
                + Strings.Format("Tool_CurrentTime_TimeZone", culture, timeZone.Id, FormatOffset(now.Offset));
        }

        /// <summary>UTC からのずれを <c>UTC+09:00</c> の形にする。</summary>
        private static string FormatOffset(TimeSpan offset)
        {
            string sign = offset < TimeSpan.Zero ? "-" : "+";
            return "UTC" + sign + offset.Duration().ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        }
    }
}
