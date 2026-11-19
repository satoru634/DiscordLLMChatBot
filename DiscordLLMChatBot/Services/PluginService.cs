using System.Globalization;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;
using DiscordLLMChatBot.Services.Commands;
using DiscordLLMChatBot.Services.Plugins;
using DiscordLLMChatBot.Services.Tools;
using McpHostLib;
using McpHostLib.Models;
using McpHostLib.Services;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="IPluginService"/> の実装。
    /// プラグインの起動・停止は <see cref="IPluginHost"/>（McpHostLib）に任せ、状態の変化をログに記録し、
    /// 起動したプラグインのツール・コマンド・プロンプトを、本体のツール（<see cref="IChatTool"/>）・コマンド（<see cref="ISlashCommandHandler"/>）・
    /// プリセット（<see cref="PromptPreset"/>）にして公開する。
    /// 起動したプラグインの一覧は、ボットを停止しても覚えておく（このアプリを終了するまで。仕様 7.2.3・7.3.5・7.5.3）。
    /// </summary>
    public sealed class PluginService : IPluginService
    {
        /// <summary>プロンプト 1 つの取得の時間の上限（仕様 7.3.5）。</summary>
        public static readonly TimeSpan DefaultPromptTimeout = TimeSpan.FromSeconds(30);

        /// <summary>プリセットの名前の最大の長さ（Discord のオートコンプリートの上限。仕様 7.3.5）。</summary>
        public const int MaxPresetNameLength = 100;

        private readonly IPluginHost _host;
        private readonly Func<CultureInfo, PluginDiscoveryResult> _loader;
        private readonly Setting<AppConfig> _config;
        private readonly ITokenProtector _tokenProtector;
        private readonly IBotLogService _logService;
        private readonly IReadOnlyCollection<string> _reservedCommandNames;
        private readonly Func<CultureInfo> _cultureProvider;
        private readonly TimeSpan _promptTimeout;

        /// <summary>
        /// 起動・停止の指示を 1 つずつ行うためのセマフォ。起動の指示（<see cref="IPluginHost.StartAsync"/> の呼び出し）の後に届いた停止が、
        /// 必ず起動の後に行われるようにする（最初の起動が終わるのを待つ間は持たない）。
        /// </summary>
        private readonly SemaphoreSlim _lifecycle = new SemaphoreSlim(1, 1);

        /// <summary><see cref="_entries"/> と各 <see cref="Entry"/> を保護するロック。</summary>
        private readonly object _lock = new object();

        /// <summary>起動を指示したプラグイン（読み込んだ順）。</summary>
        private List<Entry> _entries = new List<Entry>();

        /// <summary>設定（<see cref="AppConfig.PluginSetting"/>）の読み書きと保存を保護するロック。</summary>
        private readonly object _configLock = new object();

        /// <summary>プラグインを起動している間かどうか。</summary>
        private volatile bool _isActive;

        /// <inheritdoc />
        public event EventHandler? PluginsChanged;

        /// <param name="host">プラグインの管理（McpHostLib）</param>
        /// <param name="loader"><c>plugins/</c> のマニフェストを読み込む関数（引数は読み込めない理由の言語）</param>
        /// <param name="config">設定（有効にしたプラグインと設定値）</param>
        /// <param name="tokenProtector"><c>secret</c> 型の設定値の復号</param>
        /// <param name="logService">ログ</param>
        /// <param name="reservedCommandNames">組み込みコマンドの名前（プラグインのコマンドには使えない）</param>
        /// <param name="cultureProvider">現在の GUI の表示言語を返す関数</param>
        /// <param name="promptTimeout">プロンプト 1 つの取得の時間の上限（省略時は <see cref="DefaultPromptTimeout"/>）</param>
        public PluginService(
            IPluginHost host,
            Func<CultureInfo, PluginDiscoveryResult> loader,
            Setting<AppConfig> config,
            ITokenProtector tokenProtector,
            IBotLogService logService,
            IEnumerable<string> reservedCommandNames,
            Func<CultureInfo> cultureProvider,
            TimeSpan? promptTimeout = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _loader = loader ?? throw new ArgumentNullException(nameof(loader));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _tokenProtector = tokenProtector ?? throw new ArgumentNullException(nameof(tokenProtector));
            _logService = logService ?? throw new ArgumentNullException(nameof(logService));
            ArgumentNullException.ThrowIfNull(reservedCommandNames);
            _reservedCommandNames = reservedCommandNames.ToArray();
            _cultureProvider = cultureProvider ?? throw new ArgumentNullException(nameof(cultureProvider));
            _promptTimeout = promptTimeout ?? DefaultPromptTimeout;
            _host.StateChanged += OnHostStateChanged;
        }

        /// <inheritdoc />
        public IReadOnlyList<IChatTool> GetKnownTools()
        {
            lock (_lock)
            {
                return _entries.Where(e => e.HasStarted).SelectMany(e => e.Tools).ToArray();
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<IChatTool> GetRunningTools()
        {
            lock (_lock)
            {
                return _entries.Where(e => e.State == PluginState.Running).SelectMany(e => e.Tools).ToArray();
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<ISlashCommandHandler> GetKnownCommands()
        {
            lock (_lock)
            {
                return _entries.Where(e => e.HasStarted).SelectMany(e => e.Commands).ToArray();
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<ISlashCommandHandler> GetActiveCommands()
        {
            lock (_lock)
            {
                return _entries.Where(e => e.HasStarted && e.State != PluginState.Failed).SelectMany(e => e.Commands).ToArray();
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<PromptPreset> GetPresets()
        {
            lock (_lock)
            {
                return _entries.SelectMany(e => e.Presets).Select(p => p.Clone()).ToArray();
            }
        }

        /// <inheritdoc />
        public void UpdateCulture(CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(culture);
            _host.Culture = culture;
        }

        /// <inheritdoc />
        public async Task StartAsync()
        {
            CultureInfo culture = _cultureProvider();
            _host.Culture = culture;
            Task firstAttempts;
            await _lifecycle.WaitAsync();
            try
            {
                _isActive = true;
                List<PluginStartInfo> starts = new List<PluginStartInfo>();
                List<Entry> entries = new List<Entry>();
                Dictionary<string, PluginConfig> configs = SnapshotConfigs();
                PluginDiscoveryResult discovery = _loader(culture);
                HashSet<string> usedCommandNames = new HashSet<string>(_reservedCommandNames, StringComparer.Ordinal);
                foreach (PluginManifest manifest in discovery.Manifests)
                {
                    if (!configs.TryGetValue(manifest.Id, out PluginConfig? config) || config == null || !config.IsEnabled)
                    {
                        continue;
                    }

                    if (!IsApproved(manifest, config))
                    {
                        // 知らないうちに別の処理に差し替わることを防ぐため、確認し直すまで起動しない（仕様 7.6.3）
                        await WriteLogSafelyAsync(BotLogKind.System, Strings.Format("Plugin_NeedsApproval", culture, manifest.Name, manifest.Id));
                        continue;
                    }

                    // コマンドの名前の重なりは、組み込み → 先に読み込んだプラグインの順に優先する（仕様 7.2.3）
                    HashSet<string> allowed = new HashSet<string>(StringComparer.Ordinal);
                    foreach (PluginSlashCommandDefinition command in manifest.SlashCommands)
                    {
                        if (usedCommandNames.Add(command.Name))
                        {
                            allowed.Add(command.Name);
                        }
                        else
                        {
                            await WriteLogSafelyAsync(BotLogKind.System, Strings.Format("Plugin_CommandNameConflict", culture, manifest.Name, command.Name));
                        }
                    }

                    entries.Add(new Entry(manifest, allowed));
                    starts.Add(new PluginStartInfo(manifest, await BuildEnvironmentAsync(manifest, config, culture)));
                }

                foreach (string id in configs.Where(c => c.Value?.IsEnabled == true).Select(c => c.Key))
                {
                    if (discovery.Manifests.All(m => m.Id != id))
                    {
                        await WriteLogSafelyAsync(BotLogKind.System, Strings.Format("Plugin_NotFound", culture, id));
                    }
                }

                lock (_lock)
                {
                    // 前に起動したことのあるプラグインは、起動するまでの間も、前回のツール・コマンド・プリセットを引き継ぐ
                    foreach (Entry entry in entries)
                    {
                        if (_entries.FirstOrDefault(e => e.Id == entry.Id) is Entry previous)
                        {
                            entry.InheritFrom(previous);
                        }
                    }

                    _entries = entries;
                }

                OnChanged();

                // PluginHost は、呼び出した時点で自身の起動・停止のロックを取る（ほかに持っている人はいない）ため、
                // このセマフォを放した後に届いた停止は、この起動の後に行われる
                firstAttempts = _host.StartAsync(starts);
            }
            catch (Exception ex)
            {
                await WriteLogSafelyAsync(BotLogKind.Error, Strings.Get("Plugin_StartError", culture), BotLogService.FormatException(ex));
                return;
            }
            finally
            {
                _lifecycle.Release();
            }

            try
            {
                await firstAttempts;
            }
            catch (Exception ex)
            {
                await WriteLogSafelyAsync(BotLogKind.Error, Strings.Get("Plugin_StartError", culture), BotLogService.FormatException(ex));
            }
        }

        /// <inheritdoc />
        public async Task StopAsync()
        {
            await _lifecycle.WaitAsync();
            try
            {
                _isActive = false;
                await _host.StopAsync();
            }
            catch (Exception ex)
            {
                await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, BotLogService.FormatException(ex));
            }
            finally
            {
                _lifecycle.Release();
            }
        }

        // ── 「プラグイン」画面（仕様 7.6.3） ─────────────────────────────

        /// <inheritdoc />
        public bool IsActive => _isActive;

        /// <inheritdoc />
        public PluginDiscoveryResult LoadManifests() => _loader(_cultureProvider());

        /// <inheritdoc />
        public PluginState? GetState(string pluginId)
        {
            ArgumentNullException.ThrowIfNull(pluginId);
            lock (_lock)
            {
                return _entries.FirstOrDefault(e => e.Id == pluginId)?.State;
            }
        }

        /// <inheritdoc />
        public PluginConfig? GetConfig(string pluginId)
        {
            ArgumentNullException.ThrowIfNull(pluginId);
            lock (_configLock)
            {
                return Configs(create: false)?.GetValueOrDefault(pluginId)?.Clone();
            }
        }

        /// <inheritdoc />
        public void Enable(PluginManifest manifest)
        {
            ArgumentNullException.ThrowIfNull(manifest);
            UpdateConfig(manifest.Id, config =>
            {
                config.IsEnabled = true;
                config.ApprovedVersion = manifest.Version;
                config.ApprovedCommand = manifest.Command;
                config.ApprovedArgs = manifest.Args.ToList();
            });
        }

        /// <inheritdoc />
        public void Disable(string pluginId)
        {
            ArgumentNullException.ThrowIfNull(pluginId);
            UpdateConfig(pluginId, config => config.IsEnabled = false);
        }

        /// <inheritdoc />
        public void SetValue(string pluginId, string key, string? value)
        {
            ArgumentNullException.ThrowIfNull(pluginId);
            ArgumentNullException.ThrowIfNull(key);
            UpdateConfig(pluginId, config =>
            {
                if (value == null)
                {
                    config.Values.Remove(key);
                }
                else
                {
                    config.Values[key] = value;
                }
            });
        }

        /// <inheritdoc />
        public void SetSecret(string pluginId, string key, string? plainText)
        {
            ArgumentNullException.ThrowIfNull(pluginId);
            ArgumentNullException.ThrowIfNull(key);
            string? encrypted = string.IsNullOrEmpty(plainText) ? null : _tokenProtector.Protect(plainText);
            SetValue(pluginId, key, encrypted);
        }

        /// <inheritdoc />
        public PluginSecretState GetSecretState(string pluginId, string key)
        {
            ArgumentNullException.ThrowIfNull(pluginId);
            ArgumentNullException.ThrowIfNull(key);
            string? saved;
            lock (_configLock)
            {
                saved = Configs(create: false)?.GetValueOrDefault(pluginId)?.Values?.GetValueOrDefault(key);
            }

            if (string.IsNullOrEmpty(saved))
            {
                return PluginSecretState.NotSet;
            }

            return _tokenProtector.TryUnprotect(saved, out _) ? PluginSecretState.Set : PluginSecretState.Undecryptable;
        }

        /// <inheritdoc />
        public async Task ApplyChangesAsync()
        {
            if (_isActive)
            {
                // 起動している間は、すべてのプラグインを起動し直して反映する（PluginHost が先に停止する）
                await StartAsync();
                return;
            }

            // 停止している間は、有効でなくなったプラグインのツール・コマンド・プリセットを除く
            Dictionary<string, PluginConfig> configs = SnapshotConfigs();
            bool changed;
            lock (_lock)
            {
                List<Entry> kept = _entries.Where(e => configs.GetValueOrDefault(e.Id)?.IsEnabled == true).ToList();
                changed = kept.Count != _entries.Count;
                _entries = kept;
            }

            if (changed)
            {
                OnChanged();
            }
        }

        /// <summary>設定の一覧を返す（<paramref name="create"/> が true なら、ない項目を作る）。<see cref="_configLock"/> の中で呼ぶ。</summary>
        private Dictionary<string, PluginConfig>? Configs(bool create)
        {
            AppConfig data = _config.Data;
            if (create)
            {
                data.PluginSetting ??= new PluginSettingData();
                data.PluginSetting.Plugins ??= new Dictionary<string, PluginConfig>();
            }

            return data.PluginSetting?.Plugins;
        }

        /// <summary>設定の一覧の複製を返す（起動の処理が、画面からの変更と同時に読まないようにするため）。</summary>
        private Dictionary<string, PluginConfig> SnapshotConfigs()
        {
            lock (_configLock)
            {
                return (Configs(create: false) ?? new Dictionary<string, PluginConfig>())
                    .Where(c => c.Value != null)
                    .ToDictionary(c => c.Key, c => c.Value.Clone());
            }
        }

        /// <summary>プラグインの設定を変更して保存する（なければ作る）。</summary>
        private void UpdateConfig(string pluginId, Action<PluginConfig> update)
        {
            lock (_configLock)
            {
                Dictionary<string, PluginConfig> configs = Configs(create: true)!;
                if (!configs.TryGetValue(pluginId, out PluginConfig? config) || config == null)
                {
                    config = new PluginConfig();
                    configs[pluginId] = config;
                }

                config.ApprovedArgs ??= new List<string>();
                config.Values ??= new Dictionary<string, string>();
                update(config);
                _config.Save();
            }
        }

        /// <summary>
        /// マニフェストの <c>version</c>・<c>command</c>・<c>args</c> が、有効にしたとき（確認したとき）と同じかどうか（仕様 7.6.3）。
        /// </summary>
        public static bool IsApproved(PluginManifest manifest, PluginConfig config)
        {
            ArgumentNullException.ThrowIfNull(manifest);
            ArgumentNullException.ThrowIfNull(config);
            return config.IsEnabled
                && string.Equals(config.ApprovedVersion, manifest.Version, StringComparison.Ordinal)
                && string.Equals(config.ApprovedCommand, manifest.Command, StringComparison.Ordinal)
                && (config.ApprovedArgs ?? new List<string>()).SequenceEqual(manifest.Args, StringComparer.Ordinal);
        }

        /// <summary>
        /// 設定値から、プラグインに渡す環境変数を作る（仕様 7.6.3）。値を保存していない項目は既定値、既定値もなければ渡さない。
        /// <c>secret</c> 型の値は復号して渡し、復号できなければ渡さずにログに記録する。
        /// </summary>
        private async Task<IReadOnlyDictionary<string, string>> BuildEnvironmentAsync(PluginManifest manifest, PluginConfig config, CultureInfo culture)
        {
            Dictionary<string, string> values = config.Values ?? new Dictionary<string, string>();
            Dictionary<string, string> environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (PluginSettingDefinition setting in manifest.Settings)
            {
                values.TryGetValue(setting.Key, out string? saved);
                if (setting.Type == PluginSettingType.Secret)
                {
                    if (string.IsNullOrEmpty(saved))
                    {
                        continue;
                    }

                    if (_tokenProtector.TryUnprotect(saved, out string secret))
                    {
                        environment[setting.Key] = secret;
                    }
                    else
                    {
                        // 平文の値は記録しない
                        await WriteLogSafelyAsync(BotLogKind.System, Strings.Format("Plugin_SecretDecryptFailed", culture, manifest.Name, setting.Label));
                    }

                    continue;
                }

                string? value = saved ?? setting.DefaultValue;
                if (value != null)
                {
                    environment[setting.Key] = value;
                }
            }

            return environment;
        }

        /// <summary>
        /// プラグインの状態の変化をログに記録し、起動したときは、ツール・コマンドを作り直してプロンプトを取得する。
        /// </summary>
        private void OnHostStateChanged(object? sender, PluginStateChangedEventArgs e)
        {
            CultureInfo culture = _cultureProvider();
            bool isError = e.Kind is PluginEventKind.StartFailed or PluginEventKind.Exited or PluginEventKind.GaveUp;
            _ = WriteLogSafelyAsync(isError ? BotLogKind.Error : BotLogKind.System, e.Message, e.Detail);

            PluginStatus? status = e.Kind == PluginEventKind.Started ? _host.GetPlugins().FirstOrDefault(p => p.Id == e.PluginId) : null;
            List<string> logs = new List<string>();
            PluginPrompt[] prompts = Array.Empty<PluginPrompt>();
            int generation = 0;
            PluginManifest? manifest = null;
            lock (_lock)
            {
                Entry? entry = _entries.FirstOrDefault(x => x.Id == e.PluginId);
                if (entry == null)
                {
                    return;
                }

                entry.State = e.State;
                if (status != null)
                {
                    manifest = entry.Manifest;
                    entry.HasStarted = true;
                    entry.Tools = status.Tools.Select(t => new PluginChatTool(_host, entry.Id, t)).ToArray();
                    entry.Commands = BuildCommands(entry, status.Tools, culture, logs);
                    generation = ++entry.Generation;
                    prompts = status.Prompts.Where(p => !p.HasArguments).ToArray();
                    if (prompts.Length == 0)
                    {
                        entry.Presets = Array.Empty<PromptPreset>();
                    }
                }
            }

            foreach (string log in logs)
            {
                _ = WriteLogSafelyAsync(BotLogKind.System, log);
            }

            OnChanged();
            if (manifest != null && prompts.Length > 0)
            {
                _ = FetchPresetsAsync(manifest, generation, prompts);
            }
        }

        /// <summary>
        /// マニフェストの <c>slashCommands</c> から、コマンドを作る（仕様 7.2.3）。ツールがない・引数を変換できないものは除き、その旨を <paramref name="logs"/> に加える。
        /// </summary>
        private IReadOnlyList<PluginCommandHandler> BuildCommands(Entry entry, IReadOnlyList<PluginTool> tools, CultureInfo culture, List<string> logs)
        {
            List<PluginCommandHandler> commands = new List<PluginCommandHandler>();
            foreach (PluginSlashCommandDefinition definition in entry.Manifest.SlashCommands.Where(c => entry.AllowedCommandNames.Contains(c.Name)))
            {
                PluginTool? tool = tools.FirstOrDefault(t => t.Name == definition.Tool);
                if (tool == null)
                {
                    logs.Add(Strings.Format("Plugin_CommandToolNotFound", culture, entry.Manifest.Name, definition.Name, definition.Tool));
                    continue;
                }

                if (!PluginCommandOptions.TryConvert(tool.InputSchema, out IReadOnlyList<SlashCommandOptionDefinition> options))
                {
                    logs.Add(Strings.Format("Plugin_CommandOptionsUnsupported", culture, entry.Manifest.Name, definition.Name, definition.Tool));
                    continue;
                }

                commands.Add(new PluginCommandHandler(_host, entry.Id, definition.Name, definition.Description, tool.Name, options, _logService));
            }

            return commands;
        }

        /// <summary>
        /// 引数を持たないプロンプトの本文を取得して、プリセットにする（仕様 7.3.5）。
        /// 取得している間にプラグインが起動し直した場合は、古い結果を捨てる。
        /// </summary>
        private async Task FetchPresetsAsync(PluginManifest manifest, int generation, IReadOnlyList<PluginPrompt> prompts)
        {
            List<PromptPreset> presets = new List<PromptPreset>();
            foreach (PluginPrompt prompt in prompts)
            {
                string name = $"{manifest.Name}: {prompt.Name}";
                if (name.Length > MaxPresetNameLength)
                {
                    continue;
                }

                try
                {
                    using CancellationTokenSource timeout = new CancellationTokenSource(_promptTimeout);
                    string text = await _host.GetPromptTextAsync(manifest.Id, prompt.Name, timeout.Token);
                    presets.Add(new PromptPreset
                    {
                        Id = PromptPreset.GetPluginPresetId(manifest.Id, prompt.Name),
                        Name = name,
                        Description = PluginCommandOptions.Truncate(prompt.Description.Trim(), PromptPreset.MaxDescriptionLength),
                        Prompt = text,
                        PluginId = manifest.Id,
                    });
                }
                catch (McpHostException ex) when (ex.Kind == McpHostErrorKind.NotRunning)
                {
                    // 取得している間に停止・異常終了した。前回の結果のままにする（起動し直したときに取得し直す）
                    return;
                }
                catch (Exception ex)
                {
                    CultureInfo culture = _cultureProvider();
                    await WriteLogSafelyAsync(BotLogKind.Error, Strings.Format("Plugin_PromptFailed", culture, manifest.Name, prompt.Name),
                        BotLogService.FormatException(ex));
                }
            }

            lock (_lock)
            {
                Entry? entry = _entries.FirstOrDefault(x => x.Id == manifest.Id);
                if (entry == null || entry.Generation != generation)
                {
                    return;
                }

                entry.Presets = presets;
            }

            OnChanged();
        }

        private void OnChanged()
        {
            try
            {
                PluginsChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception)
            {
                // 通知先の失敗で、プラグインの処理を止めない
            }
        }

        /// <summary>
        /// ログを記録する。ログの書き込みに失敗しても、プラグインの処理は止めない。
        /// </summary>
        private async Task WriteLogSafelyAsync(BotLogKind kind, string message, string? errorDetail = null)
        {
            try
            {
                await _logService.WriteAsync(kind, message, null, errorDetail: errorDetail);
            }
            catch (Exception)
            {
                // ログに書けない状況でプラグインの処理まで止めないよう、ここで握りつぶす
            }
        }

        /// <summary>
        /// 起動を指示したプラグイン 1 つの状態と、取り込んだツール・コマンド・プリセット（<see cref="_lock"/> の中で読み書きする）。
        /// </summary>
        private sealed class Entry
        {
            public Entry(PluginManifest manifest, IReadOnlySet<string> allowedCommandNames)
            {
                Manifest = manifest;
                AllowedCommandNames = allowedCommandNames;
            }

            public string Id => Manifest.Id;

            public PluginManifest Manifest { get; }

            /// <summary>このボットの起動で、名前の重なりがなかったコマンドの名前。</summary>
            public IReadOnlySet<string> AllowedCommandNames { get; }

            /// <summary>状態（起動を指示した直後は <see cref="PluginState.Starting"/>）。</summary>
            public PluginState State { get; set; } = PluginState.Starting;

            /// <summary>このアプリを起動してから、一度でも起動したかどうか。</summary>
            public bool HasStarted { get; set; }

            public IReadOnlyList<PluginChatTool> Tools { get; set; } = Array.Empty<PluginChatTool>();

            public IReadOnlyList<PluginCommandHandler> Commands { get; set; } = Array.Empty<PluginCommandHandler>();

            public IReadOnlyList<PromptPreset> Presets { get; set; } = Array.Empty<PromptPreset>();

            /// <summary>起動した回数（プロンプトの取得の結果が、最新の起動のものかどうかを確かめるため）。</summary>
            public int Generation { get; set; }

            /// <summary>前のボットの起動のときの内容を引き継ぐ（名前が重なるようになったコマンドは除く）。</summary>
            public void InheritFrom(Entry previous)
            {
                HasStarted = previous.HasStarted;
                Tools = previous.Tools;
                Commands = previous.Commands.Where(c => AllowedCommandNames.Contains(c.Name)).ToArray();
                Presets = previous.Presets;
                Generation = previous.Generation;
            }
        }
    }
}
