using System.Globalization;
using System.IO;
using System.Text.Json;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.Services.Plugins;
using DiscordLLMChatBotTests.Fakes;
using McpHostLib.Models;

namespace DiscordLLMChatBotTests.Services
{
    public class PluginServiceTests : IDisposable
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private static readonly JsonElement CitySchema = Json("""{"type":"object","properties":{"city":{"type":"string"}},"required":["city"]}""");
        private static readonly JsonElement ObjectSchema = Json("""{"type":"object","properties":{"filter":{"type":"object"}}}""");

        private readonly string _tempDir;
        private readonly Setting<AppConfig> _config;
        private readonly FakePluginHost _host = new FakePluginHost();
        private readonly FakeBotLogService _log = new FakeBotLogService();
        private readonly List<PluginManifest> _manifests = new List<PluginManifest>();
        private readonly List<CultureInfo> _loaderCultures = new List<CultureInfo>();
        private CultureInfo _culture = Japanese;

        public PluginServiceTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _config = new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json"), onLoad: false);
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        private static JsonElement Json(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }

        private PluginService CreateService(TimeSpan? promptTimeout = null)
            => new PluginService(
                _host,
                culture =>
                {
                    _loaderCultures.Add(culture);
                    return new PluginDiscoveryResult(_manifests.ToArray(), Array.Empty<PluginLoadError>());
                },
                _config,
                new FakeTokenProtector(),
                _log,
                new[] { "reset", "preset", "model", "tools" },
                () => _culture,
                promptTimeout);

        private static PluginManifest Manifest(
            string id,
            string? name = null,
            string version = "1.0.0",
            string command = "node",
            IReadOnlyList<string>? args = null,
            IReadOnlyList<PluginSettingDefinition>? settings = null,
            IReadOnlyList<PluginSlashCommandDefinition>? commands = null)
            => new PluginManifest(
                id, name ?? id, version, "作者", null, command, args ?? new[] { "server.js" },
                settings ?? Array.Empty<PluginSettingDefinition>(), commands ?? Array.Empty<PluginSlashCommandDefinition>(), @"C:\plugins\" + id);

        /// <summary>マニフェストを加え、確認済みの有効なプラグインとして設定する。</summary>
        private PluginManifest AddEnabled(PluginManifest manifest, Dictionary<string, string>? values = null)
        {
            _manifests.Add(manifest);
            _config.Data.PluginSetting.Plugins[manifest.Id] = Approved(manifest, values);
            return manifest;
        }

        private static PluginConfig Approved(PluginManifest manifest, Dictionary<string, string>? values = null) => new PluginConfig
        {
            IsEnabled = true,
            ApprovedVersion = manifest.Version,
            ApprovedCommand = manifest.Command,
            ApprovedArgs = manifest.Args.ToList(),
            Values = values ?? new Dictionary<string, string>(),
        };

        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            for (int i = 0; i < 200 && !condition(); i++)
            {
                await Task.Delay(10);
            }

            Assert.True(condition());
        }

        private IReadOnlyList<string> Messages(BotLogKind kind) => _log.Entries.Where(e => e.Kind == kind).Select(e => e.Message).ToArray();

        // ── 起動するプラグイン（仕様 7.6.3） ─────────────────────────────────

        [Fact]
        public async Task StartAsync_StartsOnlyEnabledAndApprovedPlugins_InManifestOrder()
        {
            AddEnabled(Manifest("b.plugin"));
            AddEnabled(Manifest("a.plugin"));
            PluginManifest changed = Manifest("changed", "変わったプラグイン", version: "2.0.0");
            _manifests.Add(changed);
            _config.Data.PluginSetting.Plugins["changed"] = Approved(Manifest("changed", version: "1.0.0"));
            _manifests.Add(Manifest("disabled"));
            _config.Data.PluginSetting.Plugins["disabled"] = new PluginConfig { IsEnabled = false };
            _manifests.Add(Manifest("never.enabled"));
            _config.Data.PluginSetting.Plugins["missing"] = new PluginConfig { IsEnabled = true };

            await CreateService().StartAsync();

            IReadOnlyList<PluginStartInfo> started = Assert.Single(_host.Starts);
            Assert.Equal(new[] { "b.plugin", "a.plugin" }, started.Select(s => s.Manifest.Id));
            Assert.Equal(new[]
            {
                "プラグイン「変わったプラグイン」（changed）は、有効にしたときから内容（バージョン・コマンド・引数）が変わったため、起動しません。「プラグイン」画面で確認し直してください。",
                "有効にしたプラグイン「missing」が plugins フォルダーに見つからない（または読み込めない）ため、起動しません。",
            }, Messages(BotLogKind.System));
            Assert.Equal(new[] { Japanese }, _loaderCultures);
            Assert.Equal(Japanese, _host.Culture);
        }

        [Fact]
        public void IsApproved_ComparesVersionCommandAndArgs()
        {
            PluginManifest manifest = Manifest("p", args: new[] { "server.js", "--flag" });
            PluginConfig config = Approved(manifest);

            Assert.True(PluginService.IsApproved(manifest, config));
            Assert.False(PluginService.IsApproved(manifest with { Version = "1.0.1" }, config));
            Assert.False(PluginService.IsApproved(manifest with { Command = "python" }, config));
            Assert.False(PluginService.IsApproved(manifest with { Args = new[] { "server.js" } }, config));
            Assert.False(PluginService.IsApproved(manifest with { Args = new[] { "--flag", "server.js" } }, config));
            Assert.False(PluginService.IsApproved(manifest, new PluginConfig { IsEnabled = false, ApprovedVersion = "1.0.0", ApprovedCommand = "node", ApprovedArgs = config.ApprovedArgs }));
            Assert.True(PluginService.IsApproved(Manifest("q", args: Array.Empty<string>()), new PluginConfig
            {
                IsEnabled = true, ApprovedVersion = "1.0.0", ApprovedCommand = "node", ApprovedArgs = null!,
            }));
        }

        [Fact]
        public async Task StartAsync_NoSetting_StartsNothing()
        {
            _manifests.Add(Manifest("p"));
            _config.Data.PluginSetting = null!;

            await CreateService().StartAsync();

            Assert.Empty(Assert.Single(_host.Starts));
            Assert.Empty(_log.Entries);
        }

        // ── 設定値の受け渡し（仕様 7.6.3） ───────────────────────────────────

        [Fact]
        public async Task StartAsync_PassesSettingsAsEnvironmentVariables()
        {
            PluginSettingDefinition[] settings =
            {
                new PluginSettingDefinition("CITY", "都市", PluginSettingType.String, "大阪", null, Array.Empty<string>()),
                new PluginSettingDefinition("DAYS", "日数", PluginSettingType.Number, "3", null, Array.Empty<string>()),
                new PluginSettingDefinition("DETAIL", "詳細", PluginSettingType.Boolean, "false", null, Array.Empty<string>()),
                new PluginSettingDefinition("UNIT", "単位", PluginSettingType.Choice, null, null, new[] { "c", "f" }),
                new PluginSettingDefinition("API_KEY", "API キー", PluginSettingType.Secret, null, null, Array.Empty<string>()),
                new PluginSettingDefinition("EMPTY_KEY", "空のキー", PluginSettingType.Secret, null, null, Array.Empty<string>()),
            };
            AddEnabled(Manifest("p", settings: settings), new Dictionary<string, string>
            {
                ["CITY"] = "東京",
                ["DETAIL"] = "true",
                ["API_KEY"] = "enc:秘密の値",
            });

            await CreateService().StartAsync();

            IReadOnlyDictionary<string, string> environment = Assert.Single(Assert.Single(_host.Starts)).EnvironmentVariables!;
            Assert.Equal("東京", environment["CITY"]);
            Assert.Equal("3", environment["DAYS"]);
            Assert.Equal("true", environment["DETAIL"]);
            Assert.False(environment.ContainsKey("UNIT"));
            Assert.Equal("秘密の値", environment["API_KEY"]);
            Assert.False(environment.ContainsKey("EMPTY_KEY"));
            Assert.Empty(_log.Entries);
        }

        [Fact]
        public async Task StartAsync_UndecryptableSecret_IsNotPassed_AndLoggedWithoutValue()
        {
            PluginSettingDefinition[] settings =
            {
                new PluginSettingDefinition("API_KEY", "API キー", PluginSettingType.Secret, null, null, Array.Empty<string>()),
            };
            AddEnabled(Manifest("p", "天気", settings: settings), new Dictionary<string, string> { ["API_KEY"] = "壊れた値" });

            await CreateService().StartAsync();

            Assert.Empty(Assert.Single(Assert.Single(_host.Starts)).EnvironmentVariables!);
            string message = Assert.Single(Messages(BotLogKind.System));
            Assert.Equal("プラグイン「天気」の設定「API キー」を復号できないため、プラグインに渡しません。設定し直してください。", message);
            Assert.DoesNotContain(_log.Entries, e => e.Message.Contains("壊れた値") || (e.ErrorDetail?.Contains("壊れた値") ?? false));
        }

        // ── ツール・コマンド（仕様 7.2.3・7.6.4） ─────────────────────────────

        [Fact]
        public async Task Started_ExposesToolsAndCommands()
        {
            AddEnabled(Manifest("example.weather", "天気", commands: new[]
            {
                new PluginSlashCommandDefinition("get_weather", "weather", "天気を調べます"),
            }));
            PluginService service = CreateService();
            await service.StartAsync();
            Assert.Empty(service.GetKnownTools());

            _host.RaiseStarted("example.weather", "天気", new[]
            {
                new PluginTool("get_weather", "天気", CitySchema),
                new PluginTool("get_forecast", "予報", CitySchema),
            });

            Assert.Equal(new[] { "example_weather__get_weather", "example_weather__get_forecast" }, service.GetKnownTools().Select(t => t.Name));
            Assert.Equal(new[] { "example_weather__get_weather", "example_weather__get_forecast" }, service.GetRunningTools().Select(t => t.Name));
            PluginCommandHandler command = Assert.IsType<PluginCommandHandler>(Assert.Single(service.GetKnownCommands()));
            Assert.Equal("weather", command.Name);
            Assert.Equal("get_weather", command.ToolName);
            Assert.Equal("city", Assert.Single(command.GetDefinition(Japanese).Options!).Name);
            Assert.Same(command, Assert.Single(service.GetActiveCommands()));
        }

        [Fact]
        public async Task Started_CommandWithMissingToolOrUnsupportedOptions_IsSkippedAndLogged()
        {
            AddEnabled(Manifest("p", "天気", commands: new[]
            {
                new PluginSlashCommandDefinition("missing_tool", "missing", "ない"),
                new PluginSlashCommandDefinition("search", "search", "検索"),
                new PluginSlashCommandDefinition("ok", "ok", "OK"),
            }));
            PluginService service = CreateService();
            await service.StartAsync();

            _host.RaiseStarted("p", "天気", new[] { new PluginTool("search", "", ObjectSchema), new PluginTool("ok", "", default) });

            Assert.Equal(new[] { "ok" }, service.GetKnownCommands().Select(c => c.Name));
            await WaitUntilAsync(() => Messages(BotLogKind.System).Count >= 2);
            Assert.Contains("プラグイン「天気」のコマンド「/missing」は、ツール「missing_tool」が見つからないため、登録しません。", Messages(BotLogKind.System));
            Assert.Contains("プラグイン「天気」のコマンド「/search」は、ツール「search」の引数をコマンドの引数にできないため、登録しません。", Messages(BotLogKind.System));
        }

        [Fact]
        public async Task StartAsync_CommandNameConflicts_BuiltInAndEarlierPluginWin()
        {
            AddEnabled(Manifest("first", "一番目", commands: new[]
            {
                new PluginSlashCommandDefinition("t", "reset", "組み込みと重なる"),
                new PluginSlashCommandDefinition("t", "weather", "天気"),
            }));
            AddEnabled(Manifest("second", "二番目", commands: new[] { new PluginSlashCommandDefinition("t", "weather", "天気") }));
            PluginService service = CreateService();

            await service.StartAsync();
            _host.RaiseStarted("second", "二番目", new[] { new PluginTool("t", "", default) });
            _host.RaiseStarted("first", "一番目", new[] { new PluginTool("t", "", default) });

            PluginCommandHandler command = Assert.IsType<PluginCommandHandler>(Assert.Single(service.GetKnownCommands()));
            Assert.Equal("weather", command.Name);
            Assert.Equal("first", command.PluginId);
            Assert.Equal(new[]
            {
                "プラグイン「一番目」のコマンド「/reset」は、ほかのコマンドと名前が重なるため、登録しません。",
                "プラグイン「二番目」のコマンド「/weather」は、ほかのコマンドと名前が重なるため、登録しません。",
            }, Messages(BotLogKind.System).Where(m => m.Contains("重なる")));
        }

        [Fact]
        public async Task StateChanges_UpdateAvailability()
        {
            AddEnabled(Manifest("p", commands: new[] { new PluginSlashCommandDefinition("t", "cmd", "説明") }));
            PluginService service = CreateService();
            await service.StartAsync();
            _host.RaiseStarted("p", "p", new[] { new PluginTool("t", "", default) });

            _host.Raise("p", "p", PluginEventKind.Exited, PluginState.WaitingToRestart);
            Assert.Empty(service.GetRunningTools());
            Assert.Single(service.GetKnownTools());
            Assert.Single(service.GetActiveCommands());

            _host.Raise("p", "p", PluginEventKind.GaveUp, PluginState.Failed);
            Assert.Empty(service.GetRunningTools());
            Assert.Single(service.GetKnownCommands());
            Assert.Empty(service.GetActiveCommands());

            _host.Raise("p", "p", PluginEventKind.Stopped, PluginState.Stopped);
            Assert.Single(service.GetKnownTools());
            Assert.Single(service.GetActiveCommands());
        }

        [Fact]
        public async Task StartAsync_Again_InheritsKnownItemsUntilStarted_AndDropsDisabledPlugins()
        {
            PluginManifest kept = AddEnabled(Manifest("kept", commands: new[] { new PluginSlashCommandDefinition("t", "cmd", "説明") }));
            AddEnabled(Manifest("removed"));
            PluginService service = CreateService();
            await service.StartAsync();
            _host.RaiseStarted("kept", "kept", new[] { new PluginTool("t", "", default) });
            _host.RaiseStarted("removed", "removed", new[] { new PluginTool("x", "", default) });
            _host.Raise("kept", "kept", PluginEventKind.Stopped, PluginState.Stopped);
            _host.Raise("removed", "removed", PluginEventKind.Stopped, PluginState.Stopped);
            _config.Data.PluginSetting.Plugins["removed"].IsEnabled = false;

            await service.StartAsync();

            Assert.Equal(new[] { "kept__t" }, service.GetKnownTools().Select(t => t.Name));
            Assert.Empty(service.GetRunningTools());
            Assert.Equal(new[] { "cmd" }, service.GetActiveCommands().Select(c => c.Name));
            Assert.Equal(kept, Assert.Single(_host.Starts[1]).Manifest);
        }

        [Fact]
        public async Task StateChanges_AreLogged_ErrorsWithDetail()
        {
            AddEnabled(Manifest("p"));
            await CreateService().StartAsync();

            _host.Raise("p", "p", PluginEventKind.StartFailed, PluginState.WaitingToRestart, "詳細: 終了コード 1");
            _host.Raise("p", "p", PluginEventKind.Restarting, PluginState.WaitingToRestart);
            _host.RaiseStarted("p", "p");
            _host.Raise("p", "p", PluginEventKind.Exited, PluginState.WaitingToRestart, "異常終了の詳細");
            _host.Raise("p", "p", PluginEventKind.GaveUp, PluginState.Failed);
            _host.Raise("p", "p", PluginEventKind.Stopped, PluginState.Stopped);

            await WaitUntilAsync(() => _log.Entries.Count == 6);
            Assert.Equal(new[] { "StartFailed p", "Exited p", "GaveUp p" }, Messages(BotLogKind.Error));
            Assert.Equal(new[] { "Restarting p", "started p", "Stopped p" }, Messages(BotLogKind.System));
            Assert.Equal("詳細: 終了コード 1", _log.Entries.First(e => e.Message == "StartFailed p").ErrorDetail);
            Assert.Equal("異常終了の詳細", _log.Entries.First(e => e.Message == "Exited p").ErrorDetail);
        }

        [Fact]
        public async Task StateChanged_UnknownPlugin_IsLoggedButIgnored()
        {
            PluginService service = CreateService();
            await service.StartAsync();

            _host.RaiseStarted("unknown", "unknown", new[] { new PluginTool("t", "", default) });

            Assert.Empty(service.GetKnownTools());
        }

        [Fact]
        public async Task PluginsChanged_IsRaisedOnStartAndStateChange()
        {
            AddEnabled(Manifest("p"));
            PluginService service = CreateService();
            int count = 0;
            service.PluginsChanged += (_, _) => Interlocked.Increment(ref count);

            await service.StartAsync();
            Assert.Equal(1, count);
            _host.RaiseStarted("p", "p");
            Assert.Equal(2, count);
            _host.Raise("p", "p", PluginEventKind.Stopped, PluginState.Stopped);
            Assert.Equal(3, count);
        }

        [Fact]
        public async Task PluginsChanged_HandlerThrows_DoesNotBreakService()
        {
            AddEnabled(Manifest("p"));
            PluginService service = CreateService();
            service.PluginsChanged += (_, _) => throw new InvalidOperationException("handler");

            await service.StartAsync();
            _host.RaiseStarted("p", "p", new[] { new PluginTool("t", "", default) });

            Assert.Single(service.GetRunningTools());
        }

        // ── プリセット（仕様 7.3.5） ───────────────────────────────────────

        [Fact]
        public async Task Started_FetchesPromptsWithoutArguments_AsReadOnlyPresets()
        {
            AddEnabled(Manifest("example.chars", "キャラクター"));
            _host.OnGetPrompt = (_, name, _) => Task.FromResult(name + " の本文");
            PluginService service = CreateService();
            await service.StartAsync();

            _host.RaiseStarted("example.chars", "キャラクター", prompts: new[]
            {
                new PluginPrompt("pirate", "  海賊の口調  ", false),
                new PluginPrompt("translate", "翻訳", true),
                new PluginPrompt("robot", new string('説', 150), false),
            });

            await WaitUntilAsync(() => service.GetPresets().Count == 2);
            PromptPreset[] presets = service.GetPresets().ToArray();
            Assert.Equal(new[] { "キャラクター: pirate", "キャラクター: robot" }, presets.Select(p => p.Name));
            Assert.Equal("plugin:example.chars:pirate", presets[0].Id);
            Assert.Equal("海賊の口調", presets[0].Description);
            Assert.Equal(new string('説', 100), presets[1].Description);
            Assert.Equal("pirate の本文", presets[0].Prompt);
            Assert.All(presets, p => Assert.True(p.IsReadOnly));
            Assert.All(presets, p => Assert.Equal("example.chars", p.PluginId));
        }

        [Fact]
        public async Task Started_LongPresetName_IsSkipped()
        {
            AddEnabled(Manifest("p", new string('名', 95)));
            PluginService service = CreateService();
            await service.StartAsync();
            int changes = 0;
            service.PluginsChanged += (_, _) => Interlocked.Increment(ref changes);

            _host.RaiseStarted("p", "p", prompts: new[] { new PluginPrompt("long_name", "", false), new PluginPrompt("a", "", false) });

            await WaitUntilAsync(() => changes >= 2);
            Assert.Equal(new[] { new string('名', 95) + ": a" }, service.GetPresets().Select(p => p.Name));
        }

        [Fact]
        public async Task Started_PromptFailure_IsLoggedAndSkipped()
        {
            AddEnabled(Manifest("p", "キャラクター"));
            _host.OnGetPrompt = (_, name, _) => name == "broken" ? throw new InvalidOperationException("壊れています") : Task.FromResult("本文");
            PluginService service = CreateService();
            await service.StartAsync();

            _host.RaiseStarted("p", "キャラクター", prompts: new[] { new PluginPrompt("broken", "", false), new PluginPrompt("ok", "", false) });

            await WaitUntilAsync(() => service.GetPresets().Count == 1);
            Assert.Equal("キャラクター: ok", Assert.Single(service.GetPresets()).Name);
            BotLogEntry error = Assert.Single(_log.Entries, e => e.Kind == BotLogKind.Error);
            Assert.Equal("プラグイン「キャラクター」のプロンプト「broken」を取得できませんでした。", error.Message);
            Assert.Contains("壊れています", error.ErrorDetail);
        }

        [Fact]
        public async Task Started_PromptTimeout_IsLoggedAndSkipped()
        {
            AddEnabled(Manifest("p", "キャラクター"));
            _host.OnGetPrompt = async (_, _, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return "never";
            };
            PluginService service = CreateService(TimeSpan.FromMilliseconds(50));
            await service.StartAsync();

            _host.RaiseStarted("p", "キャラクター", prompts: new[] { new PluginPrompt("slow", "", false) });

            await WaitUntilAsync(() => _log.Entries.Any(e => e.Kind == BotLogKind.Error));
            Assert.Empty(service.GetPresets());
        }

        [Fact]
        public async Task Started_PluginStopsWhileFetching_KeepsPreviousPresets()
        {
            AddEnabled(Manifest("p", "キャラクター"));
            PluginService service = CreateService();
            await service.StartAsync();
            _host.RaiseStarted("p", "キャラクター", prompts: new[] { new PluginPrompt("a", "", false) });
            await WaitUntilAsync(() => service.GetPresets().Count == 1);

            _host.OnGetPrompt = (id, _, _) => throw FakePluginHost.NotRunning(id);
            int changes = 0;
            service.PluginsChanged += (_, _) => Interlocked.Increment(ref changes);
            _host.RaiseStarted("p", "キャラクター", prompts: new[] { new PluginPrompt("b", "", false) });
            await Task.Delay(100, TestContext.Current.CancellationToken);

            Assert.Equal("キャラクター: a", Assert.Single(service.GetPresets()).Name);
            Assert.DoesNotContain(_log.Entries, e => e.Kind == BotLogKind.Error);
            Assert.Equal(1, changes);
        }

        [Fact]
        public async Task Started_NoPrompts_ClearsPresets()
        {
            AddEnabled(Manifest("p", "キャラクター"));
            PluginService service = CreateService();
            await service.StartAsync();
            _host.RaiseStarted("p", "キャラクター", prompts: new[] { new PluginPrompt("a", "", false) });
            await WaitUntilAsync(() => service.GetPresets().Count == 1);

            _host.RaiseStarted("p", "キャラクター");

            Assert.Empty(service.GetPresets());
        }

        [Fact]
        public async Task GetPresets_ReturnsCopies()
        {
            AddEnabled(Manifest("p", "キャラクター"));
            PluginService service = CreateService();
            await service.StartAsync();
            _host.RaiseStarted("p", "キャラクター", prompts: new[] { new PluginPrompt("a", "", false) });
            await WaitUntilAsync(() => service.GetPresets().Count == 1);

            service.GetPresets()[0].Prompt = "変更";

            Assert.Equal("本文: a", service.GetPresets()[0].Prompt);
        }

        // ── 起動・停止・言語 ─────────────────────────────────────────────

        [Fact]
        public async Task StartAsync_HostThrows_IsLogged()
        {
            AddEnabled(Manifest("p"));
            _host.StartException = new InvalidOperationException("起動の失敗");

            await CreateService().StartAsync();

            BotLogEntry error = Assert.Single(_log.Entries);
            Assert.Equal(BotLogKind.Error, error.Kind);
            Assert.Equal("プラグインを起動できませんでした。", error.Message);
            Assert.Contains("起動の失敗", error.ErrorDetail);
        }

        [Fact]
        public async Task StartAsync_FirstAttemptsFail_IsLogged()
        {
            AddEnabled(Manifest("p"));
            _host.StartResult = Task.FromException(new InvalidOperationException("待つ間の失敗"));

            await CreateService().StartAsync();

            Assert.Contains("待つ間の失敗", Assert.Single(_log.Entries).ErrorDetail);
        }

        [Fact]
        public async Task StopAsync_WhileWaitingForFirstAttempts_StopsAfterStart()
        {
            AddEnabled(Manifest("p"));
            TaskCompletionSource firstAttempts = new TaskCompletionSource();
            _host.StartResult = firstAttempts.Task;
            PluginService service = CreateService();

            Task start = service.StartAsync();
            await service.StopAsync();

            Assert.Equal(new[] { "Start", "Stop" }, _host.Calls);
            Assert.False(start.IsCompleted);
            firstAttempts.SetResult();
            await start;
        }

        [Fact]
        public async Task UpdateCulture_SetsHostCulture_AndStartUsesCurrentCulture()
        {
            PluginService service = CreateService();
            service.UpdateCulture(English);
            Assert.Equal(English, _host.Culture);

            _culture = English;
            AddEnabled(Manifest("p", "天気", version: "2.0.0"));
            _config.Data.PluginSetting.Plugins["p"].ApprovedVersion = "1.0.0";
            await service.StartAsync();

            Assert.Equal(new[] { English }, _loaderCultures);
            Assert.StartsWith("The plugin \"天気\" (p) was not started", Assert.Single(_log.Entries).Message);
        }

        // ── 「プラグイン」画面からの設定（仕様 7.6.3） ─────────────────────────

        [Fact]
        public void Enable_SavesApprovedContents_KeepingValues()
        {
            PluginManifest manifest = Manifest("p", version: "2.0.0", args: new[] { "server.js", "--x" });
            PluginService service = CreateService();
            service.SetValue("p", "CITY", "東京");

            service.Enable(manifest);

            PluginConfig config = service.GetConfig("p")!;
            Assert.True(config.IsEnabled);
            Assert.Equal("2.0.0", config.ApprovedVersion);
            Assert.Equal("node", config.ApprovedCommand);
            Assert.Equal(new[] { "server.js", "--x" }, config.ApprovedArgs);
            Assert.Equal("東京", config.Values["CITY"]);
            Assert.True(PluginService.IsApproved(manifest, config));
            Assert.True(new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json")).Data.PluginSetting.Plugins["p"].IsEnabled);
        }

        [Fact]
        public void Disable_KeepsApprovedContentsAndValues()
        {
            PluginService service = CreateService();
            service.Enable(Manifest("p"));
            service.SetValue("p", "CITY", "東京");

            service.Disable("p");

            PluginConfig config = service.GetConfig("p")!;
            Assert.False(config.IsEnabled);
            Assert.Equal("1.0.0", config.ApprovedVersion);
            Assert.Equal("東京", config.Values["CITY"]);
        }

        [Fact]
        public void SetValue_NullRemovesValue_AndGetConfigReturnsCopy()
        {
            PluginService service = CreateService();
            Assert.Null(service.GetConfig("p"));

            service.SetValue("p", "CITY", "東京");
            service.GetConfig("p")!.Values["CITY"] = "変更";
            Assert.Equal("東京", service.GetConfig("p")!.Values["CITY"]);
            Assert.False(service.GetConfig("p")!.IsEnabled);

            service.SetValue("p", "CITY", null);
            Assert.Empty(service.GetConfig("p")!.Values);
        }

        [Fact]
        public void SetSecret_SavesEncrypted_AndReportsState()
        {
            PluginService service = CreateService();
            Assert.Equal(PluginSecretState.NotSet, service.GetSecretState("p", "API_KEY"));

            service.SetSecret("p", "API_KEY", "秘密の値");

            Assert.Equal("enc:秘密の値", service.GetConfig("p")!.Values["API_KEY"]);
            Assert.Equal(PluginSecretState.Set, service.GetSecretState("p", "API_KEY"));
            Assert.DoesNotContain("\"秘密の値\"", File.ReadAllText(Path.Combine(_tempDir, "setting.json")));

            service.SetValue("p", "API_KEY", "壊れた値");
            Assert.Equal(PluginSecretState.Undecryptable, service.GetSecretState("p", "API_KEY"));

            service.SetSecret("p", "API_KEY", "");
            Assert.Equal(PluginSecretState.NotSet, service.GetSecretState("p", "API_KEY"));
            Assert.False(service.GetConfig("p")!.Values.ContainsKey("API_KEY"));
        }

        [Fact]
        public void Config_NullCollectionsInSettingFile_AreHandled()
        {
            _config.Data.PluginSetting = null!;
            PluginService service = CreateService();
            Assert.Null(service.GetConfig("p"));
            Assert.Equal(PluginSecretState.NotSet, service.GetSecretState("p", "K"));

            _config.Data.PluginSetting = new PluginSettingData { Plugins = new Dictionary<string, PluginConfig> { ["p"] = new PluginConfig { Values = null!, ApprovedArgs = null! } } };
            service.SetValue("p", "K", "v");

            Assert.Equal("v", service.GetConfig("p")!.Values["K"]);
            Assert.Empty(service.GetConfig("p")!.ApprovedArgs);
        }

        [Fact]
        public async Task IsActive_TrueBetweenStartAndStop()
        {
            PluginService service = CreateService();
            Assert.False(service.IsActive);

            await service.StartAsync();
            Assert.True(service.IsActive);

            await service.StopAsync();
            Assert.False(service.IsActive);
        }

        [Fact]
        public async Task ApplyChangesAsync_WhileActive_RestartsWithNewSettings()
        {
            AddEnabled(Manifest("a"));
            _manifests.Add(Manifest("b"));
            PluginService service = CreateService();
            await service.StartAsync();

            service.Enable(Manifest("b"));
            await service.ApplyChangesAsync();

            Assert.Equal(2, _host.Starts.Count);
            Assert.Equal(new[] { "a", "b" }, _host.Starts[1].Select(s => s.Manifest.Id));
        }

        [Fact]
        public async Task ApplyChangesAsync_WhileStopped_RemovesDisabledPluginsWithoutStarting()
        {
            AddEnabled(Manifest("kept"));
            AddEnabled(Manifest("removed"));
            PluginService service = CreateService();
            await service.StartAsync();
            _host.RaiseStarted("kept", "kept", new[] { new PluginTool("t", "", default) });
            _host.RaiseStarted("removed", "removed", new[] { new PluginTool("t", "", default) }, new[] { new PluginPrompt("p", "", false) });
            await WaitUntilAsync(() => service.GetPresets().Count == 1);
            await service.StopAsync();
            int changes = 0;
            service.PluginsChanged += (_, _) => Interlocked.Increment(ref changes);

            service.Disable("removed");
            await service.ApplyChangesAsync();

            Assert.Single(_host.Starts);
            Assert.Equal(new[] { "kept__t" }, service.GetKnownTools().Select(t => t.Name));
            Assert.Empty(service.GetPresets());
            Assert.Null(service.GetState("removed"));
            Assert.Equal(1, changes);

            // 変わらなければ通知しない
            await service.ApplyChangesAsync();
            Assert.Equal(1, changes);
        }

        [Fact]
        public async Task GetState_ReturnsStateOfStartedPlugins()
        {
            AddEnabled(Manifest("p"));
            PluginService service = CreateService();
            Assert.Null(service.GetState("p"));

            await service.StartAsync();
            Assert.Equal(PluginState.Starting, service.GetState("p"));

            _host.RaiseStarted("p", "p");
            Assert.Equal(PluginState.Running, service.GetState("p"));
            Assert.Null(service.GetState("other"));
        }

        [Fact]
        public void LoadManifests_UsesCurrentCulture()
        {
            _manifests.Add(Manifest("p"));
            _culture = English;

            PluginDiscoveryResult result = CreateService().LoadManifests();

            Assert.Equal("p", Assert.Single(result.Manifests).Id);
            Assert.Equal(new[] { English }, _loaderCultures);
        }
    }
}
