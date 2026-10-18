using DiscordBotLib.Models;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用の受信メッセージ。送信した内容と、入力中表示の状態を記録する。
    /// </summary>
    public sealed class FakeIncomingMessage : IIncomingMessage
    {
        private readonly object _lock = new object();
        private int _typingDepth;

        public ulong MessageId { get; init; } = 1;

        public ulong ChannelId { get; init; } = 100;

        public bool IsDirectMessage { get; init; }

        public ulong? GuildId { get; init; }

        public ulong? ParentChannelId { get; init; }

        public IReadOnlyList<ulong> AuthorRoleIds { get; init; } = Array.Empty<ulong>();

        public bool IsAuthorAdministrator { get; init; }

        public string? GuildName { get; init; } = "テストサーバー";

        public string? ChannelName { get; init; } = "general";

        public string Location => IsDirectMessage ? "DM" : $"{GuildName}#{ChannelName}";

        public ulong AuthorId { get; init; } = 500;

        public string AuthorDisplayName { get; init; } = "たろう";

        public string Content { get; init; } = "こんにちは";

        /// <summary>送信した本文の記録。</summary>
        public List<string> Sent { get; } = new List<string>();

        /// <summary>送信時の処理（null の場合は記録するだけ）。例外を投げると送信失敗を再現できる。</summary>
        public Func<string, CancellationToken, Task>? OnSend { get; set; }

        /// <summary>入力中表示を開始した回数。</summary>
        public int TypingStartedCount { get; private set; }

        /// <summary>現在、入力中表示が有効かどうか。</summary>
        public bool IsTyping
        {
            get { lock (_lock) { return _typingDepth > 0; } }
        }

        public IDisposable EnterTypingState()
        {
            lock (_lock)
            {
                TypingStartedCount++;
                _typingDepth++;
            }

            return new TypingScope(this);
        }

        public async Task SendResponseAsync(string text, CancellationToken cancellationToken = default)
        {
            if (OnSend != null)
            {
                await OnSend(text, cancellationToken);
            }

            lock (_lock)
            {
                Sent.Add(text);
            }
        }

        private sealed class TypingScope : IDisposable
        {
            private FakeIncomingMessage? _owner;

            public TypingScope(FakeIncomingMessage owner) => _owner = owner;

            public void Dispose()
            {
                FakeIncomingMessage? owner = Interlocked.Exchange(ref _owner, null);
                if (owner != null)
                {
                    lock (owner._lock)
                    {
                        owner._typingDepth--;
                    }
                }
            }
        }
    }
}
