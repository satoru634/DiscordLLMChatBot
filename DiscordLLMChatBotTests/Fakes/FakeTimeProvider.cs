namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// 現在時刻とタイムゾーンを固定・変更できるテスト用の <see cref="TimeProvider"/>。
    /// 既定のタイムゾーンは日本標準時（UTC+9）。
    /// </summary>
    public sealed class FakeTimeProvider : TimeProvider
    {
        private static readonly TimeZoneInfo Jst =
            TimeZoneInfo.CreateCustomTimeZone("Test JST", TimeSpan.FromHours(9), "Test JST", "Test JST");

        private readonly TimeZoneInfo _localTimeZone;

        /// <summary>現在時刻（UTC）。</summary>
        public DateTimeOffset UtcNow { get; set; }

        /// <summary>
        /// ローカル時刻（タイムゾーンのオフセット付き）で現在時刻を指定して初期化する。
        /// </summary>
        public FakeTimeProvider(DateTimeOffset localNow, TimeZoneInfo? localTimeZone = null)
        {
            UtcNow = localNow.ToUniversalTime();
            _localTimeZone = localTimeZone ?? Jst;
        }

        /// <inheritdoc />
        public override TimeZoneInfo LocalTimeZone => _localTimeZone;

        /// <inheritdoc />
        public override DateTimeOffset GetUtcNow() => UtcNow;

        /// <summary>現在時刻を進める。</summary>
        public void Advance(TimeSpan delta) => UtcNow += delta;
    }
}
