using System.Globalization;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBotTests.Fakes;
using McpHostLib.Models;

namespace DiscordLLMChatBotTests.ViewModels.Pages
{
    /// <summary>
    /// 「プラグイン」画面（仕様 7.6.3）のテスト。文言は表示言語に依存するため、言語を固定して実行する。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class PluginsViewModelTests : IDisposable
    {
        private const string PluginDirectory = @"C:\app\plugins";

        private readonly FakePluginService _service = new FakePluginService();
        private readonly List<(string Title, string Message)> _confirmations = new();
        private readonly List<string> _openedFolders = new();
        private readonly List<Action> _dispatched = new();
        private readonly CultureInfo _originalCulture;
        private bool _confirmResult = true;

        public PluginsViewModelTests()
        {
            _originalCulture = LocalizationManager.Instance.CurrentCulture;
            LocalizationManager.Instance.CurrentCulture = new CultureInfo("ja");
        }

        public void Dispose()
        {
            LocalizationManager.Instance.CurrentCulture = _originalCulture;
        }

        private static PluginManifest Manifest(string id, string name, string version = "1.0.0", params PluginSettingDefinition[] settings)
            => new PluginManifest(id, name, version, "作者", null, "node", new[] { "server.js" }, settings,
                Array.Empty<PluginSlashCommandDefinition>(), @"C:\app\plugins\" + id);

        private void SetPlugins(PluginManifest[] manifests, params PluginLoadError[] errors)
            => _service.Discovery = new PluginDiscoveryResult(manifests, errors);

        private PluginsViewModel CreateViewModel(bool dispatchImmediately = true)
            => new PluginsViewModel(
                _service,
                (title, message) =>
                {
                    _confirmations.Add((title, message));
                    return Task.FromResult(_confirmResult);
                },
                PluginDirectory,
                dispatchImmediately ? action => action() : _dispatched.Add,
                _openedFolders.Add);

        private async Task<PluginsViewModel> CreateAndNavigateAsync()
        {
            PluginsViewModel vm = CreateViewModel();
            await vm.OnNavigatedToAsync();
            return vm;
        }

        private static void Select(PluginsViewModel vm, string id) => vm.SelectedPlugin = vm.Plugins.Single(p => p.Id == id);

        // ── 一覧 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task Navigate_ListsPluginsAndLoadErrors_SelectingFirst()
        {
            SetPlugins(new[] { Manifest("a", "一番目"), Manifest("b", "二番目") },
                new PluginLoadError(@"C:\app\plugins\broken\", "plugin.json がありません。"));

            PluginsViewModel vm = await CreateAndNavigateAsync();

            Assert.Equal(new[] { "一番目", "二番目" }, vm.Plugins.Select(p => p.Name));
            PluginLoadErrorItem error = Assert.Single(vm.LoadErrors);
            Assert.Equal("broken", error.Folder);
            Assert.Equal("plugin.json がありません。", error.Message);
            Assert.True(vm.HasLoadErrors);
            Assert.False(vm.HasNoPlugins);
            Assert.Equal("a", vm.SelectedPlugin?.Id);
            Assert.True(vm.HasSelectedPlugin);
        }

        [Fact]
        public async Task Navigate_NoPlugins_ShowsGuideWithFolder()
        {
            PluginsViewModel vm = await CreateAndNavigateAsync();

            Assert.True(vm.HasNoPlugins);
            Assert.False(vm.HasSelectedPlugin);
            Assert.Contains(PluginDirectory, vm.NoPluginsText);
            Assert.True(vm.HasNoSettings);
        }

        [Fact]
        public async Task Status_ShowsEnabledNeedsApprovalAndRuntimeState()
        {
            SetPlugins(new[] { Manifest("off", "無効"), Manifest("on", "有効"), Manifest("changed", "変わった", version: "2.0.0") });
            _service.Enable(Manifest("on", "有効"));
            _service.Enable(Manifest("changed", "変わった", version: "1.0.0"));
            _service.States["on"] = PluginState.Running;
            _service.States["off"] = PluginState.Running;

            PluginsViewModel vm = await CreateAndNavigateAsync();

            Assert.Equal(new[] { "無効", "有効", "確認が必要" }, vm.Plugins.Select(p => p.StatusText));
            Assert.Equal(new[] { "", "動作中", "" }, vm.Plugins.Select(p => p.RuntimeText));
        }

        [Theory]
        [InlineData(PluginState.Starting, "起動中")]
        [InlineData(PluginState.WaitingToRestart, "起動し直す前に待っています")]
        [InlineData(PluginState.Failed, "使えません（起動し直すのをやめました）")]
        [InlineData(PluginState.Stopped, "停止")]
        public async Task RuntimeText_ForEachState(PluginState state, string expected)
        {
            SetPlugins(new[] { Manifest("p", "p") });
            _service.Enable(Manifest("p", "p"));
            _service.States["p"] = state;

            PluginsViewModel vm = await CreateAndNavigateAsync();

            Assert.Equal(expected, vm.Plugins[0].RuntimeText);
        }

        [Fact]
        public async Task PluginsChanged_RefreshesStatusOnUiThread()
        {
            SetPlugins(new[] { Manifest("p", "p") });
            _service.Enable(Manifest("p", "p"));
            PluginsViewModel vm = CreateViewModel(dispatchImmediately: false);
            await vm.OnNavigatedToAsync();
            Assert.Equal(string.Empty, vm.Plugins[0].RuntimeText);

            _service.States["p"] = PluginState.Running;
            _service.IsActive = true;
            _service.RaiseChanged();
            Assert.Equal(string.Empty, vm.Plugins[0].RuntimeText);
            _dispatched.Last()();

            Assert.Equal("動作中", vm.Plugins[0].RuntimeText);
            Assert.True(vm.IsActive);
        }

        [Fact]
        public async Task Reload_KeepsSelection()
        {
            SetPlugins(new[] { Manifest("a", "a"), Manifest("b", "b") });
            PluginsViewModel vm = await CreateAndNavigateAsync();
            Select(vm, "b");

            vm.ReloadCommand.Execute(null);

            Assert.Equal("b", vm.SelectedPlugin?.Id);
            Assert.Equal(2, _service.LoadCount);
        }

        [Fact]
        public async Task OpenFolder_OpensPluginDirectory()
        {
            PluginsViewModel vm = await CreateAndNavigateAsync();

            vm.OpenFolderCommand.Execute(null);

            Assert.Equal(new[] { PluginDirectory }, _openedFolders);
        }

        // ── 有効・無効（仕様 7.6.3） ─────────────────────────────────────

        [Fact]
        public async Task Enable_ConfirmsWithManifestContents_ThenEnablesAndApplies()
        {
            SetPlugins(new[] { Manifest("p", "天気") });
            PluginsViewModel vm = await CreateAndNavigateAsync();
            Assert.True(vm.EnableCommand.CanExecute(null));
            Assert.False(vm.DisableCommand.CanExecute(null));

            await vm.EnableCommand.ExecuteAsync(null);

            (string title, string message) = Assert.Single(_confirmations);
            Assert.Equal("プラグイン「天気」を有効にしますか？", title);
            Assert.Contains("名前: 天気", message);
            Assert.Contains("作成者: 作者", message);
            Assert.Contains("バージョン: 1.0.0", message);
            Assert.Contains("起動するコマンド: node server.js", message);
            Assert.Contains("同じ Windows ユーザーの権限", message);
            Assert.Contains("\n", message);
            Assert.True(_service.GetConfig("p")!.IsEnabled);
            Assert.Equal(1, _service.ApplyCount);
            Assert.Equal("有効", vm.Plugins[0].StatusText);
            Assert.False(vm.EnableCommand.CanExecute(null));
            Assert.True(vm.DisableCommand.CanExecute(null));
        }

        [Fact]
        public async Task Enable_Cancelled_DoesNothing()
        {
            SetPlugins(new[] { Manifest("p", "天気") });
            _confirmResult = false;
            PluginsViewModel vm = await CreateAndNavigateAsync();

            await vm.EnableCommand.ExecuteAsync(null);

            Assert.Single(_confirmations);
            Assert.Null(_service.GetConfig("p"));
            Assert.Equal(0, _service.ApplyCount);
        }

        [Fact]
        public async Task Enable_NeedsApproval_ReapprovesNewContents()
        {
            SetPlugins(new[] { Manifest("p", "天気", version: "2.0.0") });
            _service.Enable(Manifest("p", "天気", version: "1.0.0"));
            PluginsViewModel vm = await CreateAndNavigateAsync();
            Assert.True(vm.SelectedPlugin!.NeedsApproval);
            Assert.True(vm.EnableCommand.CanExecute(null));
            Assert.True(vm.DisableCommand.CanExecute(null));

            await vm.EnableCommand.ExecuteAsync(null);

            Assert.Equal("2.0.0", _service.GetConfig("p")!.ApprovedVersion);
            Assert.Equal("有効", vm.Plugins[0].StatusText);
        }

        [Fact]
        public async Task Disable_DisablesAndApplies()
        {
            SetPlugins(new[] { Manifest("p", "天気") });
            _service.Enable(Manifest("p", "天気"));
            PluginsViewModel vm = await CreateAndNavigateAsync();

            await vm.DisableCommand.ExecuteAsync(null);

            Assert.False(_service.GetConfig("p")!.IsEnabled);
            Assert.Equal(1, _service.ApplyCount);
            Assert.Equal("無効", vm.Plugins[0].StatusText);
            Assert.Empty(_confirmations);
        }

        [Fact]
        public async Task Busy_WhileApplying_DisablesButtons()
        {
            SetPlugins(new[] { Manifest("p", "天気") });
            _service.IsActive = true;
            TaskCompletionSource applying = new TaskCompletionSource();
            _service.OnApply = () => applying.Task;
            PluginsViewModel vm = await CreateAndNavigateAsync();
            Assert.True(vm.RestartCommand.CanExecute(null));

            Task enable = vm.EnableCommand.ExecuteAsync(null);

            Assert.True(vm.IsBusy);
            Assert.False(vm.RestartCommand.CanExecute(null));
            Assert.False(vm.DisableCommand.CanExecute(null));
            applying.SetResult();
            await enable;
            Assert.False(vm.IsBusy);
            Assert.True(vm.RestartCommand.CanExecute(null));
        }

        [Fact]
        public async Task Restart_OnlyWhileActive()
        {
            SetPlugins(new[] { Manifest("p", "天気") });
            PluginsViewModel vm = await CreateAndNavigateAsync();
            Assert.False(vm.RestartCommand.CanExecute(null));

            _service.IsActive = true;
            _service.RaiseChanged();
            Assert.True(vm.RestartCommand.CanExecute(null));

            await vm.RestartCommand.ExecuteAsync(null);
            Assert.Equal(1, _service.ApplyCount);
        }

        // ── 設定（仕様 7.6.3） ─────────────────────────────────────────────

        [Fact]
        public async Task Settings_BuiltFromSelectedPluginManifest()
        {
            SetPlugins(new[]
            {
                Manifest("a", "a", "1.0.0",
                    new PluginSettingDefinition("CITY", "都市", PluginSettingType.String, "大阪", null, Array.Empty<string>()),
                    new PluginSettingDefinition("KEY", "API キー", PluginSettingType.Secret, null, null, Array.Empty<string>())),
                Manifest("b", "b"),
            });
            PluginsViewModel vm = await CreateAndNavigateAsync();

            Assert.Equal(new[] { "CITY", "KEY" }, vm.Settings.Select(s => s.Key));
            Assert.False(vm.HasNoSettings);

            vm.Settings[0].TextValue = "東京";
            Assert.Equal("東京", _service.GetConfig("a")!.Values["CITY"]);

            Select(vm, "b");
            Assert.Empty(vm.Settings);
            Assert.True(vm.HasNoSettings);

            Select(vm, "a");
            Assert.Equal("東京", vm.Settings[0].TextValue);
        }

        [Fact]
        public async Task LanguageChange_UpdatesTexts()
        {
            SetPlugins(new[] { Manifest("p", "p") });
            PluginsViewModel vm = await CreateAndNavigateAsync();

            LocalizationManager.Instance.CurrentCulture = new CultureInfo("en");

            Assert.Equal("Disabled", vm.Plugins[0].StatusText);
            Assert.StartsWith("No plugins.", vm.NoPluginsText);
        }
    }
}
