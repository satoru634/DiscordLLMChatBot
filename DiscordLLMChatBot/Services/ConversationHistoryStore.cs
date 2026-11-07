using OllamaLib.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="IConversationHistoryStore"/> の実装。履歴はメモリ上にのみ保持し、アプリを終了すると消える（仕様 2.3）。
    /// </summary>
    public sealed class ConversationHistoryStore : IConversationHistoryStore
    {
        /// <summary>保持件数の最小値（仕様 3.4）。</summary>
        public const int MinMaxCount = 1;

        /// <summary>保持件数の最大値（仕様 3.4）。</summary>
        public const int MaxMaxCount = 100;

        /// <summary>保持件数の既定値（仕様 3.4。10 往復）。</summary>
        public const int DefaultMaxCount = 20;

        private readonly object _lock = new object();
        private readonly Dictionary<ulong, List<ChatMessage>> _histories = new Dictionary<ulong, List<ChatMessage>>();

        /// <summary>消去のたびに増やす通し番号。</summary>
        private long _clearCounter;

        /// <summary>チャンネルごとの、最後に消去したときの通し番号。</summary>
        private readonly Dictionary<ulong, long> _clearedAt = new Dictionary<ulong, long>();

        /// <summary>すべてのチャンネルを最後に消去したときの通し番号。</summary>
        private long _allClearedAt;

        /// <inheritdoc />
        public long GetVersion(ulong channelId)
        {
            lock (_lock)
            {
                return GetVersionCore(channelId);
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<ChatMessage> GetHistory(ulong channelId, int maxCount)
        {
            ValidateMaxCount(maxCount);
            lock (_lock)
            {
                if (!_histories.TryGetValue(channelId, out List<ChatMessage>? history))
                {
                    return Array.Empty<ChatMessage>();
                }

                return history.Skip(Math.Max(0, history.Count - maxCount)).ToArray();
            }
        }

        /// <inheritdoc />
        public bool AddExchange(ulong channelId, ChatMessage userMessage, ChatMessage assistantMessage, int maxCount, long? expectedVersion = null)
        {
            ArgumentNullException.ThrowIfNull(userMessage);
            ArgumentNullException.ThrowIfNull(assistantMessage);
            if (userMessage.Role != ChatRole.User)
            {
                throw new ArgumentException("userMessage の役割は User である必要があります。", nameof(userMessage));
            }

            if (assistantMessage.Role != ChatRole.Assistant)
            {
                throw new ArgumentException("assistantMessage の役割は Assistant である必要があります。", nameof(assistantMessage));
            }

            ValidateMaxCount(maxCount);
            lock (_lock)
            {
                if (expectedVersion is long version && version != GetVersionCore(channelId))
                {
                    // 応答の生成中に履歴が消去された
                    return false;
                }

                if (!_histories.TryGetValue(channelId, out List<ChatMessage>? history))
                {
                    history = new List<ChatMessage>();
                    _histories[channelId] = history;
                }

                history.Add(userMessage);
                history.Add(assistantMessage);
                if (history.Count > maxCount)
                {
                    history.RemoveRange(0, history.Count - maxCount);
                }

                return true;
            }
        }

        /// <inheritdoc />
        public void Clear(ulong channelId)
        {
            lock (_lock)
            {
                _histories.Remove(channelId);
                _clearedAt[channelId] = ++_clearCounter;
            }
        }

        /// <inheritdoc />
        public void ClearAll()
        {
            lock (_lock)
            {
                _histories.Clear();
                _clearedAt.Clear();
                _allClearedAt = ++_clearCounter;
            }
        }

        /// <inheritdoc />
        public void ClearAllExcept(IReadOnlyCollection<ulong> keepChannelIds)
        {
            ArgumentNullException.ThrowIfNull(keepChannelIds);
            lock (_lock)
            {
                foreach (ulong channelId in _histories.Keys.Where(id => !keepChannelIds.Contains(id)).ToArray())
                {
                    _histories.Remove(channelId);
                    _clearedAt[channelId] = ++_clearCounter;
                }
            }
        }

        /// <summary>
        /// 履歴の版を返す（ロックの中で呼ぶこと）。チャンネルの消去・全体の消去のうち、新しいほうの通し番号。
        /// </summary>
        private long GetVersionCore(ulong channelId)
        {
            long channelCleared = _clearedAt.TryGetValue(channelId, out long value) ? value : 0;
            return Math.Max(channelCleared, _allClearedAt);
        }

        /// <summary>
        /// 保持件数が範囲内か検証する。
        /// </summary>
        private static void ValidateMaxCount(int maxCount)
        {
            if (maxCount is < MinMaxCount or > MaxMaxCount)
            {
                throw new ArgumentOutOfRangeException(nameof(maxCount), maxCount, null);
            }
        }
    }
}
