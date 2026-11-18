using System.Globalization;
using System.Text.Json;
using DiscordBotLib.Models;
using DiscordBotLib.Services;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="ICommandRegistrationService"/> の実装。
    /// コマンドの有効・無効が変わったとき・プラグインのコマンドが変わったとき（登録するコマンドが変わるとき）は、自分で登録し直しを要求する。
    /// チャンネル・ロールの変更では、登録するコマンドが変わらないため登録し直さない（仕様 7.2.1）。
    /// それ以外のきっかけ（稼働中になった、登録先のサーバーの選択・表示言語の変更）は <see cref="BotControlService"/> が要求する。
    /// </summary>
    public sealed class CommandRegistrationService : ICommandRegistrationService
    {
        private readonly IDiscordBotClient _discordClient;
        private readonly ISlashCommandService _slashCommandService;
        private readonly IBotLogService _logService;
        private readonly Setting<AppConfig> _config;
        private readonly Func<CultureInfo> _cultureProvider;

        /// <summary><see cref="_syncTask"/> と <see cref="_isPending"/> を保護するロック。</summary>
        private readonly object _lock = new object();

        /// <summary>実行中の登録の繰り返し（実行中でなければ完了したタスク）。</summary>
        private Task _syncTask = Task.CompletedTask;

        /// <summary>実行中に登録し直しを要求されたかどうか。</summary>
        private bool _isPending;

        /// <summary>登録の繰り返しが実行中かどうか。</summary>
        private bool _isRunning;

        /// <summary>最後に登録し始めたときの、登録するコマンドの定義を JSON にしたもの（まだ登録していなければ null）。</summary>
        private string? _lastFingerprint;

        /// <param name="discordClient">Discord ボットクライアント</param>
        /// <param name="slashCommandService">登録するコマンドの定義の取得元</param>
        /// <param name="permissionService">権限（有効・無効の変更を購読する）</param>
        /// <param name="logService">ログ</param>
        /// <param name="config">設定（登録先のサーバー）</param>
        /// <param name="cultureProvider">現在の GUI の表示言語を返す関数</param>
        public CommandRegistrationService(
            IDiscordBotClient discordClient,
            ISlashCommandService slashCommandService,
            IPermissionService permissionService,
            IBotLogService logService,
            Setting<AppConfig> config,
            Func<CultureInfo> cultureProvider)
        {
            _discordClient = discordClient ?? throw new ArgumentNullException(nameof(discordClient));
            _slashCommandService = slashCommandService ?? throw new ArgumentNullException(nameof(slashCommandService));
            ArgumentNullException.ThrowIfNull(permissionService);
            _logService = logService ?? throw new ArgumentNullException(nameof(logService));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _cultureProvider = cultureProvider ?? throw new ArgumentNullException(nameof(cultureProvider));

            permissionService.PermissionChanged += (_, e) =>
            {
                if (e.Kind == FeatureKind.Command && HaveCommandsChanged())
                {
                    RequestSync();
                }
            };

            // プラグインが起動した・使えなくなったときなど（仕様 7.2.1・7.2.3）
            _slashCommandService.CommandsChanged += (_, _) =>
            {
                if (HaveCommandsChanged())
                {
                    RequestSync();
                }
            };
        }

        /// <inheritdoc />
        public void RequestSync()
        {
            if (_discordClient.State != BotConnectionState.Running)
            {
                return;
            }

            lock (_lock)
            {
                if (_isRunning)
                {
                    _isPending = true;
                    return;
                }

                _isRunning = true;
                _syncTask = Task.Run(SyncLoopAsync);
            }
        }

        /// <inheritdoc />
        public Task WhenIdleAsync()
        {
            lock (_lock)
            {
                return _syncTask;
            }
        }

        /// <summary>
        /// 登録するコマンド（有効なコマンドとその定義）が、最後に登録したときから変わったかどうかを返す。
        /// </summary>
        private bool HaveCommandsChanged()
        {
            string current = GetFingerprint(_slashCommandService.GetCommandDefinitions(_cultureProvider()));
            lock (_lock)
            {
                return _lastFingerprint == null || _lastFingerprint != current;
            }
        }

        /// <summary>
        /// コマンドの定義（名前・説明・引数）を比べるための文字列にする。
        /// </summary>
        public static string GetFingerprint(IReadOnlyList<SlashCommandDefinition> definitions)
            => JsonSerializer.Serialize(definitions);

        /// <summary>
        /// 登録し直しを、実行中に要求されなくなるまで繰り返す。
        /// </summary>
        private async Task SyncLoopAsync()
        {
            while (true)
            {
                try
                {
                    await SyncOnceAsync();
                }
                catch (Exception ex)
                {
                    await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, null, BotLogService.FormatException(ex));
                }

                lock (_lock)
                {
                    if (!_isPending)
                    {
                        _isRunning = false;
                        return;
                    }

                    _isPending = false;
                }
            }
        }

        /// <summary>
        /// ボットが参加しているすべてのサーバーについて、選ばれたサーバーには登録し、選ばれていないサーバーからは削除する。
        /// </summary>
        private async Task SyncOnceAsync()
        {
            CultureInfo culture = _cultureProvider();
            HashSet<ulong> selected = new HashSet<ulong>(_config.Data.BotSetting.CommandGuildIds ?? new List<ulong>());
            IReadOnlyList<SlashCommandDefinition> definitions = _slashCommandService.GetCommandDefinitions(culture);
            lock (_lock)
            {
                _lastFingerprint = GetFingerprint(definitions);
            }

            foreach (GuildInfo guild in _discordClient.GetGuilds())
            {
                if (_discordClient.State != BotConnectionState.Running)
                {
                    // 停止・切断された。稼働中に戻ったときに改めて登録し直す
                    return;
                }

                bool isSelected = selected.Contains(guild.Id);
                IReadOnlyList<SlashCommandDefinition> commands = isSelected ? definitions : Array.Empty<SlashCommandDefinition>();
                try
                {
                    await _discordClient.RegisterGuildCommandsAsync(guild.Id, commands);
                    if (isSelected)
                    {
                        await WriteLogSafelyAsync(BotLogKind.System, Strings.Format("BotLog_CommandsRegistered", culture, guild.Name, commands.Count), guild.Name);
                    }
                }
                catch (InvalidOperationException) when (_discordClient.State != BotConnectionState.Running)
                {
                    // 登録中に停止・切断された
                    return;
                }
                catch (Exception ex)
                {
                    // 失敗したサーバーは記録して、ほかのサーバーの登録を続ける
                    await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, guild.Name, BotLogService.FormatException(ex));
                }
            }
        }

        /// <summary>
        /// ログを記録する。ログの書き込みに失敗しても、登録の処理は止めない。
        /// </summary>
        private async Task WriteLogSafelyAsync(BotLogKind kind, string message, string? location, string? errorDetail = null)
        {
            try
            {
                await _logService.WriteAsync(kind, message, location, errorDetail: errorDetail);
            }
            catch (Exception)
            {
                // ログに書けない状況で登録の処理まで止めないよう、ここで握りつぶす
            }
        }
    }
}
