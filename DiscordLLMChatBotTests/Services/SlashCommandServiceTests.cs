using System.Globalization;
using System.IO;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBotTests.Fakes;

namespace DiscordLLMChatBotTests.Services
{
    public class SlashCommandServiceTests : IDisposable
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private readonly string _tempDir;
        private readonly PermissionService _permissions;
        private readonly FakeBotLogService _log = new FakeBotLogService();
        private readonly FakeSlashCommandHandler _reset = new FakeSlashCommandHandler("reset");
        private readonly FakeSlashCommandHandler _model = new FakeSlashCommandHandler("model");
        private CultureInfo _culture = Japanese;

        public SlashCommandServiceTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _permissions = new PermissionService(new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json"), onLoad: false));
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        private SlashCommandService CreateService(TimeSpan? autocompleteTimeout = null)
            => new SlashCommandService(new[] { _reset, _model }, _permissions, _log, () => _culture, autocompleteTimeout);

        private static async Task RunAsync(SlashCommandService service, ISlashCommandContext command)
        {
            service.Enqueue(command);
            await service.WhenIdleAsync();
        }

        private static async Task RunAsync(SlashCommandService service, IAutocompleteContext request)
        {
            service.EnqueueAutocomplete(request);
            await service.WhenIdleAsync();
        }

        // ── 登録するコマンドの定義 ─────────────────────────────────────────

        [Fact]
        public void GetCommandDefinitions_EnabledOnly_InHandlerOrder()
        {
            SlashCommandService service = CreateService();
            Assert.Equal(new[] { "reset", "model" }, service.GetCommandDefinitions(Japanese).Select(d => d.Name));

            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission { IsEnabled = false });

            Assert.Equal(new[] { "model" }, service.GetCommandDefinitions(Japanese).Select(d => d.Name));
        }

        [Fact]
        public void CommandNames_IncludeDisabled()
        {
            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission { IsEnabled = false });

            Assert.Equal(new[] { "reset", "model" }, CreateService().CommandNames);
        }

        [Fact]
        public void GetCommandDefinitions_UsesCulture()
        {
            Assert.Equal("reset (en)", CreateService().GetCommandDefinitions(English)[0].Description);
        }

        // ── 実行 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task Enqueue_Allowed_ExecutesWithCurrentCulture()
        {
            CultureInfo? usedCulture = null;
            _reset.OnExecute = (context, culture, token) =>
            {
                usedCulture = culture;
                return context.RespondAsync("done", true, token);
            };
            _culture = English;
            FakeSlashCommandContext command = new FakeSlashCommandContext { CommandName = "reset" };

            await RunAsync(CreateService(), command);

            Assert.Equal(1, _reset.ExecuteCount);
            Assert.Equal(English, usedCulture);
            Assert.Equal(new[] { "Respond:ephemeral:done" }, command.Calls);
        }

        [Fact]
        public async Task Enqueue_LogsReceivedWithCommandText()
        {
            FakeSlashCommandContext command = new FakeSlashCommandContext
            {
                CommandName = "model",
                IsUserAdministrator = true,
                UserDisplayName = "はなこ",
                Options = new Dictionary<string, object?> { ["name"] = "gemma3:12b" },
            };

            await RunAsync(CreateService(), command);

            BotLogEntry received = Assert.Single(_log.Entries);
            Assert.Equal(BotLogKind.Received, received.Kind);
            Assert.Equal("/model name:gemma3:12b", received.Message);
            Assert.Equal("テストサーバー#general", received.Location);
            Assert.Equal("はなこ", received.Author);
        }

        [Fact]
        public async Task Enqueue_NoPermission_RespondsWithoutExecuting()
        {
            // /model は既定で管理者のみ
            FakeSlashCommandContext command = new FakeSlashCommandContext { CommandName = "model", IsUserAdministrator = false };

            await RunAsync(CreateService(), command);

            Assert.Equal(0, _model.ExecuteCount);
            Assert.Equal(new[] { "Respond:ephemeral:このコマンドを使う権限がありません。" }, command.Calls);
        }

        [Fact]
        public async Task Enqueue_Disabled_RespondsNoPermission()
        {
            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission { IsEnabled = false });
            FakeSlashCommandContext command = new FakeSlashCommandContext { CommandName = "reset" };

            await RunAsync(CreateService(), command);

            Assert.Equal(0, _reset.ExecuteCount);
            Assert.Equal(new[] { "Respond:ephemeral:このコマンドを使う権限がありません。" }, command.Calls);
        }

        [Fact]
        public async Task Enqueue_UnknownCommand_RespondsNoPermission()
        {
            // 権限で有効にしてあっても、処理のないコマンドは実行しない
            _permissions.SetPermission(FeatureKind.Command, "old", new FeaturePermission { IsEnabled = true });
            _culture = English;
            FakeSlashCommandContext command = new FakeSlashCommandContext { CommandName = "old" };

            await RunAsync(CreateService(), command);

            Assert.Equal(new[] { "Respond:ephemeral:You do not have permission to use this command." }, command.Calls);
        }

        [Fact]
        public async Task Enqueue_UsesChannelPermission_ThreadFollowsParent()
        {
            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission
            {
                IsEnabled = true,
                AllChannels = false,
                ChannelIds = new List<ulong> { 100 },
            });
            FakeSlashCommandContext inThread = new FakeSlashCommandContext { CommandName = "reset", ChannelId = 200, ParentChannelId = 100 };
            FakeSlashCommandContext elsewhere = new FakeSlashCommandContext { CommandName = "reset", ChannelId = 101 };
            SlashCommandService service = CreateService();

            await RunAsync(service, inThread);
            await RunAsync(service, elsewhere);

            Assert.Equal(1, _reset.ExecuteCount);
            Assert.Equal(new[] { "Respond:ephemeral:done" }, inThread.Calls);
            Assert.Equal(new[] { "Respond:ephemeral:このコマンドを使う権限がありません。" }, elsewhere.Calls);
        }

        [Fact]
        public async Task Enqueue_HandlerThrows_LogsErrorAndRespondsFailed()
        {
            _reset.OnExecute = (_, _, _) => throw new InvalidOperationException("壊れました");
            FakeSlashCommandContext command = new FakeSlashCommandContext { CommandName = "reset" };

            await RunAsync(CreateService(), command);

            Assert.Equal(new[] { "Respond:ephemeral:コマンドの実行に失敗しました。" }, command.Calls);
            BotLogEntry error = Assert.Single(_log.Entries, e => e.Kind == BotLogKind.Error);
            Assert.Equal("壊れました", error.Message);
            Assert.Contains("InvalidOperationException", error.ErrorDetail);
        }

        [Fact]
        public async Task Enqueue_ResponseFails_LogsError()
        {
            FakeSlashCommandContext command = new FakeSlashCommandContext
            {
                CommandName = "model",
                ResponseException = new IOException("送れません"),
            };

            await RunAsync(CreateService(), command);

            Assert.Contains(_log.Entries, e => e.Kind == BotLogKind.Error && e.Message == "送れません");
        }

        [Fact]
        public async Task Enqueue_LogWriteFails_StillExecutes()
        {
            _log.ThrowOnWrite = true;
            FakeSlashCommandContext command = new FakeSlashCommandContext { CommandName = "reset" };

            await RunAsync(CreateService(), command);

            Assert.Equal(new[] { "Respond:ephemeral:done" }, command.Calls);
        }

        [Fact]
        public async Task CancelAll_CancelsRunningCommandWithoutResponse()
        {
            TaskCompletionSource started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _reset.OnExecute = async (context, _, token) =>
            {
                started.SetResult();
                await Task.Delay(Timeout.Infinite, token);
                await context.RespondAsync("done", true, CancellationToken.None);
            };
            FakeSlashCommandContext command = new FakeSlashCommandContext { CommandName = "reset" };
            SlashCommandService service = CreateService();

            service.Enqueue(command);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            service.CancelAll();
            await service.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            Assert.Empty(command.Calls);
            Assert.DoesNotContain(_log.Entries, e => e.Kind == BotLogKind.Error);
        }

        [Fact]
        public async Task CancelAll_LaterCommandsRunNormally()
        {
            SlashCommandService service = CreateService();
            service.CancelAll();
            FakeSlashCommandContext command = new FakeSlashCommandContext { CommandName = "reset" };

            await RunAsync(service, command);

            Assert.Equal(new[] { "Respond:ephemeral:done" }, command.Calls);
        }

        // ── オートコンプリート ─────────────────────────────────────────────

        [Fact]
        public async Task Autocomplete_Allowed_RespondsHandlerChoices()
        {
            _model.OnAutocomplete = (_, _) => Task.FromResult<IReadOnlyList<AutocompleteChoice>>(new[] { new AutocompleteChoice("a", "a") });
            FakeAutocompleteContext request = new FakeAutocompleteContext { CommandName = "model", IsUserAdministrator = true };

            await RunAsync(CreateService(), request);

            Assert.Equal(new[] { "a" }, request.RespondedChoices!.Select(c => c.Value));
            Assert.Empty(_log.Entries);
            Assert.Equal(new[] { Japanese }, _model.AutocompleteCultures);
        }

        [Fact]
        public async Task Autocomplete_NoPermission_RespondsEmpty()
        {
            bool called = false;
            _model.OnAutocomplete = (_, _) =>
            {
                called = true;
                return Task.FromResult<IReadOnlyList<AutocompleteChoice>>(new[] { new AutocompleteChoice("a", "a") });
            };
            FakeAutocompleteContext request = new FakeAutocompleteContext { CommandName = "model", IsUserAdministrator = false };

            await RunAsync(CreateService(), request);

            Assert.False(called);
            Assert.Empty(request.RespondedChoices!);
        }

        [Fact]
        public async Task Autocomplete_UnknownCommand_RespondsEmpty()
        {
            FakeAutocompleteContext request = new FakeAutocompleteContext { CommandName = "unknown" };

            await RunAsync(CreateService(), request);

            Assert.Empty(request.RespondedChoices!);
        }

        [Fact]
        public async Task Autocomplete_HandlerThrows_RespondsEmptyWithoutLog()
        {
            _reset.OnAutocomplete = (_, _) => throw new InvalidOperationException("壊れました");
            FakeAutocompleteContext request = new FakeAutocompleteContext { CommandName = "reset" };

            await RunAsync(CreateService(), request);

            Assert.Empty(request.RespondedChoices!);
            Assert.Empty(_log.Entries);
        }

        [Fact]
        public async Task Autocomplete_Slow_TimesOutAndRespondsEmpty()
        {
            CancellationToken handlerToken = default;
            _reset.OnAutocomplete = async (_, token) =>
            {
                handlerToken = token;
                await Task.Delay(Timeout.Infinite, token);
                return Array.Empty<AutocompleteChoice>();
            };
            FakeAutocompleteContext request = new FakeAutocompleteContext { CommandName = "reset" };

            await RunAsync(CreateService(TimeSpan.FromMilliseconds(50)), request);

            Assert.True(handlerToken.IsCancellationRequested);
            Assert.Empty(request.RespondedChoices!);
        }

        [Fact]
        public void DefaultAutocompleteTimeout_IsShorterThanDiscordLimit()
        {
            Assert.Equal(TimeSpan.FromSeconds(2), SlashCommandService.DefaultAutocompleteTimeout);
        }

        // ── 受信のログの本文 ───────────────────────────────────────────────

        [Fact]
        public void FormatCommandText_FormatsOptionTypes()
        {
            FakeSlashCommandContext command = new FakeSlashCommandContext
            {
                CommandName = "cmd",
                Options = new Dictionary<string, object?>
                {
                    ["text"] = "あいう",
                    ["count"] = 10L,
                    ["ratio"] = 0.5d,
                    ["flag"] = true,
                },
            };

            Assert.Equal("/cmd text:あいう count:10 ratio:0.5 flag:true", SlashCommandService.FormatCommandText(command));
        }

        [Fact]
        public void FormatCommandText_NoOptions()
        {
            Assert.Equal("/reset", SlashCommandService.FormatCommandText(new FakeSlashCommandContext { CommandName = "reset" }));
        }

        // ── プラグインのコマンド（仕様 7.2.3） ─────────────────────────────

        private SlashCommandService CreateServiceWithPlugins(FakePluginService plugins)
            => new SlashCommandService(new[] { _reset, _model }, _permissions, _log, () => _culture, pluginService: plugins);

        [Fact]
        public void CommandNames_IncludeKnownPluginCommandsAfterBuiltIn_WithoutDuplicates()
        {
            FakePluginService plugins = new FakePluginService();
            plugins.KnownCommands.Add(new FakeSlashCommandHandler("weather"));
            plugins.KnownCommands.Add(new FakeSlashCommandHandler("reset"));
            plugins.KnownCommands.Add(new FakeSlashCommandHandler("failed"));

            Assert.Equal(new[] { "reset", "model", "weather", "failed" }, CreateServiceWithPlugins(plugins).CommandNames);
        }

        [Fact]
        public void GetCommandDefinitions_IncludeActiveEnabledPluginCommands()
        {
            FakePluginService plugins = new FakePluginService();
            FakeSlashCommandHandler weather = new FakeSlashCommandHandler("weather");
            FakeSlashCommandHandler disabled = new FakeSlashCommandHandler("disabled");
            plugins.KnownCommands.AddRange(new[] { weather, disabled, new FakeSlashCommandHandler("failed") });
            plugins.ActiveCommands.AddRange(new[] { weather, disabled });
            _permissions.SetPermission(FeatureKind.Command, "weather", new FeaturePermission { IsEnabled = true });
            _permissions.SetPermission(FeatureKind.Command, "failed", new FeaturePermission { IsEnabled = true });

            Assert.Equal(new[] { "reset", "model", "weather" }, CreateServiceWithPlugins(plugins).GetCommandDefinitions(Japanese).Select(d => d.Name));
        }

        [Fact]
        public async Task Enqueue_PluginCommand_RunsWhenAllowed()
        {
            FakePluginService plugins = new FakePluginService();
            FakeSlashCommandHandler weather = new FakeSlashCommandHandler("weather");
            plugins.KnownCommands.Add(weather);
            SlashCommandService service = CreateServiceWithPlugins(plugins);

            // プラグインのコマンドは既定で無効（仕様 7.5.1）
            FakeSlashCommandContext denied = new FakeSlashCommandContext { CommandName = "weather" };
            await RunAsync(service, denied);
            Assert.Equal(0, weather.ExecuteCount);
            Assert.Equal(new[] { "Respond:ephemeral:このコマンドを使う権限がありません。" }, denied.Calls);

            _permissions.SetPermission(FeatureKind.Command, "weather", new FeaturePermission { IsEnabled = true });
            await RunAsync(service, new FakeSlashCommandContext { CommandName = "weather" });
            Assert.Equal(1, weather.ExecuteCount);
        }

        [Fact]
        public void CommandsChanged_IsRaisedWhenPluginsChange()
        {
            FakePluginService plugins = new FakePluginService();
            SlashCommandService service = CreateServiceWithPlugins(plugins);
            int count = 0;
            service.CommandsChanged += (_, _) => count++;

            plugins.RaiseChanged();

            Assert.Equal(1, count);
        }
    }
}
