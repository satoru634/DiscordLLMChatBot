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

        public event EventHandler<BotLogEntry>? EntryWritten;

        /// <summary>記録したログのコピー。</summary>
        public IReadOnlyList<BotLogEntry> Entries
        {
            get { lock (_lock) { return _entries.ToArray(); } }
        }

        public Task<BotLogEntry> WriteAsync(
            BotLogKind kind, string message, string? location = null, string? author = null, string? model = null, string? errorDetail = null)
        {
            if (ThrowOnWrite)
            {
                throw new System.IO.IOException("ログの書き込みに失敗しました（テスト）");
            }

            BotLogEntry entry = new BotLogEntry(DateTimeOffset.Now, kind, message, location, author, model, errorDetail);
            lock (_lock)
            {
                _entries.Add(entry);
            }

            EntryWritten?.Invoke(this, entry);
            return Task.FromResult(entry);
        }

        public IReadOnlyList<DateOnly> GetAvailableDates() => Array.Empty<DateOnly>();

        public Task<IReadOnlyList<BotLogEntry>> ReadAsync(DateOnly date, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BotLogEntry>>(Entries);

        public int DeleteExpiredLogs(int retentionDays) => 0;
    }
}
