using DiscordBotLib.Models;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のスラッシュコマンド。遅延応答・応答・追加のメッセージを記録する。
    /// </summary>
    public sealed class FakeSlashCommandContext : ISlashCommandContext
    {
        private readonly object _lock = new object();

        public string CommandName { get; init; } = "reset";

        public IReadOnlyDictionary<string, object?> Options { get; init; } = new Dictionary<string, object?>();

        public ulong GuildId { get; init; } = 10;

        public string GuildName { get; init; } = "テストサーバー";

        public ulong ChannelId { get; init; } = 100;

        public ulong? ParentChannelId { get; init; }

        public string? ChannelName { get; init; } = "general";

        public string Location => $"{GuildName}#{ChannelName}";

        public ulong UserId { get; init; } = 500;

        public string UserDisplayName { get; init; } = "たろう";

        public IReadOnlyList<ulong> UserRoleIds { get; init; } = Array.Empty<ulong>();

        public bool IsUserAdministrator { get; init; }

        public bool HasResponded { get; private set; }

        /// <summary>呼び出しの記録（例: <c>Defer:ephemeral</c>、<c>Respond:public:本文</c>）。</summary>
        public List<string> Calls { get; } = new List<string>();

        /// <summary>設定すると、応答（遅延応答・応答・追加のメッセージ）でこの例外を投げる。</summary>
        public Exception? ResponseException { get; set; }

        public Task DeferAsync(bool ephemeral, CancellationToken cancellationToken = default)
            => Record($"Defer:{Visibility(ephemeral)}");

        public Task RespondAsync(string text, bool ephemeral, CancellationToken cancellationToken = default)
            => Record($"Respond:{Visibility(ephemeral)}:{text}");

        public Task FollowupAsync(string text, bool ephemeral, CancellationToken cancellationToken = default)
            => Record($"Followup:{Visibility(ephemeral)}:{text}");

        private static string Visibility(bool ephemeral) => ephemeral ? "ephemeral" : "public";

        private Task Record(string call)
        {
            if (ResponseException is not null)
            {
                return Task.FromException(ResponseException);
            }
            lock (_lock)
            {
                Calls.Add(call);
                HasResponded = true;
            }
            return Task.CompletedTask;
        }
    }
}
