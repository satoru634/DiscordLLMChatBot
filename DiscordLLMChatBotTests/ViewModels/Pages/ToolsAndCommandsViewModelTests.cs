using System.Globalization;
using System.IO;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBotTests.Fakes;

namespace DiscordLLMChatBotTests.ViewModels.Pages
{
    /// <summary>
    /// 「ツールとコマンド」画面（仕様 7.5.3）のテスト。「不明」の文言は表示言語に依存するため、言語を固定して実行する。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class ToolsAndCommandsViewModelTests : IDisposable
    {
        private const ulong GuildA = 1;
        private const ulong GuildB = 2;
        private const ulong ChannelA1 = 11;
        private const ulong ChannelA2 = 12;
        private const ulong ChannelB1 = 21;
        private const ulong RoleA1 = 101;
        private const ulong RoleB1 = 201;

        private readonly string _tempDir;
        private readonly string _settingPath;
        private readonly Setting<AppConfig> _config;
        private readonly PermissionService _permissions;
        private readonly FakeBotControlService _botControl = new FakeBotControlService();
        private readonly FakeSlashCommandService _commands = new FakeSlashCommandService();
        private readonly FakeToolService _tools = new FakeToolService();
        private readonly List<Action> _dispatched = new List<Action>();
        private readonly CultureInfo _originalCulture;

        public ToolsAndCommandsViewModelTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _settingPath = Path.Combine(_tempDir, "setting.json");
            _config = new Setting<AppConfig>(_settingPath, onLoad: false);
            _permissions = new PermissionService(_config);
            _commands.Definitions.Add(new SlashCommandDefinition("reset", "説明"));
            _commands.Definitions.Add(new SlashCommandDefinition("model", "説明"));
            _botControl.Guilds.Add(new GuildInfo(GuildB, "サーバーB",
                new[] { new GuildChannelInfo(ChannelB1, "雑談", GuildChannelKind.Text) },
                new[] { new GuildRoleInfo(RoleB1, "メンバー", false) }));
            _botControl.Guilds.Add(new GuildInfo(GuildA, "サーバーA",
                new[] { new GuildChannelInfo(ChannelA1, "general", GuildChannelKind.Text), new GuildChannelInfo(ChannelA2, "bot", GuildChannelKind.Text) },
                new[] { new GuildRoleInfo(RoleA1, "モデレーター", false) }));
            _originalCulture = LocalizationManager.Instance.CurrentCulture;
            LocalizationManager.Instance.CurrentCulture = new CultureInfo("ja");
        }

        public void Dispose()
        {
            LocalizationManager.Instance.CurrentCulture = _originalCulture;
            Directory.Delete(_tempDir, recursive: true);
        }

        private BotSettingData Bot => _config.Data.BotSetting;

        private ToolsAndCommandsViewModel CreateViewModel(bool dispatchImmediately = true)
            => new ToolsAndCommandsViewModel(_botControl, _commands, _tools, _permissions, _config,
                dispatchImmediately ? action => action() : _dispatched.Add);

        private async Task<ToolsAndCommandsViewModel> CreateAndNavigateAsync()
        {
            ToolsAndCommandsViewModel vm = CreateViewModel();
            await vm.OnNavigatedToAsync();
            return vm;
        }

        private static ToolsAndCommandsViewModel Select(ToolsAndCommandsViewModel vm, string name)
        {
            vm.SelectedFeature = vm.Features.Single(f => f.Name == name);
            return vm;
        }

        private static SelectableItem Item(IEnumerable<SelectableGroup> groups, ulong id)
            => groups.SelectMany(g => g.Items).Single(i => i.Id == id);

        private FeaturePermission Saved(string command)
            => new Setting<AppConfig>(_settingPath).Data.PermissionSetting.Commands[command];

        // ── 稼働状態 ───────────────────────────────────────────────────────

        [Fact]
        public async Task NotRunning_NoGuilds()
        {
            ToolsAndCommandsViewModel vm = await CreateAndNavigateAsync();

            Assert.False(vm.IsBotRunning);
            Assert.Empty(vm.CommandGuilds);
        }

        [Fact]
        public async Task Running_ShowsGuilds()
        {
            _botControl.SetState(BotConnectionState.Running);

            ToolsAndCommandsViewModel vm = await CreateAndNavigateAsync();

            Assert.True(vm.IsBotRunning);
            Assert.Equal(new[] { "サーバーB", "サーバーA" }, vm.CommandGuilds.Select(g => g.Name));
        }

        [Fact]
        public async Task StateChangedToRunning_ReloadsOnUiThread()
        {
            ToolsAndCommandsViewModel vm = CreateViewModel(dispatchImmediately: false);
            await vm.OnNavigatedToAsync();

            _botControl.SetState(BotConnectionState.Running);
            Assert.Empty(vm.CommandGuilds);
            Action dispatched = Assert.Single(_dispatched);
            dispatched();

            Assert.True(vm.IsBotRunning);
            Assert.Equal(2, vm.CommandGuilds.Count);
        }

        [Fact]
        public async Task GuildsChanged_ReloadsOnUiThread()
        {
            // 接続直後はサーバーの情報が遅れて届くため、届いた時点で一覧を作り直す
            _botControl.SetState(BotConnectionState.Running);
            List<GuildInfo> guilds = _botControl.Guilds.ToList();
            _botControl.Guilds.Clear();
            ToolsAndCommandsViewModel vm = CreateViewModel(dispatchImmediately: false);
            await vm.OnNavigatedToAsync();
            Assert.Empty(vm.CommandGuilds);

            _botControl.Guilds.AddRange(guilds);
            _botControl.RaiseGuildsChanged();
            Action dispatched = Assert.Single(_dispatched);
            dispatched();

            Assert.Equal(2, vm.CommandGuilds.Count);
        }

        [Fact]
        public void StateChangedToConnecting_DoesNotReload()
        {
            CreateViewModel(dispatchImmediately: false);

            _botControl.SetState(BotConnectionState.Connecting);

            Assert.Empty(_dispatched);
        }

        // ── スラッシュコマンドの登録先 ─────────────────────────────────────

        [Fact]
        public async Task CommandGuilds_SavedSelectionShown()
        {
            Bot.CommandGuildIds = new List<ulong> { GuildA };
            _botControl.SetState(BotConnectionState.Running);

            ToolsAndCommandsViewModel vm = await CreateAndNavigateAsync();

            Assert.True(vm.CommandGuilds.Single(g => g.Id == GuildA).IsSelected);
            Assert.False(vm.CommandGuilds.Single(g => g.Id == GuildB).IsSelected);
        }

        [Fact]
        public async Task CommandGuilds_Check_SavesNewListToFile()
        {
            _botControl.SetState(BotConnectionState.Running);
            ToolsAndCommandsViewModel vm = await CreateAndNavigateAsync();
            List<ulong> before = Bot.CommandGuildIds;

            vm.CommandGuilds.Single(g => g.Id == GuildA).IsSelected = true;

            Assert.NotSame(before, Bot.CommandGuildIds);
            Assert.Equal(new[] { GuildA }, Bot.CommandGuildIds);
            Assert.Equal(new[] { GuildA }, new Setting<AppConfig>(_settingPath).Data.BotSetting.CommandGuildIds);
        }

        [Fact]
        public async Task CommandGuilds_UnknownSavedGuild_ShownSelectedAndRemovable()
        {
            Bot.CommandGuildIds = new List<ulong> { 999 };

            ToolsAndCommandsViewModel vm = await CreateAndNavigateAsync();

            SelectableItem unknown = Assert.Single(vm.CommandGuilds);
            Assert.True(unknown.IsUnknown);
            Assert.True(unknown.IsSelected);
            Assert.Equal("不明（ID: 999）", unknown.Name);

            unknown.IsSelected = false;

            Assert.Empty(Bot.CommandGuildIds);
        }

        [Fact]
        public async Task CommandGuilds_Loading_DoesNotSave()
        {
            Bot.CommandGuildIds = new List<ulong> { GuildA };
            _botControl.SetState(BotConnectionState.Running);
            List<ulong> before = Bot.CommandGuildIds;

            await CreateAndNavigateAsync();

            Assert.Same(before, Bot.CommandGuildIds);
            Assert.False(File.Exists(_settingPath));
        }

        // ── 一覧 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task Features_ListCommandsWithStatus()
        {
            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission { IsEnabled = false });

            ToolsAndCommandsViewModel vm = await CreateAndNavigateAsync();

            Assert.Equal(new[] { "/reset", "/model" }, vm.Features.Select(f => f.DisplayName));
            Assert.All(vm.Features, f => Assert.True(f.IsCommand));
            Assert.False(vm.Features[0].IsEnabled);
            Assert.True(vm.Features[0].IsCustomized);
            Assert.True(vm.Features[1].IsEnabled);
            Assert.False(vm.Features[1].IsCustomized);
            Assert.True(vm.HasNoSelectedFeature);
        }

        [Fact]
        public async Task Features_ToolsListedAfterCommands()
        {
            _tools.Tools.Add(new FakeChatTool("get_current_time"));
            _tools.Tools.Add(new FakeChatTool("plugin_tool"));

            ToolsAndCommandsViewModel vm = await CreateAndNavigateAsync();

            Assert.Equal(new[] { "/reset", "/model", "get_current_time", "plugin_tool" }, vm.Features.Select(f => f.DisplayName));
            Assert.Equal(new[] { true, true, false, false }, vm.Features.Select(f => f.IsCommand));
            // 組み込みのツールは既定で有効、それ以外は既定で無効（仕様 7.5.1）
            Assert.True(vm.Features[2].IsEnabled);
            Assert.False(vm.Features[3].IsEnabled);
        }

        [Fact]
        public async Task Select_Tool_LoadsDefaultPermissionWithDirectMessage()
        {
            _tools.Tools.Add(new FakeChatTool("get_current_time"));

            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "get_current_time");

            Assert.True(vm.IsSelectedTool);
            Assert.True(vm.IsEnabled);
            Assert.True(vm.IsAllChannels);
            Assert.True(vm.IsRoleEveryone);
            Assert.True(vm.AllowInDirectMessage);
            Assert.False(vm.CanResetPermission);
        }

        [Fact]
        public async Task Tool_ChangeDirectMessage_SavesToolPermission()
        {
            _tools.Tools.Add(new FakeChatTool("get_current_time"));
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "get_current_time");

            vm.AllowInDirectMessage = false;

            // コマンドではなく、ツールの権限として保存する
            Assert.False(_permissions.GetPermission(FeatureKind.Tool, "get_current_time").AllowInDirectMessage);
            Assert.True(_permissions.HasCustomPermission(FeatureKind.Tool, "get_current_time"));
            Assert.False(_permissions.HasCustomPermission(FeatureKind.Command, "get_current_time"));
            Assert.False(new Setting<AppConfig>(_settingPath).Data.PermissionSetting.Tools["get_current_time"].AllowInDirectMessage);
            Assert.True(vm.CanResetPermission);
            Assert.True(vm.Features.Single(f => f.Name == "get_current_time").IsCustomized);
        }

        [Fact]
        public async Task Reload_KeepsSelection()
        {
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "model");

            vm.ReloadCommand.Execute(null);

            Assert.Equal("model", vm.SelectedFeature?.Name);
            Assert.Equal(PermissionRoleScope.AdministratorsOnly, vm.RoleScope);
        }

        // ── 編集欄の読み込み ───────────────────────────────────────────────

        [Fact]
        public async Task Select_LoadsDefaultPermission()
        {
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "model");

            Assert.True(vm.HasSelectedFeature);
            Assert.False(vm.IsSelectedTool);
            Assert.True(vm.IsEnabled);
            Assert.True(vm.IsAllChannels);
            Assert.False(vm.IsSelectedChannels);
            Assert.True(vm.IsRoleAdministratorsOnly);
            Assert.False(vm.IsRoleEveryone);
            Assert.False(vm.CanResetPermission);
            Assert.False(vm.ResetPermissionCommand.CanExecute(null));
            Assert.False(File.Exists(_settingPath));
        }

        [Fact]
        public async Task Select_Running_GroupsChannelsAndRolesByGuild()
        {
            _botControl.SetState(BotConnectionState.Running);
            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission
            {
                IsEnabled = true,
                AllChannels = false,
                ChannelIds = new List<ulong> { ChannelA2 },
                RoleScope = PermissionRoleScope.SelectedRoles,
                RoleIds = new List<ulong> { RoleB1 },
            });

            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "reset");

            Assert.Equal(new[] { "サーバーB", "サーバーA" }, vm.ChannelGroups.Select(g => g.Name));
            Assert.Equal(new[] { "# general", "# bot" }, vm.ChannelGroups[1].Items.Select(i => i.Name));
            Assert.True(Item(vm.ChannelGroups, ChannelA2).IsSelected);
            Assert.False(Item(vm.ChannelGroups, ChannelA1).IsSelected);
            Assert.Equal("@メンバー", Item(vm.RoleGroups, RoleB1).Name);
            Assert.True(Item(vm.RoleGroups, RoleB1).IsSelected);
            Assert.True(vm.IsSelectedChannels);
            Assert.True(vm.IsRoleSelected);
            Assert.True(vm.CanResetPermission);
        }

        [Fact]
        public async Task Select_UnknownSavedIds_ShownInUnknownGroup()
        {
            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission
            {
                IsEnabled = true,
                AllChannels = false,
                ChannelIds = new List<ulong> { 555 },
                RoleIds = new List<ulong> { 666 },
            });

            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "reset");

            SelectableGroup channels = Assert.Single(vm.ChannelGroups);
            Assert.Equal("不明", channels.Name);
            SelectableItem channel = Assert.Single(channels.Items);
            Assert.Equal("不明（ID: 555）", channel.Name);
            Assert.True(channel.IsSelected);
            Assert.True(channel.IsUnknown);
            Assert.True(Assert.Single(Assert.Single(vm.RoleGroups).Items).IsSelected);
        }

        // ── 編集の保存 ─────────────────────────────────────────────────────

        [Fact]
        public async Task ToggleEnabled_SavesAndUpdatesList()
        {
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "reset");

            vm.IsEnabled = false;

            Assert.False(Saved("reset").IsEnabled);
            Assert.False(vm.Features[0].IsEnabled);
            Assert.True(vm.Features[0].IsCustomized);
            Assert.True(vm.ResetPermissionCommand.CanExecute(null));
        }

        [Fact]
        public async Task SelectChannels_SavesSelectedIds()
        {
            _botControl.SetState(BotConnectionState.Running);
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "reset");

            vm.IsSelectedChannels = true;
            Item(vm.ChannelGroups, ChannelA1).IsSelected = true;
            Item(vm.ChannelGroups, ChannelB1).IsSelected = true;

            FeaturePermission saved = Saved("reset");
            Assert.False(saved.AllChannels);
            Assert.Equal(new[] { ChannelB1, ChannelA1 }, saved.ChannelIds);
        }

        [Fact]
        public async Task RadioButtonFalse_IsIgnored()
        {
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "reset");

            // ラジオボタンの選択が外れたほうの false は反映しない
            vm.IsSelectedChannels = false;
            vm.IsRoleAdministratorsOnly = false;

            Assert.True(vm.IsAllChannels);
            Assert.Equal(PermissionRoleScope.Everyone, vm.RoleScope);
            Assert.False(File.Exists(_settingPath));
        }

        [Fact]
        public async Task SelectRoles_SavesScopeAndIds()
        {
            _botControl.SetState(BotConnectionState.Running);
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "model");

            vm.IsRoleSelected = true;
            Item(vm.RoleGroups, RoleA1).IsSelected = true;

            FeaturePermission saved = Saved("model");
            Assert.Equal(PermissionRoleScope.SelectedRoles, saved.RoleScope);
            Assert.Equal(new[] { RoleA1 }, saved.RoleIds);
            Assert.True(saved.IsEnabled);
            Assert.True(saved.AllChannels);
        }

        [Fact]
        public async Task SelectEveryone_Saves()
        {
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "model");

            vm.IsRoleEveryone = true;

            Assert.Equal(PermissionRoleScope.Everyone, Saved("model").RoleScope);
            Assert.True(vm.IsRoleEveryone);
            Assert.False(vm.IsRoleAdministratorsOnly);
        }

        [Fact]
        public async Task UncheckUnknownChannel_RemovedFromSaved()
        {
            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission
            {
                IsEnabled = true,
                AllChannels = false,
                ChannelIds = new List<ulong> { 555, 556 },
            });
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "reset");

            Item(vm.ChannelGroups, 555).IsSelected = false;

            Assert.Equal(new ulong[] { 556 }, Saved("reset").ChannelIds);
        }

        [Fact]
        public async Task ResetPermission_RestoresDefault()
        {
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "model");
            vm.IsRoleEveryone = true;

            vm.ResetPermissionCommand.Execute(null);

            Assert.False(_permissions.HasCustomPermission(FeatureKind.Command, "model"));
            Assert.True(vm.IsRoleAdministratorsOnly);
            Assert.False(vm.CanResetPermission);
            Assert.False(vm.Features[1].IsCustomized);
        }

        [Fact]
        public async Task SwitchSelection_DoesNotSave()
        {
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "reset");

            Select(vm, "model");
            Select(vm, "reset");

            Assert.False(File.Exists(_settingPath));
            Assert.True(vm.IsRoleEveryone);
        }

        [Fact]
        public async Task Deselect_ClearsEditor()
        {
            _botControl.SetState(BotConnectionState.Running);
            ToolsAndCommandsViewModel vm = Select(await CreateAndNavigateAsync(), "reset");

            vm.SelectedFeature = null;

            Assert.True(vm.HasNoSelectedFeature);
            Assert.Empty(vm.ChannelGroups);
            Assert.False(vm.ResetPermissionCommand.CanExecute(null));
        }

        // ── プラグインのツール・コマンドの増減（仕様 7.5.3） ─────────────────────

        [Fact]
        public async Task ToolsChanged_RebuildsFeaturesOnUiThread_KeepingSelection()
        {
            _tools.Tools.Add(new FakeChatTool("get_current_time"));
            ToolsAndCommandsViewModel vm = CreateViewModel(dispatchImmediately: false);
            _dispatched.Clear();
            await vm.OnNavigatedToAsync();
            Select(vm, "model");

            _tools.Tools.Add(new FakeChatTool("example_weather__get_weather"));
            _tools.RaiseToolsChanged();
            Assert.Equal(3, vm.Features.Count);
            Assert.Single(_dispatched);
            _dispatched[0]();

            Assert.Equal(new[] { "/reset", "/model", "get_current_time", "example_weather__get_weather" }, vm.Features.Select(f => f.DisplayName));
            Assert.Equal("/model", vm.SelectedFeature?.DisplayName);
        }

        [Fact]
        public async Task CommandsChanged_RebuildsFeatures()
        {
            ToolsAndCommandsViewModel vm = await CreateAndNavigateAsync();

            _commands.Definitions.Add(new SlashCommandDefinition("weather", "天気"));
            _commands.RaiseCommandsChanged();

            Assert.Equal(new[] { "/reset", "/model", "/weather" }, vm.Features.Select(f => f.DisplayName));
            Assert.False(vm.Features[2].IsEnabled);
        }
    }
}
