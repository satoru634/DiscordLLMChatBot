using System.Globalization;
using System.Text;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;

namespace DiscordLLMChatBot.Services.Commands
{
    /// <summary>
    /// <c>/preset</c>: 実行したチャンネル（スレッドの中ではそのスレッド）のプリセットを表示・切り替える（仕様 7.2.2・7.3）。
    /// </summary>
    public sealed class PresetCommandHandler : ISlashCommandHandler
    {
        /// <summary>切り替え先のプリセット名の引数名。</summary>
        public const string NameOption = "name";

        /// <summary>オートコンプリートの候補の最大数（Discord の上限）。</summary>
        private const int MaxAutocompleteChoices = 25;

        private readonly IPresetService _presetService;
        private readonly IBotLogService _logService;

        /// <param name="presetService">プリセット</param>
        /// <param name="logService">ログ</param>
        public PresetCommandHandler(IPresetService presetService, IBotLogService logService)
        {
            _presetService = presetService ?? throw new ArgumentNullException(nameof(presetService));
            _logService = logService ?? throw new ArgumentNullException(nameof(logService));
        }

        /// <inheritdoc />
        public string Name => BuiltInPermissions.PresetCommand;

        /// <inheritdoc />
        public SlashCommandDefinition GetDefinition(CultureInfo culture)
            => new SlashCommandDefinition(Name, Strings.Get("Command_Preset_Description", culture), new[]
            {
                new SlashCommandOptionDefinition(
                    NameOption, Strings.Get("Command_Preset_NameDescription", culture), SlashCommandOptionType.String, IsAutocomplete: true),
            });

        /// <inheritdoc />
        public async Task ExecuteAsync(ISlashCommandContext context, CultureInfo culture, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);

            // 省略した場合と、「一覧を表示する」選択肢を選んだ場合は、一覧を表示する（仕様 7.2.2）
            string? name = CommandChoices.GetName(context.Options, NameOption);
            PresetTarget target = PresetTarget.From(context);

            // プリセットの読み書きは手元で終わるため、遅延応答は返さない
            if (string.IsNullOrEmpty(name))
            {
                await context.RespondAsync(BuildStatusText(context, target, culture), ephemeral: true, cancellationToken);
                return;
            }

            PromptPreset? preset = _presetService.FindByName(name);
            if (preset == null)
            {
                await context.RespondAsync(Strings.Format("Command_Preset_NotFound", culture, name), ephemeral: true, cancellationToken);
                return;
            }

            if (_presetService.Resolve(target).Id == preset.Id)
            {
                await context.RespondAsync(Strings.Format("Command_Preset_AlreadyInUse", culture, preset.Name), ephemeral: true, cancellationToken);
                return;
            }

            // 既定のプリセットを選んだ場合は、割り当てを解除して既定に従う（既定を後で変えたときに追従させるため）。
            // スレッドの中で、解除すると親チャンネルの割り当てが使われる場合は、既定のプリセットを割り当てる
            bool parentAssigned = context.ParentChannelId is ulong parentId && _presetService.GetAssignments().ContainsKey(parentId);
            if (preset.Id == _presetService.GetDefaultPreset().Id && !parentAssigned)
            {
                _presetService.Unassign(target);
            }
            else
            {
                _presetService.Assign(target, preset.Id, context.Location);
            }

            await WriteLogSafelyAsync(Strings.Format("BotLog_PresetChangedByCommand", culture, preset.Name, context.UserDisplayName), context.Location);
            await context.RespondAsync(Strings.Format("Command_Preset_Changed", culture, preset.Name), ephemeral: true, cancellationToken);
            await context.FollowupAsync(
                Strings.Format("Command_Preset_ChangedAnnouncement", culture, preset.Name, context.UserDisplayName), ephemeral: false, cancellationToken);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<AutocompleteChoice>> GetAutocompleteChoicesAsync(
            IAutocompleteContext context, CultureInfo culture, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            if (context.OptionName != NameOption)
            {
                return Task.FromResult<IReadOnlyList<AutocompleteChoice>>(Array.Empty<AutocompleteChoice>());
            }

            string input = context.CurrentValue?.Trim() ?? string.Empty;
            List<AutocompleteChoice> choices = new List<AutocompleteChoice>();
            if (input.Length == 0)
            {
                // 空欄のときは、名前を省略して実行するための選択肢を先頭に置く（Enter で先頭の候補が選ばれるため。仕様 7.2.2）
                choices.Add(new AutocompleteChoice(Strings.Get("Command_Preset_ShowListChoice", culture), CommandChoices.ShowListValue));
            }

            choices.AddRange(_presetService.GetPresets()
                .Where(p => p.Name.Contains(input, StringComparison.OrdinalIgnoreCase))
                .Take(MaxAutocompleteChoices - choices.Count)
                .Select(p => new AutocompleteChoice(string.IsNullOrEmpty(p.Description) ? p.Name : $"{p.Name} - {p.Description}", p.Name)));
            return Task.FromResult<IReadOnlyList<AutocompleteChoice>>(choices);
        }

        /// <summary>
        /// このチャンネルのプリセットとその決まり方、選べるプリセットの一覧の文を作る。
        /// </summary>
        private string BuildStatusText(ISlashCommandContext context, PresetTarget target, CultureInfo culture)
        {
            PromptPreset current = _presetService.Resolve(target);
            PromptPreset defaultPreset = _presetService.GetDefaultPreset();
            IReadOnlyDictionary<ulong, ChannelPresetAssignment> assignments = _presetService.GetAssignments();
            string sourceKey = assignments.ContainsKey(context.ChannelId)
                ? "Command_Preset_SourceChannel"
                : context.ParentChannelId is ulong parentId && assignments.ContainsKey(parentId)
                    ? "Command_Preset_SourceParent"
                    : "Command_Preset_SourceDefault";

            StringBuilder text = new StringBuilder(Strings.Format("Command_Preset_Current", culture, current.Name, Strings.Get(sourceKey, culture)));
            text.Append('\n').Append(Strings.Get("Command_Preset_Available", culture));
            foreach (PromptPreset preset in _presetService.GetPresets())
            {
                text.Append('\n').Append("- ").Append(preset.Name);
                if (preset.Id == defaultPreset.Id)
                {
                    text.Append(Strings.Get("Command_Preset_DefaultMark", culture));
                }

                if (preset.Id == current.Id)
                {
                    text.Append(Strings.Get("Command_Preset_CurrentMark", culture));
                }

                if (!string.IsNullOrEmpty(preset.Description))
                {
                    text.Append(": ").Append(preset.Description);
                }
            }

            return text.ToString();
        }

        /// <summary>
        /// システムログを記録する。ログの書き込みに失敗しても、コマンドの処理は止めない。
        /// </summary>
        private async Task WriteLogSafelyAsync(string message, string location)
        {
            try
            {
                await _logService.WriteAsync(BotLogKind.System, message, location);
            }
            catch (Exception)
            {
                // ログに書けない状況でコマンドの処理まで止めないよう、ここで握りつぶす
            }
        }
    }
}
