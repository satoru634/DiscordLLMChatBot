using System.ComponentModel;
using System.Globalization;
using DiscordBotLib;
using DiscordBotLib.Models;
using DiscordBotLib.Services;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;
using OllamaLib.Services;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="IBotControlService"/> の実装。
    /// Discord ボットクライアントの受信イベントを <see cref="IChatBotService"/> に、
    /// スラッシュコマンド・オートコンプリートの受信イベントを <see cref="ISlashCommandService"/> につなぎ、
    /// 状態の変化（接続・再接続・切断・エラー）をシステムログに記録する。
    /// 稼働中になったとき・登録先のサーバーや表示言語が変わったときに、コマンドの登録し直しを要求する（仕様 7.2.1）。
    /// 有効なプラグインは、Discord への接続と並行して起動し、ボットの停止・回復しない切断で停止する（仕様 7.6.4）。
    /// </summary>
    public sealed class BotControlService : IBotControlService
    {
        private readonly IDiscordBotClient _discordClient;
        private readonly IOllamaClient _ollamaClient;
        private readonly IChatBotService _chatBotService;
        private readonly ISlashCommandService _slashCommandService;
        private readonly ICommandRegistrationService _commandRegistration;
        private readonly ITokenProtector _tokenProtector;
        private readonly IBotLogService _logService;
        private readonly Setting<AppConfig> _config;
        private readonly Func<CultureInfo> _cultureProvider;
        private readonly IPluginService? _pluginService;

        /// <summary>変更を購読しているボット設定（設定ファイルの再読み込みで差し替わった場合に購読し直すため保持する）。</summary>
        private BotSettingData? _subscribedBotSetting;

        /// <inheritdoc />
        public event EventHandler<BotConnectionStateChangedEventArgs>? StateChanged;

        /// <inheritdoc />
        public event EventHandler? GuildsChanged;

        /// <summary>
        /// 依存するサービスと、現在の表示言語の取得元を指定して初期化する。
        /// </summary>
        /// <param name="discordClient">Discord ボットクライアント</param>
        /// <param name="ollamaClient">Ollama クライアント</param>
        /// <param name="chatBotService">応答の流れの制御</param>
        /// <param name="slashCommandService">スラッシュコマンドの処理</param>
        /// <param name="commandRegistration">スラッシュコマンドの登録</param>
        /// <param name="tokenProtector">トークンの暗号化・復号</param>
        /// <param name="logService">ログ</param>
        /// <param name="config">設定</param>
        /// <param name="cultureProvider">現在の GUI の表示言語を返す関数</param>
        /// <param name="pluginService">プラグイン（null の場合は、プラグインを起動しない）</param>
        public BotControlService(
            IDiscordBotClient discordClient,
            IOllamaClient ollamaClient,
            IChatBotService chatBotService,
            ISlashCommandService slashCommandService,
            ICommandRegistrationService commandRegistration,
            ITokenProtector tokenProtector,
            IBotLogService logService,
            Setting<AppConfig> config,
            Func<CultureInfo> cultureProvider,
            IPluginService? pluginService = null)
        {
            _discordClient = discordClient;
            _ollamaClient = ollamaClient;
            _chatBotService = chatBotService;
            _slashCommandService = slashCommandService;
            _commandRegistration = commandRegistration;
            _tokenProtector = tokenProtector;
            _logService = logService;
            _config = config;
            _cultureProvider = cultureProvider;
            _pluginService = pluginService;

            _discordClient.StateChanged += OnDiscordStateChanged;
            _discordClient.MessageReceived += OnMessageReceived;
            _discordClient.SlashCommandReceived += OnSlashCommandReceived;
            _discordClient.AutocompleteReceived += OnAutocompleteReceived;
            _discordClient.GuildsChanged += OnGuildsChanged;
            SubscribeBotSetting();
        }

        /// <inheritdoc />
        public BotConnectionState State => _discordClient.State;

        /// <inheritdoc />
        public string? BotUserName => _discordClient.BotUserName;

        /// <inheritdoc />
        public bool IsStopRequiredBeforeExit => State is not (BotConnectionState.Stopped or BotConnectionState.Error);

        /// <summary>現在のボット設定。</summary>
        private BotSettingData BotSetting => _config.Data.BotSetting;

        /// <inheritdoc />
        public IReadOnlyList<GuildInfo> GetGuilds() => _discordClient.GetGuilds();

        /// <inheritdoc />
        public MissingBotSettings GetMissingSettings()
        {
            MissingBotSettings missing = MissingBotSettings.None;
            if (!_tokenProtector.TryUnprotect(BotSetting.EncryptedDiscordToken, out _))
            {
                missing |= MissingBotSettings.Token;
            }

            if (string.IsNullOrWhiteSpace(BotSetting.Model))
            {
                missing |= MissingBotSettings.Model;
            }

            return missing;
        }

        /// <inheritdoc />
        public string FormatMissingSettings(MissingBotSettings missing, CultureInfo culture)
        {
            List<string> names = new List<string>();
            if (missing.HasFlag(MissingBotSettings.Token))
            {
                names.Add(GetString("BotRequirement_Token", culture));
            }

            if (missing.HasFlag(MissingBotSettings.Model))
            {
                names.Add(GetString("BotRequirement_Model", culture));
            }

            return string.Join(GetString("BotRequirement_Separator", culture), names);
        }

        /// <inheritdoc />
        public async Task StartAsync()
        {
            SubscribeBotSetting();
            CultureInfo culture = _cultureProvider();
            (MissingBotSettings missing, string token) = await ResolveStartSettingsAsync(culture);
            if (missing != MissingBotSettings.None)
            {
                throw new InvalidOperationException(FormatString("BotControl_MissingSettings", culture, FormatMissingSettings(missing, culture)));
            }

            await StartCoreAsync(token, culture);
        }

        /// <inheritdoc />
        public async Task StopAsync()
        {
            // 応答の生成中の処理・実行中のコマンドを中断し、終わるのを待ってから切断する（仕様 3.2・7.2.2）
            _chatBotService.CancelAll();
            _slashCommandService.CancelAll();
            await _chatBotService.WhenIdleAsync();
            await _slashCommandService.WhenIdleAsync();
            await _discordClient.StopAsync();

            // プラグインは、Discord から切断した後に停止する（仕様 7.6.4）
            if (_pluginService != null)
            {
                await _pluginService.StopAsync();
            }
        }

        /// <inheritdoc />
        public void UpdateCulture(CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(culture);
            _discordClient.Culture = culture;
            _ollamaClient.Culture = culture;
            _pluginService?.UpdateCulture(culture);

            // コマンドの説明を表示言語に合わせて登録し直す（稼働中の場合のみ。仕様 7.2.1）
            _commandRegistration.RequestSync();
        }

        /// <inheritdoc />
        public async Task RunStartupAsync()
        {
            SubscribeBotSetting();
            CultureInfo culture = _cultureProvider();
            UpdateCulture(culture);

            // 保持期間を過ぎたログを削除する（仕様 4.3）
            try
            {
                int retentionDays = Math.Clamp(BotSetting.LogRetentionDays, BotLogService.MinRetentionDays, BotLogService.MaxRetentionDays);
                int deleted = _logService.DeleteExpiredLogs(retentionDays);
                if (deleted > 0)
                {
                    await WriteLogSafelyAsync(BotLogKind.System, FormatString("BotLog_LogsDeleted", culture, deleted));
                }
            }
            catch (Exception ex)
            {
                await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, errorDetail: BotLogService.FormatException(ex));
            }

            if (!BotSetting.AutoStart)
            {
                return;
            }

            // 自動起動（仕様 3.3）。必要な設定がない場合は起動せず、その旨を記録する
            (MissingBotSettings missing, string token) = await ResolveStartSettingsAsync(culture);
            if (missing != MissingBotSettings.None)
            {
                await WriteLogSafelyAsync(BotLogKind.System, FormatString("BotLog_AutoStartSkipped", culture, FormatMissingSettings(missing, culture)));
                return;
            }

            try
            {
                await StartCoreAsync(token, culture);
            }
            catch (Exception ex) when (ex is DiscordBotException or InvalidOperationException)
            {
                // ログイン失敗・URL の誤りは記録済み
            }
            catch (Exception ex)
            {
                await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, errorDetail: BotLogService.FormatException(ex));
            }
        }

        /// <summary>
        /// 起動に必要な設定を確認し、トークンを復号する。
        /// 保存されているトークンを復号できない場合は、その旨をシステムログに記録してトークンを未設定として扱う（仕様 3.5）。
        /// </summary>
        private async Task<(MissingBotSettings Missing, string Token)> ResolveStartSettingsAsync(CultureInfo culture)
        {
            MissingBotSettings missing = MissingBotSettings.None;
            string encrypted = BotSetting.EncryptedDiscordToken;
            if (!_tokenProtector.TryUnprotect(encrypted, out string token))
            {
                missing |= MissingBotSettings.Token;
                if (!string.IsNullOrEmpty(encrypted))
                {
                    await WriteLogSafelyAsync(BotLogKind.System, GetString("BotLog_TokenDecryptFailed", culture));
                }
            }

            if (string.IsNullOrWhiteSpace(BotSetting.Model))
            {
                missing |= MissingBotSettings.Model;
            }

            return (missing, token);
        }

        /// <summary>
        /// 表示言語と Ollama の URL を反映してから、Discord に接続する。
        /// </summary>
        private async Task StartCoreAsync(string token, CultureInfo culture)
        {
            UpdateCulture(culture);

            string url = BotSetting.OllamaUrl;
            if (!OllamaClient.TryCreateBaseAddress(url, out Uri? baseAddress) || baseAddress == null)
            {
                string message = FormatString("BotLog_InvalidOllamaUrl", culture, url);
                await WriteLogSafelyAsync(BotLogKind.Error, message);
                throw new InvalidOperationException(message);
            }

            _ollamaClient.BaseAddress = baseAddress;
            await WriteLogSafelyAsync(BotLogKind.System, GetString("BotLog_Starting", culture));

            // プラグインは Discord への接続と並行して起動し、起動を待たずに応答を始める（仕様 7.6.4）。
            // 例外は PluginService が外に出さない（ログに記録する）
            if (_pluginService != null)
            {
                _ = _pluginService.StartAsync();
            }

            // ログインに失敗した場合は、状態が Error になったときに OnDiscordStateChanged で記録する
            try
            {
                await _discordClient.StartAsync(token);
            }
            catch (Exception)
            {
                // 起動できなかったので、起動し始めたプラグインも停止する
                if (_pluginService != null)
                {
                    await _pluginService.StopAsync();
                }

                throw;
            }
        }

        /// <summary>
        /// Discord ボットクライアントの状態の変化をシステムログに記録し、購読者に伝える。
        /// </summary>
        private void OnDiscordStateChanged(object? sender, BotConnectionStateChangedEventArgs e)
        {
            CultureInfo culture = _cultureProvider();
            Task logTask = e.NewState switch
            {
                BotConnectionState.Running =>
                    WriteLogSafelyAsync(BotLogKind.System, FormatString("BotLog_Connected", culture, _discordClient.BotUserName)),
                BotConnectionState.Connecting when e.OldState == BotConnectionState.Running =>
                    WriteLogSafelyAsync(BotLogKind.System, GetString("BotLog_Reconnecting", culture),
                        errorDetail: e.Error == null ? null : BotLogService.FormatException(e.Error)),
                BotConnectionState.Error =>
                    WriteLogSafelyAsync(BotLogKind.Error, e.Error?.Message ?? string.Empty,
                        errorDetail: e.Error == null ? null : BotLogService.FormatException(e.Error)),
                BotConnectionState.Stopped when e.OldState == BotConnectionState.Stopping =>
                    WriteLogSafelyAsync(BotLogKind.System, GetString("BotLog_Stopped", culture)),
                _ => Task.CompletedTask,
            };

            // イベントのスレッドで待たない（ログの書き込みは WriteLogSafelyAsync が例外を握りつぶす）
            _ = logTask;

            if (e.NewState == BotConnectionState.Running)
            {
                // 起動時・再接続時に、スラッシュコマンドを登録し直す（仕様 7.2.1）
                _commandRegistration.RequestSync();
            }
            else if (e.NewState == BotConnectionState.Error && _pluginService != null)
            {
                // 回復しない切断でボットが止まったときも、プラグインを停止する（仕様 7.6.4）
                _ = _pluginService.StopAsync();
            }

            StateChanged?.Invoke(this, e);
        }

        /// <summary>
        /// 応答対象の発言を受信したら、応答の流れの制御に渡す（処理はバックグラウンドで行われる）。
        /// </summary>
        private void OnMessageReceived(object? sender, IncomingMessageEventArgs e)
        {
            _chatBotService.Enqueue(e.Message);
        }

        /// <summary>
        /// スラッシュコマンドを受信したら、コマンドの処理に渡す（処理はバックグラウンドで行われる）。
        /// </summary>
        private void OnSlashCommandReceived(object? sender, SlashCommandEventArgs e)
        {
            _slashCommandService.Enqueue(e.Command);
        }

        /// <summary>
        /// サーバーの一覧が変わったら（接続直後にサーバーの情報が届いた、サーバーに参加した・外れた、名前が変わった）、
        /// スラッシュコマンドを登録し直し、購読者に伝える（仕様 7.2.1）。
        /// </summary>
        private void OnGuildsChanged(object? sender, EventArgs e)
        {
            _commandRegistration.RequestSync();
            GuildsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// オートコンプリートの問い合わせを受信したら、コマンドの処理に渡す（処理はバックグラウンドで行われる）。
        /// </summary>
        private void OnAutocompleteReceived(object? sender, AutocompleteEventArgs e)
        {
            _slashCommandService.EnqueueAutocomplete(e.Request);
        }

        /// <summary>
        /// ボット設定の変更を購読する（Ollama の URL の変更を、起動中でも次の応答から反映するため。仕様 3.4。
        /// スラッシュコマンドの登録先のサーバーの変更を、稼働中にすぐ反映するため。仕様 7.2.1）。
        /// </summary>
        private void SubscribeBotSetting()
        {
            BotSettingData current = BotSetting;
            if (ReferenceEquals(current, _subscribedBotSetting))
            {
                return;
            }

            if (_subscribedBotSetting != null)
            {
                _subscribedBotSetting.PropertyChanged -= OnBotSettingChanged;
            }

            current.PropertyChanged += OnBotSettingChanged;
            _subscribedBotSetting = current;
        }

        /// <summary>
        /// Ollama の URL が変更されたら、正しい URL の場合だけ Ollama クライアントに反映する。
        /// スラッシュコマンドの登録先のサーバーが変更されたら、登録し直しを要求する（仕様 7.2.1）。
        /// </summary>
        private void OnBotSettingChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(BotSettingData.CommandGuildIds))
            {
                _commandRegistration.RequestSync();
                return;
            }

            if (e.PropertyName == nameof(BotSettingData.OllamaUrl)
                && sender is BotSettingData setting
                && OllamaClient.TryCreateBaseAddress(setting.OllamaUrl, out Uri? baseAddress)
                && baseAddress != null)
            {
                _ollamaClient.BaseAddress = baseAddress;
            }
        }

        /// <summary>
        /// ログを記録する。ログの書き込みに失敗しても、ボットの処理は止めない。
        /// </summary>
        private async Task WriteLogSafelyAsync(BotLogKind kind, string message, string? errorDetail = null)
        {
            try
            {
                await _logService.WriteAsync(kind, message, errorDetail: errorDetail);
            }
            catch (Exception)
            {
                // ログに書けない状況でボットの処理まで止めないよう、ここで握りつぶす
            }
        }

        /// <summary>
        /// 指定した言語でリソースの文言を取得する。
        /// </summary>
        private static string GetString(string key, CultureInfo culture)
        {
            return Strings.ResourceManager.GetString(key, culture) ?? key;
        }

        /// <summary>
        /// 指定した言語でリソースの文言を取得し、引数を埋め込む。
        /// </summary>
        private static string FormatString(string key, CultureInfo culture, params object?[] args)
        {
            return string.Format(culture, GetString(key, culture), args);
        }
    }
}
