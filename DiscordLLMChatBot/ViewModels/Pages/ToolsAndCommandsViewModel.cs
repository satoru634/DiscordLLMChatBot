using System.Collections.ObjectModel;
using System.Globalization;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using Wpf.Ui.Abstractions.Controls;

namespace DiscordLLMChatBot.ViewModels.Pages
{
    /// <summary>
    /// 「ツールとコマンド」画面の ViewModel（仕様 7.5.3）。
    /// スラッシュコマンドの登録先のサーバーの選択と、ツール・コマンドの権限の設定を担当する。設定は変更した時点で保存する。
    /// </summary>
    public partial class ToolsAndCommandsViewModel : ObservableObject, INavigationAware
    {
        private readonly IBotControlService _botControl;
        private readonly ISlashCommandService _slashCommandService;
        private readonly IToolService _toolService;
        private readonly IPermissionService _permissionService;
        private readonly Setting<AppConfig> _config;

        /// <summary>UI スレッドで処理を実行する関数（テストでは同期実行に差し替える）。</summary>
        private readonly Action<Action> _dispatch;

        /// <summary>画面に読み込んでいる最中かどうか（その間の変更では保存しない）。</summary>
        private bool _isLoading;

        /// <summary>直近に Discord から取得したサーバーの一覧。</summary>
        private IReadOnlyList<GuildInfo> _guilds = Array.Empty<GuildInfo>();

        /// <summary>ボットが稼働中かどうか（稼働中でなければ、一覧を表示できない旨を表示する）。</summary>
        [ObservableProperty]
        private bool _isBotRunning;

        /// <summary>スラッシュコマンドの登録先として選べるサーバー。</summary>
        public ObservableCollection<SelectableItem> CommandGuilds { get; } = new ObservableCollection<SelectableItem>();

        /// <summary>ツールとコマンドの一覧。</summary>
        public ObservableCollection<FeatureListItem> Features { get; } = new ObservableCollection<FeatureListItem>();

        /// <summary>権限を編集しているツール・コマンド。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelectedFeature), nameof(HasNoSelectedFeature), nameof(IsSelectedTool))]
        private FeatureListItem? _selectedFeature;

        /// <summary>有効かどうか。</summary>
        [ObservableProperty]
        private bool _isEnabled;

        /// <summary>すべてのチャンネルで使えるかどうか。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsSelectedChannels))]
        private bool _isAllChannels = true;

        /// <summary>使えるロールの範囲。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsRoleEveryone), nameof(IsRoleAdministratorsOnly), nameof(IsRoleSelected))]
        private PermissionRoleScope _roleScope;

        /// <summary>DM で使えるかどうか（ツールのみ）。</summary>
        [ObservableProperty]
        private bool _allowInDirectMessage;

        /// <summary>既定に戻せるかどうか（既定から変更している場合）。</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ResetPermissionCommand))]
        private bool _canResetPermission;

        /// <summary>選べるチャンネル（サーバーごと）。</summary>
        public ObservableCollection<SelectableGroup> ChannelGroups { get; } = new ObservableCollection<SelectableGroup>();

        /// <summary>選べるロール（サーバーごと）。</summary>
        public ObservableCollection<SelectableGroup> RoleGroups { get; } = new ObservableCollection<SelectableGroup>();

        /// <summary>編集するツール・コマンドを選んでいるかどうか。</summary>
        public bool HasSelectedFeature => SelectedFeature != null;

        /// <summary>編集するツール・コマンドを選んでいないかどうか（案内の表示に使う）。</summary>
        public bool HasNoSelectedFeature => SelectedFeature == null;

        /// <summary>選んでいるのがツールかどうか（「DM で使えるか」の表示に使う）。</summary>
        public bool IsSelectedTool => SelectedFeature?.Kind == FeatureKind.Tool;

        /// <summary>選んだチャンネルだけで使えるかどうか（ラジオボタン用。true にしたときだけ反映する）。</summary>
        public bool IsSelectedChannels
        {
            get => !IsAllChannels;
            set
            {
                if (value)
                {
                    IsAllChannels = false;
                }
            }
        }

        /// <summary>すべての人が使えるかどうか（ラジオボタン用）。</summary>
        public bool IsRoleEveryone
        {
            get => RoleScope == PermissionRoleScope.Everyone;
            set => SetRoleScope(value, PermissionRoleScope.Everyone);
        }

        /// <summary>サーバーの管理者だけが使えるかどうか（ラジオボタン用）。</summary>
        public bool IsRoleAdministratorsOnly
        {
            get => RoleScope == PermissionRoleScope.AdministratorsOnly;
            set => SetRoleScope(value, PermissionRoleScope.AdministratorsOnly);
        }

        /// <summary>選んだロールを持つ人だけが使えるかどうか（ラジオボタン用）。</summary>
        public bool IsRoleSelected
        {
            get => RoleScope == PermissionRoleScope.SelectedRoles;
            set => SetRoleScope(value, PermissionRoleScope.SelectedRoles);
        }

        /// <param name="botControl">ボットの制御（状態・サーバーの一覧）</param>
        /// <param name="slashCommandService">コマンドの一覧の取得元</param>
        /// <param name="toolService">ツールの一覧の取得元</param>
        /// <param name="permissionService">権限</param>
        /// <param name="config">設定（スラッシュコマンドの登録先）</param>
        /// <param name="dispatch">UI スレッドで処理を実行する関数（null の場合はアプリの Dispatcher を使う）</param>
        public ToolsAndCommandsViewModel(
            IBotControlService botControl,
            ISlashCommandService slashCommandService,
            IToolService toolService,
            IPermissionService permissionService,
            Setting<AppConfig> config,
            Action<Action>? dispatch = null)
        {
            _botControl = botControl ?? throw new ArgumentNullException(nameof(botControl));
            _slashCommandService = slashCommandService ?? throw new ArgumentNullException(nameof(slashCommandService));
            _toolService = toolService ?? throw new ArgumentNullException(nameof(toolService));
            _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _dispatch = dispatch ?? UiThread.Run;

            // Discord.Net のスレッドから届くため、UI スレッドに戻してから一覧を作り直す
            _botControl.StateChanged += (_, e) =>
            {
                if (e.NewState is BotConnectionState.Running or BotConnectionState.Stopped or BotConnectionState.Error)
                {
                    _dispatch(Reload);
                }
            };

            // 接続直後にサーバーの情報が届いたときや、サーバーに参加した・外れたときも作り直す（仕様 7.5.3）
            _botControl.GuildsChanged += (_, _) => _dispatch(Reload);

            // プラグインが起動して、ツール・コマンドが増減したときも作り直す（プラグインを動かしているスレッドから届く。仕様 7.5.3）
            _toolService.ToolsChanged += (_, _) => _dispatch(RebuildFeaturesAndEditor);
            _slashCommandService.CommandsChanged += (_, _) => _dispatch(RebuildFeaturesAndEditor);
        }

        /// <summary>画面を表示するたびに、サーバーの一覧と権限を読み直す（仕様 7.5.3）。</summary>
        public Task OnNavigatedToAsync()
        {
            Reload();
            return Task.CompletedTask;
        }

        /// <summary>ページから離れるときは何もしない（変更は都度保存している）。</summary>
        public Task OnNavigatedFromAsync() => Task.CompletedTask;

        /// <summary>
        /// サーバー・チャンネル・ロールの一覧を Discord から取得し直し、画面を作り直す。
        /// </summary>
        [RelayCommand]
        private void Reload()
        {
            IsBotRunning = _botControl.State == BotConnectionState.Running;
            _guilds = _botControl.GetGuilds();
            RebuildCommandGuilds();
            RebuildFeatures();
            LoadEditor();
        }

        /// <summary>
        /// ツールとコマンドの一覧と、権限の編集欄だけを作り直す（サーバーの一覧は取得し直さない）。
        /// </summary>
        private void RebuildFeaturesAndEditor()
        {
            RebuildFeatures();
            LoadEditor();
        }

        /// <summary>
        /// 保存した権限を消して、既定値に戻す。
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanResetPermission))]
        private void ResetPermission()
        {
            if (SelectedFeature is not FeatureListItem feature)
            {
                return;
            }

            _permissionService.ResetPermission(feature.Kind, feature.Name);
            LoadEditor();
        }

        // ── スラッシュコマンドの登録先 ──────────────────────────────────

        /// <summary>
        /// 登録先のサーバーの選択肢を作り直す。保存済みで一覧にないサーバーは「不明」として選択済みで加える。
        /// </summary>
        private void RebuildCommandGuilds()
        {
            List<ulong> saved = _config.Data.BotSetting.CommandGuildIds ?? new List<ulong>();
            _isLoading = true;
            try
            {
                CommandGuilds.Clear();
                foreach (GuildInfo guild in _guilds)
                {
                    CommandGuilds.Add(new SelectableItem(guild.Id, guild.Name, saved.Contains(guild.Id), false, SaveCommandGuilds));
                }

                foreach (ulong id in saved.Distinct().Where(id => _guilds.All(g => g.Id != id)))
                {
                    CommandGuilds.Add(new SelectableItem(id, UnknownName(id), true, true, SaveCommandGuilds));
                }
            }
            finally
            {
                _isLoading = false;
            }
        }

        /// <summary>
        /// 選んだサーバーを保存する。新しいリストに差し替えることで変更が通知され、稼働中であれば登録し直される（仕様 7.2.1）。
        /// </summary>
        private void SaveCommandGuilds()
        {
            if (_isLoading)
            {
                return;
            }

            _config.Data.BotSetting.CommandGuildIds = CommandGuilds.Where(g => g.IsSelected).Select(g => g.Id).ToList();
            _config.Save();
        }

        // ── 権限 ───────────────────────────────────────────────────────

        /// <summary>
        /// ツールとコマンドの一覧を作り直す（コマンド、ツールの順。それぞれ登録した順）。選んでいた項目は、作り直した後も選んだままにする。
        /// </summary>
        private void RebuildFeatures()
        {
            (FeatureKind Kind, string Name)? selected = SelectedFeature is FeatureListItem current ? (current.Kind, current.Name) : null;
            _isLoading = true;
            try
            {
                Features.Clear();
                IEnumerable<FeatureListItem> items = _slashCommandService.CommandNames
                    .Select(name => new FeatureListItem(FeatureKind.Command, name))
                    .Concat(_toolService.ToolNames.Select(name => new FeatureListItem(FeatureKind.Tool, name)));
                foreach (FeatureListItem item in items)
                {
                    UpdateListItem(item);
                    Features.Add(item);
                }

                SelectedFeature = selected is { } key ? Features.FirstOrDefault(f => f.Kind == key.Kind && f.Name == key.Name) : null;
            }
            finally
            {
                _isLoading = false;
            }
        }

        /// <summary>一覧の項目の、有効・無効と既定からの変更の表示を更新する。</summary>
        private void UpdateListItem(FeatureListItem item)
        {
            item.IsEnabled = _permissionService.GetPermission(item.Kind, item.Name).IsEnabled;
            item.IsCustomized = _permissionService.HasCustomPermission(item.Kind, item.Name);
        }

        partial void OnSelectedFeatureChanged(FeatureListItem? value)
        {
            if (!_isLoading)
            {
                LoadEditor();
            }
        }

        /// <summary>
        /// 選んでいるツール・コマンドの権限を、編集欄に読み込む。
        /// </summary>
        private void LoadEditor()
        {
            _isLoading = true;
            try
            {
                ChannelGroups.Clear();
                RoleGroups.Clear();
                if (SelectedFeature is not FeatureListItem feature)
                {
                    CanResetPermission = false;
                    return;
                }

                FeaturePermission permission = _permissionService.GetPermission(feature.Kind, feature.Name);
                IsEnabled = permission.IsEnabled;
                IsAllChannels = permission.AllChannels;
                RoleScope = permission.RoleScope;
                AllowInDirectMessage = permission.AllowInDirectMessage;
                CanResetPermission = _permissionService.HasCustomPermission(feature.Kind, feature.Name);

                BuildGroups(ChannelGroups, permission.ChannelIds,
                    guild => guild.Channels.Select(c => (c.Id, "# " + c.Name)));
                BuildGroups(RoleGroups, permission.RoleIds,
                    guild => guild.Roles.Select(r => (r.Id, "@" + r.Name)));
                UpdateListItem(feature);
            }
            finally
            {
                _isLoading = false;
            }
        }

        /// <summary>
        /// サーバーごとの選択肢を作る。保存済みで一覧にない ID は、「不明」の見出しの下に選択済みで加える。
        /// </summary>
        private void BuildGroups(
            ObservableCollection<SelectableGroup> groups, IReadOnlyCollection<ulong>? savedIds, Func<GuildInfo, IEnumerable<(ulong Id, string Name)>> itemsOf)
        {
            HashSet<ulong> saved = new HashSet<ulong>(savedIds ?? Array.Empty<ulong>());
            HashSet<ulong> known = new HashSet<ulong>();
            foreach (GuildInfo guild in _guilds)
            {
                ObservableCollection<SelectableItem> items = new ObservableCollection<SelectableItem>();
                foreach ((ulong id, string name) in itemsOf(guild))
                {
                    known.Add(id);
                    items.Add(new SelectableItem(id, name, saved.Contains(id), false, SavePermission));
                }

                if (items.Count > 0)
                {
                    groups.Add(new SelectableGroup(guild.Name, items));
                }
            }

            ulong[] unknown = (savedIds ?? Array.Empty<ulong>()).Distinct().Where(id => !known.Contains(id)).ToArray();
            if (unknown.Length > 0)
            {
                groups.Add(new SelectableGroup(
                    LocalizationManager.Instance["ToolsCommands_UnknownGroup"],
                    new ObservableCollection<SelectableItem>(unknown.Select(id => new SelectableItem(id, UnknownName(id), true, true, SavePermission)))));
            }
        }

        partial void OnIsEnabledChanged(bool value) => SavePermission();

        partial void OnIsAllChannelsChanged(bool value) => SavePermission();

        partial void OnRoleScopeChanged(PermissionRoleScope value) => SavePermission();

        partial void OnAllowInDirectMessageChanged(bool value) => SavePermission();

        private void SetRoleScope(bool isChecked, PermissionRoleScope scope)
        {
            // ラジオボタンは、選ばれたほうの true だけを反映する（外れたほうの false は無視する）
            if (isChecked)
            {
                RoleScope = scope;
            }
        }

        /// <summary>
        /// 編集欄の内容で権限を保存する（読み込み中は保存しない）。
        /// </summary>
        private void SavePermission()
        {
            if (_isLoading || SelectedFeature is not FeatureListItem feature)
            {
                return;
            }

            FeaturePermission permission = new FeaturePermission
            {
                IsEnabled = IsEnabled,
                AllChannels = IsAllChannels,
                ChannelIds = SelectedIds(ChannelGroups),
                RoleScope = RoleScope,
                RoleIds = SelectedIds(RoleGroups),
                AllowInDirectMessage = AllowInDirectMessage,
            };
            _permissionService.SetPermission(feature.Kind, feature.Name, permission);
            CanResetPermission = true;
            UpdateListItem(feature);
        }

        private static List<ulong> SelectedIds(IEnumerable<SelectableGroup> groups)
            => groups.SelectMany(g => g.Items).Where(i => i.IsSelected).Select(i => i.Id).Distinct().ToList();

        private static string UnknownName(ulong id)
            => string.Format(CultureInfo.CurrentCulture, LocalizationManager.Instance["ToolsCommands_Unknown"], id);
    }
}
