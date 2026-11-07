using System.Globalization;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Resources;

namespace DiscordLLMChatBot.Services.Commands
{
    /// <summary>
    /// <c>/reset</c>: 実行したチャンネル（スレッドの中ではそのスレッド）の会話履歴を消去する（仕様 7.2.2）。
    /// </summary>
    public sealed class ResetCommandHandler : ISlashCommandHandler
    {
        private readonly IConversationHistoryStore _historyStore;

        /// <param name="historyStore">会話履歴</param>
        public ResetCommandHandler(IConversationHistoryStore historyStore)
        {
            _historyStore = historyStore ?? throw new ArgumentNullException(nameof(historyStore));
        }

        /// <inheritdoc />
        public string Name => BuiltInPermissions.ResetCommand;

        /// <inheritdoc />
        public SlashCommandDefinition GetDefinition(CultureInfo culture)
            => new SlashCommandDefinition(Name, Strings.Get("Command_Reset_Description", culture));

        /// <inheritdoc />
        public async Task ExecuteAsync(ISlashCommandContext context, CultureInfo culture, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);

            // 生成中の応答は、版が変わるため履歴に追加されない（IConversationHistoryStore.GetVersion）
            _historyStore.Clear(context.ChannelId);
            await context.RespondAsync(Strings.Get("Command_Reset_Done", culture), ephemeral: true, cancellationToken);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<AutocompleteChoice>> GetAutocompleteChoicesAsync(
            IAutocompleteContext context, CultureInfo culture, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<AutocompleteChoice>>(Array.Empty<AutocompleteChoice>());
    }
}
