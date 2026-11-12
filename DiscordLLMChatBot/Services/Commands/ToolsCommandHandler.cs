using System.Globalization;
using System.Text;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;
using DiscordLLMChatBot.Services.Tools;

namespace DiscordLLMChatBot.Services.Commands
{
    /// <summary>
    /// <c>/tools</c>: 実行したチャンネルで、実行した人が使えるツールの一覧を表示する（仕様 7.2.2）。
    /// </summary>
    public sealed class ToolsCommandHandler : ISlashCommandHandler
    {
        private readonly IToolService _toolService;
        private readonly IModelCapabilityCache _capabilityCache;
        private readonly Func<string> _getModel;

        /// <param name="toolService">ツールの一覧と権限による絞り込み</param>
        /// <param name="capabilityCache">モデルがツールに対応しているかどうかの確認</param>
        /// <param name="getModel">使用中のモデル名を返す関数</param>
        public ToolsCommandHandler(IToolService toolService, IModelCapabilityCache capabilityCache, Func<string> getModel)
        {
            _toolService = toolService ?? throw new ArgumentNullException(nameof(toolService));
            _capabilityCache = capabilityCache ?? throw new ArgumentNullException(nameof(capabilityCache));
            _getModel = getModel ?? throw new ArgumentNullException(nameof(getModel));
        }

        /// <inheritdoc />
        public string Name => BuiltInPermissions.ToolsCommand;

        /// <inheritdoc />
        public SlashCommandDefinition GetDefinition(CultureInfo culture)
            => new SlashCommandDefinition(Name, Strings.Get("Command_Tools_Description", culture));

        /// <inheritdoc />
        public async Task ExecuteAsync(ISlashCommandContext context, CultureInfo culture, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);

            // 発言したときに LLM に渡すものと同じ条件で絞り込む（スレッドは親チャンネルで判定する。仕様 7.5.2）
            IReadOnlyList<IChatTool> tools = _toolService.GetAvailableTools(PermissionContext.From(context));
            if (tools.Count == 0)
            {
                await context.RespondAsync(Strings.Get("Command_Tools_None", culture), ephemeral: true, cancellationToken);
                return;
            }

            // モデルの機能の確認に時間がかかることがあるため、先に遅延応答を返す（仕様 7.2.4）
            await context.DeferAsync(ephemeral: true, cancellationToken);

            StringBuilder text = new StringBuilder(Strings.Get("Command_Tools_Available", culture));
            foreach (IChatTool tool in tools)
            {
                string description = tool.GetDefinition(culture).Description;
                text.Append('\n').Append("- `").Append(tool.Name).Append('`');
                if (!string.IsNullOrWhiteSpace(description))
                {
                    text.Append(": ").Append(description.Trim());
                }
            }

            string model = _getModel();
            if (!string.IsNullOrWhiteSpace(model) && !await _capabilityCache.SupportsToolsAsync(model, cancellationToken))
            {
                text.Append("\n\n").Append(Strings.Format("Command_Tools_ModelUnsupported", culture, model));
            }

            await context.RespondAsync(text.ToString(), ephemeral: true, cancellationToken);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<AutocompleteChoice>> GetAutocompleteChoicesAsync(
            IAutocompleteContext context, CultureInfo culture, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<AutocompleteChoice>>(Array.Empty<AutocompleteChoice>());
    }
}
