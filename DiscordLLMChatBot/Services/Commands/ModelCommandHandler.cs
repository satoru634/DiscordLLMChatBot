using System.Globalization;
using System.Text;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;
using OllamaLib.Models;
using OllamaLib.Services;

namespace DiscordLLMChatBot.Services.Commands
{
    /// <summary>
    /// <c>/model</c>: 使用モデルを表示・変更する（仕様 7.2.2）。
    /// </summary>
    public sealed class ModelCommandHandler : ISlashCommandHandler
    {
        /// <summary>変更先のモデル名の引数名。</summary>
        public const string NameOption = "name";

        /// <summary>オートコンプリートの候補の最大数（Discord の上限）。</summary>
        private const int MaxAutocompleteChoices = 25;

        private readonly IOllamaClient _ollamaClient;
        private readonly Setting<AppConfig> _config;
        private readonly IBotLogService _logService;
        private readonly Func<Action, Task> _uiThreadRunner;

        /// <param name="ollamaClient">Ollama クライアント（モデル一覧の取得）</param>
        /// <param name="config">設定（使用モデルの読み書き）</param>
        /// <param name="logService">ログ</param>
        /// <param name="uiThreadRunner">
        /// 設定の変更を UI スレッドで行い、完了を待てる関数（既定は <c>UiThread.RunAsync</c>）。
        /// 設定画面が設定の変更通知を UI スレッドで受け取れるようにするため。テストではその場で実行する関数を渡す。
        /// </param>
        public ModelCommandHandler(IOllamaClient ollamaClient, Setting<AppConfig> config, IBotLogService logService, Func<Action, Task> uiThreadRunner)
        {
            _ollamaClient = ollamaClient ?? throw new ArgumentNullException(nameof(ollamaClient));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logService = logService ?? throw new ArgumentNullException(nameof(logService));
            _uiThreadRunner = uiThreadRunner ?? throw new ArgumentNullException(nameof(uiThreadRunner));
        }

        /// <inheritdoc />
        public string Name => BuiltInPermissions.ModelCommand;

        private BotSettingData BotSetting => _config.Data.BotSetting;

        /// <inheritdoc />
        public SlashCommandDefinition GetDefinition(CultureInfo culture)
            => new SlashCommandDefinition(Name, Strings.Get("Command_Model_Description", culture), new[]
            {
                new SlashCommandOptionDefinition(
                    NameOption, Strings.Get("Command_Model_NameDescription", culture), SlashCommandOptionType.String, IsAutocomplete: true),
            });

        /// <inheritdoc />
        public async Task ExecuteAsync(ISlashCommandContext context, CultureInfo culture, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);

            // 省略した場合と、「一覧を表示する」選択肢を選んだ場合は、一覧を表示する（仕様 7.2.2）
            string? name = CommandChoices.GetName(context.Options, NameOption);

            // モデル一覧の取得に時間がかかることがあるため、先に遅延応答を返す（仕様 7.2.4）。
            // 変更の結果は実行した人だけに返し、変更したことは別に全員へ知らせる
            await context.DeferAsync(ephemeral: true, cancellationToken);
            IReadOnlyList<string>? models = await TryGetModelNamesAsync(context, cancellationToken);

            if (string.IsNullOrEmpty(name))
            {
                await context.RespondAsync(BuildStatusText(models, culture), ephemeral: true, cancellationToken);
                return;
            }

            string? error = models switch
            {
                null => Strings.Get("Command_Model_ListFailed", culture),
                _ when !models.Contains(name, StringComparer.Ordinal) => Strings.Format("Command_Model_NotFound", culture, name),
                _ when name == BotSetting.Model => Strings.Format("Command_Model_AlreadyInUse", culture, name),
                _ => null,
            };
            if (error != null)
            {
                await context.RespondAsync(error, ephemeral: true, cancellationToken);
                return;
            }

            // 設定画面で変更した場合と同じく、設定ファイルにすぐ保存する。次に処理を始める発言から反映される（仕様 2.7）
            await _uiThreadRunner(() =>
            {
                BotSetting.Model = name;
                _config.Save();
            });
            await WriteLogSafelyAsync(
                BotLogKind.System, Strings.Format("BotLog_ModelChangedByCommand", culture, name, context.UserDisplayName), context.Location);

            await context.RespondAsync(Strings.Format("Command_Model_Changed", culture, name), ephemeral: true, cancellationToken);
            await context.FollowupAsync(
                Strings.Format("Command_Model_ChangedAnnouncement", culture, name, context.UserDisplayName), ephemeral: false, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<AutocompleteChoice>> GetAutocompleteChoicesAsync(
            IAutocompleteContext context, CultureInfo culture, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            if (context.OptionName != NameOption)
            {
                return Array.Empty<AutocompleteChoice>();
            }

            string input = context.CurrentValue?.Trim() ?? string.Empty;
            List<AutocompleteChoice> choices = new List<AutocompleteChoice>();
            if (input.Length == 0)
            {
                // 空欄のときは、名前を省略して実行するための選択肢を先頭に置く（Enter で先頭の候補が選ばれるため。仕様 7.2.2）
                choices.Add(new AutocompleteChoice(Strings.Get("Command_Model_ShowListChoice", culture), CommandChoices.ShowListValue));
            }

            IReadOnlyList<OllamaModelInfo> models = await _ollamaClient.GetModelsAsync(cancellationToken);
            choices.AddRange(models
                .Select(m => m.Name)
                .Where(n => n.Contains(input, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .Take(MaxAutocompleteChoices - choices.Count)
                .Select(n => new AutocompleteChoice(n, n)));
            return choices;
        }

        /// <summary>
        /// モデル名の一覧（名前順）を取得する。取得できなかった場合はエラーログに記録して null を返す。
        /// </summary>
        private async Task<IReadOnlyList<string>?> TryGetModelNamesAsync(ISlashCommandContext context, CancellationToken cancellationToken)
        {
            try
            {
                IReadOnlyList<OllamaModelInfo> models = await _ollamaClient.GetModelsAsync(cancellationToken);
                return models.Select(m => m.Name).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, context.Location, BotLogService.FormatException(ex));
                return null;
            }
        }

        /// <summary>
        /// 使用中のモデルと、選べるモデルの一覧の文を作る。
        /// </summary>
        private string BuildStatusText(IReadOnlyList<string>? models, CultureInfo culture)
        {
            string current = string.IsNullOrWhiteSpace(BotSetting.Model) ? Strings.Get("Command_Model_NotSet", culture) : BotSetting.Model;
            StringBuilder text = new StringBuilder(Strings.Format("Command_Model_Current", culture, current));
            text.Append('\n');
            if (models == null)
            {
                text.Append(Strings.Get("Command_Model_ListFailed", culture));
            }
            else if (models.Count == 0)
            {
                text.Append(Strings.Get("Command_Model_NoModels", culture));
            }
            else
            {
                text.Append(Strings.Get("Command_Model_Available", culture));
                foreach (string model in models)
                {
                    text.Append('\n').Append("- ").Append(model);
                }
            }

            return text.ToString();
        }

        /// <summary>
        /// ログを記録する。ログの書き込みに失敗しても、コマンドの処理は止めない。
        /// </summary>
        private async Task WriteLogSafelyAsync(BotLogKind kind, string message, string location, string? errorDetail = null)
        {
            try
            {
                await _logService.WriteAsync(kind, message, location, errorDetail: errorDetail);
            }
            catch (Exception)
            {
                // ログに書けない状況でコマンドの処理まで止めないよう、ここで握りつぶす
            }
        }
    }
}
