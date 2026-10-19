using DiscordBotLib.Models;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のオートコンプリートの問い合わせ。返した候補を記録する。
    /// </summary>
    public sealed class FakeAutocompleteContext : IAutocompleteContext
    {
        public string CommandName { get; init; } = "model";

        public string OptionName { get; init; } = "name";

        public string CurrentValue { get; init; } = string.Empty;

        public ulong GuildId { get; init; } = 10;

        public ulong ChannelId { get; init; } = 100;

        public ulong? ParentChannelId { get; init; }

        public ulong UserId { get; init; } = 500;

        public IReadOnlyList<ulong> UserRoleIds { get; init; } = Array.Empty<ulong>();

        public bool IsUserAdministrator { get; init; }

        /// <summary>返した候補（まだ返していなければ null）。</summary>
        public IReadOnlyList<AutocompleteChoice>? RespondedChoices { get; private set; }

        public Task RespondAsync(IReadOnlyList<AutocompleteChoice> choices, CancellationToken cancellationToken = default)
        {
            RespondedChoices = choices;
            return Task.CompletedTask;
        }
    }
}
