using System.Globalization;
using System.IO;
using DiscordBotLib;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBotTests.Fakes;

namespace DiscordLLMChatBotTests.Services
{
    public class BotControlServiceTests : IDisposable
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private readonly string _tempDir;
        private readonly List<string> _calls = new List<string>();
        private readonly FakeDiscordBotClient _discord;
        private readonly FakeOllamaClient _ollama = new FakeOllamaClient();
        private readonly FakeChatBotService _chatBot;
        private readonly FakeSlashCommandService _slashCommands;
        private readonly FakeCommandRegistrationService _registration = new FakeCommandRegistrationService();
        private readonly FakeTokenProtector _tokenProtector = new FakeTokenProtector();
        private readonly FakeBotLogService _log = new FakeBotLogService();
        private readonly Setting<AppConfig> _config;
        private CultureInfo _culture = Japanese;

        public BotControlServiceTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _config = new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json"), onLoad: false);
            _discord = new FakeDiscordBotClient(_calls);
            _chatBot = new FakeChatBotService(_calls);
            _slashCommands = new FakeSlashCommandService(_calls);
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        private BotSettingData Bot => _config.Data.BotSetting;

        private BotControlService CreateService()
            => new BotControlService(_discord, _ollama, _chatBot, _slashCommands, _registration, _tokenProtector, _log, _config, () => _culture);

        /// <summary>起動に必要な設定（トークン・モデル）をそろえる。</summary>
        private void SetValidSettings()
        {
            Bot.EncryptedDiscordToken = _tokenProtector.Protect("secret-token");
            Bot.Model = "gemma3:12b";
        }

        private IEnumerable<BotLogEntry> SystemLogs => _log.Entries.Where(e => e.Kind == BotLogKind.System);

        private IEnumerable<BotLogEntry> ErrorLogs => _log.Entries.Where(e => e.Kind == BotLogKind.Error);

        // ── 状態 ───────────────────────────────────────────────────────────

        [Fact]
        public void State_And_BotUserName_ComeFromDiscordClient()
        {
            BotControlService service = CreateService();
            _discord.BotUserName = "MyBot";
            _discord.SetState(BotConnectionState.Running);

            Assert.Equal(BotConnectionState.Running, service.State);
            Assert.Equal("MyBot", service.BotUserName);
        }

        [Theory]
        [InlineData(BotConnectionState.Stopped, false)]
        [InlineData(BotConnectionState.Error, false)]
        [InlineData(BotConnectionState.Connecting, true)]
        [InlineData(BotConnectionState.Running, true)]
        [InlineData(BotConnectionState.Stopping, true)]
        public void IsStopRequiredBeforeExit_DependsOnState(BotConnectionState state, bool expected)
        {
            BotControlService service = CreateService();
            _discord.SetState(state);

            Assert.Equal(expected, service.IsStopRequiredBeforeExit);
        }

        [Fact]
        public void StateChanged_IsForwarded()
        {
            BotControlService service = CreateService();
            List<BotConnectionStateChangedEventArgs> raised = new List<BotConnectionStateChangedEventArgs>();
            service.StateChanged += (_, e) => raised.Add(e);

            _discord.SetState(BotConnectionState.Connecting);

            Assert.Equal(BotConnectionState.Connecting, Assert.Single(raised).NewState);
        }

        // ── 不足している設定（仕様 3.2） ─────────────────────────────────────

        [Fact]
        public void GetMissingSettings_AllSet_ReturnsNone()
        {
            SetValidSettings();

            Assert.Equal(MissingBotSettings.None, CreateService().GetMissingSettings());
        }

        [Fact]
        public void GetMissingSettings_NothingSet_ReturnsTokenAndModel()
        {
            Assert.Equal(MissingBotSettings.Token | MissingBotSettings.Model, CreateService().GetMissingSettings());
        }

        [Fact]
        public void GetMissingSettings_UndecryptableToken_TreatedAsMissing()
        {
            SetValidSettings();
            Bot.EncryptedDiscordToken = "別の PC で暗号化された値";

            Assert.Equal(MissingBotSettings.Token, CreateService().GetMissingSettings());
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void GetMissingSettings_EmptyModel_ReturnsModel(string model)
        {
            SetValidSettings();
            Bot.Model = model;

            Assert.Equal(MissingBotSettings.Model, CreateService().GetMissingSettings());
        }

        [Fact]
        public void FormatMissingSettings_JapaneseAndEnglish()
        {
            BotControlService service = CreateService();
            MissingBotSettings both = MissingBotSettings.Token | MissingBotSettings.Model;

            Assert.Equal("Discord トークン、使用モデル", service.FormatMissingSettings(both, Japanese));
            Assert.Equal("Discord token, model", service.FormatMissingSettings(both, English));
            Assert.Equal("使用モデル", service.FormatMissingSettings(MissingBotSettings.Model, Japanese));
            Assert.Equal(string.Empty, service.FormatMissingSettings(MissingBotSettings.None, Japanese));
        }

        // ── 起動 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task StartAsync_ValidSettings_StartsWithDecryptedTokenAndAppliesSettings()
        {
            SetValidSettings();
            Bot.OllamaUrl = "http://192.168.0.10:11434";
            _culture = English;
            BotControlService service = CreateService();

            await service.StartAsync();

            Assert.Equal(new[] { "Start:secret-token" }, _calls);
            Assert.Equal("http://192.168.0.10:11434/", _ollama.BaseAddress.AbsoluteUri);
            Assert.Equal(English, _discord.Culture);
            Assert.Equal(English, _ollama.Culture);
            Assert.Equal(BotConnectionState.Running, service.State);
        }

        [Fact]
        public async Task StartAsync_LogsStartingAndConnected()
        {
            SetValidSettings();
            BotControlService service = CreateService();

            await service.StartAsync();

            Assert.Equal(
                new[] { "ボットを起動しています。", "Discord に接続しました（TestBot）。" },
                SystemLogs.Select(e => e.Message));
        }

        [Fact]
        public async Task StartAsync_MissingSettings_ThrowsAndDoesNotStart()
        {
            BotControlService service = CreateService();

            InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync());

            Assert.Equal("必要な設定（Discord トークン、使用モデル）がないため、ボットを起動できません。", ex.Message);
            Assert.Empty(_calls);
        }

        [Fact]
        public async Task StartAsync_UndecryptableToken_LogsAndThrows()
        {
            SetValidSettings();
            Bot.EncryptedDiscordToken = "別の PC で暗号化された値";
            BotControlService service = CreateService();

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync());

            Assert.Contains(SystemLogs, e => e.Message.StartsWith("保存されている Discord トークンを復号できませんでした。"));
            Assert.Empty(_calls);
        }

        [Fact]
        public async Task StartAsync_InvalidOllamaUrl_LogsErrorAndThrows()
        {
            SetValidSettings();
            Bot.OllamaUrl = "localhost:11434";
            BotControlService service = CreateService();

            InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync());

            Assert.Equal("Ollama の URL が正しくありません: localhost:11434", ex.Message);
            Assert.Equal(ex.Message, Assert.Single(ErrorLogs).Message);
            Assert.Empty(_calls);
        }

        [Fact]
        public async Task StartAsync_LoginFails_LogsErrorOnceAndThrows()
        {
            SetValidSettings();
            DiscordBotException loginError = new DiscordBotException("Discord の認証に失敗しました。");
            _discord.OnStart = _ =>
            {
                _discord.SetState(BotConnectionState.Connecting);
                _discord.SetState(BotConnectionState.Error, loginError);
                throw loginError;
            };
            BotControlService service = CreateService();

            DiscordBotException ex = await Assert.ThrowsAsync<DiscordBotException>(() => service.StartAsync());

            Assert.Same(loginError, ex);
            BotLogEntry error = Assert.Single(ErrorLogs);
            Assert.Equal("Discord の認証に失敗しました。", error.Message);
            Assert.StartsWith("DiscordBotLib.DiscordBotException: Discord の認証に失敗しました。", error.ErrorDetail);
        }

        // ── 状態の変化のログ ───────────────────────────────────────────────

        [Fact]
        public void StateChanged_Reconnecting_LogsSystemWithDetail()
        {
            CreateService();
            _discord.SetState(BotConnectionState.Running);

            _discord.SetState(BotConnectionState.Connecting, new IOException("接続が切れました"));

            BotLogEntry log = Assert.Single(SystemLogs, e => e.Message.StartsWith("Discord との接続が切れました。"));
            Assert.Equal("System.IO.IOException: 接続が切れました", log.ErrorDetail);
        }

        [Fact]
        public void StateChanged_FatalDisconnect_LogsError()
        {
            CreateService();
            _discord.SetState(BotConnectionState.Running);

            _discord.SetState(BotConnectionState.Error, new DiscordBotException("Message Content Intent を有効にしてください。"));

            Assert.Equal("Message Content Intent を有効にしてください。", Assert.Single(ErrorLogs).Message);
        }

        [Fact]
        public void StateChanged_ConnectingFromStopped_IsNotLoggedAsReconnect()
        {
            CreateService();

            _discord.SetState(BotConnectionState.Connecting);

            Assert.Empty(_log.Entries);
        }

        [Fact]
        public void StateChanged_LogsInCurrentCulture()
        {
            CreateService();
            _culture = English;
            _discord.BotUserName = "MyBot";

            _discord.SetState(BotConnectionState.Running);

            Assert.Equal("Connected to Discord (MyBot).", Assert.Single(SystemLogs).Message);
        }

        // ── 受信 ───────────────────────────────────────────────────────────

        [Fact]
        public void MessageReceived_IsForwardedToChatBotService()
        {
            CreateService();
            FakeIncomingMessage message = new FakeIncomingMessage();

            _discord.RaiseMessage(message);

            Assert.Same(message, Assert.Single(_chatBot.Enqueued));
        }

        // ── 停止（仕様 3.2） ─────────────────────────────────────────────────

        [Fact]
        public async Task StopAsync_CancelsChatThenWaitsThenDisconnects()
        {
            SetValidSettings();
            BotControlService service = CreateService();
            await service.StartAsync();
            _calls.Clear();

            await service.StopAsync();

            Assert.Equal(new[] { "CancelAll", "SlashCancelAll", "WhenIdle", "SlashWhenIdle", "Stop" }, _calls);
            Assert.Equal(BotConnectionState.Stopped, service.State);
            Assert.Equal("ボットを停止しました。", SystemLogs.Last().Message);
        }

        // ── スラッシュコマンド（仕様 7.2） ─────────────────────────────────

        [Fact]
        public void GetGuilds_ComesFromDiscordClient()
        {
            BotControlService service = CreateService();
            _discord.Guilds.Add(new GuildInfo(1, "サーバー", Array.Empty<GuildChannelInfo>(), Array.Empty<GuildRoleInfo>()));
            Assert.Empty(service.GetGuilds());

            _discord.SetState(BotConnectionState.Running);

            Assert.Equal("サーバー", Assert.Single(service.GetGuilds()).Name);
        }

        [Fact]
        public void SlashCommandReceived_EnqueuedToSlashCommandService()
        {
            CreateService();
            FakeSlashCommandContext command = new FakeSlashCommandContext();

            _discord.RaiseSlashCommand(command);

            Assert.Same(command, Assert.Single(_slashCommands.Enqueued));
            Assert.Empty(_chatBot.Enqueued);
        }

        [Fact]
        public void AutocompleteReceived_EnqueuedToSlashCommandService()
        {
            CreateService();
            FakeAutocompleteContext request = new FakeAutocompleteContext();

            _discord.RaiseAutocomplete(request);

            Assert.Same(request, Assert.Single(_slashCommands.EnqueuedAutocompletes));
        }

        [Fact]
        public void GuildsChanged_RequestsCommandSyncAndIsForwarded()
        {
            BotControlService service = CreateService();
            int forwarded = 0;
            service.GuildsChanged += (_, _) => forwarded++;

            _discord.RaiseGuildsChanged();

            Assert.Equal(1, _registration.SyncRequests);
            Assert.Equal(1, forwarded);
        }

        [Fact]
        public void Running_RequestsCommandSync()
        {
            CreateService();

            _discord.SetState(BotConnectionState.Running);

            Assert.Equal(1, _registration.SyncRequests);
        }

        [Fact]
        public void Reconnected_RequestsCommandSyncAgain()
        {
            CreateService();
            _discord.SetState(BotConnectionState.Running);
            _discord.SetState(BotConnectionState.Connecting);
            _discord.SetState(BotConnectionState.Running);

            Assert.Equal(2, _registration.SyncRequests);
        }

        [Fact]
        public void OtherStates_DoNotRequestCommandSync()
        {
            CreateService();
            _discord.SetState(BotConnectionState.Connecting);
            _discord.SetState(BotConnectionState.Error, new DiscordBotException("失敗"));

            Assert.Equal(0, _registration.SyncRequests);
        }

        [Fact]
        public void UpdateCulture_RequestsCommandSync()
        {
            BotControlService service = CreateService();

            service.UpdateCulture(English);

            Assert.Equal(1, _registration.SyncRequests);
        }

        [Fact]
        public void CommandGuildIdsChanged_RequestsCommandSync()
        {
            CreateService();

            Bot.CommandGuildIds = new List<ulong> { 1 };

            Assert.Equal(1, _registration.SyncRequests);
        }

        [Fact]
        public async Task CommandGuildIdsChanged_AfterConfigReload_RequestsCommandSync()
        {
            BotControlService service = CreateService();
            _config.Data = new AppConfig();
            await service.RunStartupAsync();
            int before = _registration.SyncRequests;

            Bot.CommandGuildIds = new List<ulong> { 1 };

            Assert.Equal(before + 1, _registration.SyncRequests);
        }

        // ── 言語・Ollama の URL の反映 ───────────────────────────────────────

        [Fact]
        public void UpdateCulture_AppliesToBothLibraries()
        {
            BotControlService service = CreateService();

            service.UpdateCulture(English);

            Assert.Equal(English, _discord.Culture);
            Assert.Equal(English, _ollama.Culture);
        }

        [Fact]
        public void OllamaUrlChanged_ValidUrl_AppliedImmediately()
        {
            CreateService();

            Bot.OllamaUrl = "http://other-host:11434";

            Assert.Equal("http://other-host:11434/", _ollama.BaseAddress.AbsoluteUri);
        }

        [Fact]
        public void OllamaUrlChanged_InvalidUrl_Ignored()
        {
            CreateService();
            Uri before = _ollama.BaseAddress;

            Bot.OllamaUrl = "入力途中の URL";

            Assert.Equal(before, _ollama.BaseAddress);
        }

        [Fact]
        public async Task OllamaUrlChanged_AfterConfigReloaded_FollowsNewSettingObject()
        {
            BotControlService service = CreateService();
            _config.Data = new AppConfig();
            await service.RunStartupAsync();

            _config.Data.BotSetting.OllamaUrl = "http://reloaded:11434";

            Assert.Equal("http://reloaded:11434/", _ollama.BaseAddress.AbsoluteUri);
        }

        // ── 起動時の処理（仕様 3.3・4.3） ───────────────────────────────────

        [Fact]
        public async Task RunStartupAsync_DeletesExpiredLogsWithRetentionDays()
        {
            Bot.LogRetentionDays = 7;
            _log.DeletedCountToReturn = 3;

            await CreateService().RunStartupAsync();

            Assert.Equal(new[] { 7 }, _log.DeleteExpiredLogsCalls);
            Assert.Equal("保持期間を過ぎたログファイルを 3 件削除しました。", Assert.Single(SystemLogs).Message);
        }

        [Fact]
        public async Task RunStartupAsync_NothingDeleted_DoesNotLog()
        {
            await CreateService().RunStartupAsync();

            Assert.Empty(_log.Entries);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(1000, 365)]
        public async Task RunStartupAsync_RetentionDaysOutOfRange_Clamped(int configured, int expected)
        {
            Bot.LogRetentionDays = configured;

            await CreateService().RunStartupAsync();

            Assert.Equal(new[] { expected }, _log.DeleteExpiredLogsCalls);
        }

        [Fact]
        public async Task RunStartupAsync_DeleteFails_LogsErrorAndContinues()
        {
            SetValidSettings();
            Bot.AutoStart = true;
            _log.OnDeleteExpiredLogs = _ => throw new UnauthorizedAccessException("削除できません");

            await CreateService().RunStartupAsync();

            Assert.Contains(ErrorLogs, e => e.Message == "削除できません");
            Assert.Contains("Start:secret-token", _calls);
        }

        [Fact]
        public async Task RunStartupAsync_AutoStartDisabled_DoesNotStart()
        {
            SetValidSettings();
            Bot.AutoStart = false;

            await CreateService().RunStartupAsync();

            Assert.Empty(_calls);
        }

        [Fact]
        public async Task RunStartupAsync_AutoStartEnabled_Starts()
        {
            SetValidSettings();
            Bot.AutoStart = true;

            await CreateService().RunStartupAsync();

            Assert.Equal(new[] { "Start:secret-token" }, _calls);
        }

        [Fact]
        public async Task RunStartupAsync_AutoStartWithMissingSettings_LogsSkippedAndDoesNotStart()
        {
            Bot.AutoStart = true;
            Bot.Model = "gemma3:12b";

            await CreateService().RunStartupAsync();

            Assert.Empty(_calls);
            Assert.Equal(
                "必要な設定（Discord トークン）がないため、ボットを自動起動しませんでした。",
                Assert.Single(SystemLogs).Message);
        }

        [Fact]
        public async Task RunStartupAsync_AutoStartWithUndecryptableToken_LogsDecryptFailureAndSkipped()
        {
            SetValidSettings();
            Bot.EncryptedDiscordToken = "別の PC で暗号化された値";
            Bot.AutoStart = true;

            await CreateService().RunStartupAsync();

            Assert.Empty(_calls);
            Assert.Collection(SystemLogs,
                e => Assert.StartsWith("保存されている Discord トークンを復号できませんでした。", e.Message),
                e => Assert.StartsWith("必要な設定（Discord トークン）がないため", e.Message));
        }

        [Fact]
        public async Task RunStartupAsync_AutoStartLoginFails_DoesNotThrow()
        {
            SetValidSettings();
            Bot.AutoStart = true;
            _discord.OnStart = _ =>
            {
                DiscordBotException error = new DiscordBotException("認証失敗");
                _discord.SetState(BotConnectionState.Error, error);
                throw error;
            };

            await CreateService().RunStartupAsync();

            Assert.Equal("認証失敗", Assert.Single(ErrorLogs).Message);
        }

        [Fact]
        public async Task RunStartupAsync_AppliesCurrentCulture()
        {
            _culture = English;

            await CreateService().RunStartupAsync();

            Assert.Equal(English, _discord.Culture);
            Assert.Equal(English, _ollama.Culture);
        }

        [Fact]
        public async Task LogWriteFails_StartStillWorks()
        {
            SetValidSettings();
            _log.ThrowOnWrite = true;
            BotControlService service = CreateService();

            await service.StartAsync();

            Assert.Equal(BotConnectionState.Running, service.State);
        }

        // ── プラグイン（仕様 7.6.4） ───────────────────────────────────────

        private BotControlService CreateServiceWithPlugins(FakePluginService plugins)
            => new BotControlService(_discord, _ollama, _chatBot, _slashCommands, _registration, _tokenProtector, _log, _config, () => _culture, plugins);

        [Fact]
        public async Task StartAsync_StartsPluginsBeforeConnectingWithoutWaiting()
        {
            SetValidSettings();
            FakePluginService plugins = new FakePluginService(_calls) { StartResult = new TaskCompletionSource().Task };
            BotControlService service = CreateServiceWithPlugins(plugins);

            await service.StartAsync();

            Assert.Equal(new[] { "PluginStart", "Start:secret-token" }, _calls);
            Assert.Equal(BotConnectionState.Running, service.State);
        }

        [Fact]
        public async Task StartAsync_MissingSettings_DoesNotStartPlugins()
        {
            FakePluginService plugins = new FakePluginService(_calls);
            BotControlService service = CreateServiceWithPlugins(plugins);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync());

            Assert.DoesNotContain("PluginStart", _calls);
        }

        [Fact]
        public async Task StartAsync_LoginFails_StopsPlugins()
        {
            SetValidSettings();
            DiscordBotException loginError = new DiscordBotException("Discord の認証に失敗しました。");
            _discord.OnStart = _ => throw loginError;
            FakePluginService plugins = new FakePluginService(_calls);
            BotControlService service = CreateServiceWithPlugins(plugins);

            await Assert.ThrowsAsync<DiscordBotException>(() => service.StartAsync());

            Assert.Equal(new[] { "PluginStart", "Start:secret-token", "PluginStop" }, _calls);
        }

        [Fact]
        public async Task StopAsync_StopsPluginsAfterDisconnecting()
        {
            SetValidSettings();
            FakePluginService plugins = new FakePluginService(_calls);
            BotControlService service = CreateServiceWithPlugins(plugins);
            await service.StartAsync();
            _calls.Clear();

            await service.StopAsync();

            Assert.Equal(new[] { "CancelAll", "SlashCancelAll", "WhenIdle", "SlashWhenIdle", "Stop", "PluginStop" }, _calls);
        }

        [Fact]
        public async Task FatalDisconnect_StopsPlugins()
        {
            SetValidSettings();
            FakePluginService plugins = new FakePluginService(_calls);
            BotControlService service = CreateServiceWithPlugins(plugins);
            await service.StartAsync();
            _calls.Clear();

            _discord.SetState(BotConnectionState.Error, new DiscordBotException("回復しない切断"));

            Assert.Equal(new[] { "PluginStop" }, _calls);
        }

        [Fact]
        public void UpdateCulture_AppliesToPlugins()
        {
            FakePluginService plugins = new FakePluginService(_calls);
            BotControlService service = CreateServiceWithPlugins(plugins);

            service.UpdateCulture(English);

            Assert.Equal(new[] { English }, plugins.Cultures);
        }

    }
}
