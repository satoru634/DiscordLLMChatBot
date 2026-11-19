using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using McpHostLib.Models;
using Wpf.Ui.Abstractions.Controls;

namespace DiscordLLMChatBot.ViewModels.Pages
{
    /// <summary>
    /// 「プラグイン」画面の ViewModel（仕様 7.6.3）。
    /// プラグインの一覧・有効化（内容の確認）・無効化と、設定値の入力を担当する。設定は変更した時点で保存する。
    /// </summary>
    public partial class PluginsViewModel : ObservableObject, INavigationAware
    {
        private readonly IPluginService _pluginService;
        private readonly Func<string, string, Task<bool>> _confirm;
        private readonly Action<Action> _dispatch;
        private readonly Action<string> _openFolder;

        /// <summary>一覧を作り直している最中かどうか（その間の選択の変化では設定欄を作り直さない）。</summary>
        private bool _isRebuilding;

        /// <summary>読み込めたプラグイン（フォルダー名の順）。</summary>
        public ObservableCollection<PluginListItem> Plugins { get; } = new ObservableCollection<PluginListItem>();

        /// <summary>読み込めなかったフォルダー。</summary>
        public ObservableCollection<PluginLoadErrorItem> LoadErrors { get; } = new ObservableCollection<PluginLoadErrorItem>();

        /// <summary>選んでいるプラグインの設定項目。</summary>
        public ObservableCollection<PluginSettingItem> Settings { get; } = new ObservableCollection<PluginSettingItem>();

        /// <summary>選んでいるプラグイン。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelectedPlugin))]
        [NotifyCanExecuteChangedFor(nameof(EnableCommand), nameof(DisableCommand))]
        private PluginListItem? _selectedPlugin;

        /// <summary>プラグインを起動し直している最中かどうか（その間は有効・無効・起動し直しを押せない）。</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(EnableCommand), nameof(DisableCommand), nameof(RestartCommand))]
        private bool _isBusy;

        /// <summary>プラグインを起動している間（ボットの起動中）かどうか（「プラグインを起動し直す」を押せるかどうか）。</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RestartCommand))]
        private bool _isActive;

        /// <summary>プラグインがない場合の案内（plugins フォルダーの場所を含む）。</summary>
        public string NoPluginsText => string.Format(CultureInfo.CurrentCulture, LocalizationManager.Instance["Plugins_NoPlugins"], PluginDirectory);

        /// <summary>plugins フォルダーのパス。</summary>
        public string PluginDirectory { get; }

        /// <summary>プラグインを選んでいるかどうか。</summary>
        public bool HasSelectedPlugin => SelectedPlugin != null;

        /// <summary>読み込めたプラグインも、読み込めなかったフォルダーもないかどうか。</summary>
        public bool HasNoPlugins => Plugins.Count == 0 && LoadErrors.Count == 0;

        /// <summary>読み込めなかったフォルダーがあるかどうか。</summary>
        public bool HasLoadErrors => LoadErrors.Count > 0;

        /// <summary>選んでいるプラグインに設定項目がないかどうか。</summary>
        public bool HasNoSettings => Settings.Count == 0;

        /// <param name="pluginService">プラグイン</param>
        /// <param name="confirm">有効にする前の確認（タイトル・本文 → 「有効にする」を選んだら true）</param>
        /// <param name="pluginDirectory">plugins フォルダーのパス</param>
        /// <param name="dispatch">UI スレッドで処理を実行する関数（null の場合はアプリの Dispatcher を使う）</param>
        /// <param name="openFolder">フォルダーを開く関数（null の場合は、作ってからエクスプローラーで開く）</param>
        public PluginsViewModel(
            IPluginService pluginService,
            Func<string, string, Task<bool>> confirm,
            string pluginDirectory,
            Action<Action>? dispatch = null,
            Action<string>? openFolder = null)
        {
            _pluginService = pluginService ?? throw new ArgumentNullException(nameof(pluginService));
            _confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
            PluginDirectory = pluginDirectory ?? throw new ArgumentNullException(nameof(pluginDirectory));
            _dispatch = dispatch ?? UiThread.Run;
            _openFolder = openFolder ?? OpenInExplorer;

            // プラグインの状態の変化は、プラグインを動かしているスレッドから届く
            _pluginService.PluginsChanged += (_, _) => _dispatch(RefreshStatuses);
            LocalizationManager.Instance.PropertyChanged += (_, _) => _dispatch(RefreshTexts);
        }

        /// <summary>画面を表示するたびに、plugins フォルダーを読み直す（仕様 7.6.3）。</summary>
        public Task OnNavigatedToAsync()
        {
            Reload();
            return Task.CompletedTask;
        }

        /// <summary>ページから離れるときは何もしない（変更は都度保存している）。</summary>
        public Task OnNavigatedFromAsync() => Task.CompletedTask;

        /// <summary>plugins フォルダーを読み直して、一覧を作り直す。選んでいたプラグインは、選んだままにする。</summary>
        [RelayCommand]
        private void Reload()
        {
            string? selectedId = SelectedPlugin?.Id;
            PluginDiscoveryResult discovery = _pluginService.LoadManifests();
            _isRebuilding = true;
            try
            {
                Plugins.Clear();
                foreach (PluginManifest manifest in discovery.Manifests)
                {
                    Plugins.Add(new PluginListItem(manifest));
                }

                LoadErrors.Clear();
                foreach (PluginLoadError error in discovery.Errors)
                {
                    LoadErrors.Add(new PluginLoadErrorItem(Path.GetFileName(error.Directory.TrimEnd('\\', '/')), error.Message));
                }

                SelectedPlugin = Plugins.FirstOrDefault(p => p.Id == selectedId) ?? Plugins.FirstOrDefault();
            }
            finally
            {
                _isRebuilding = false;
            }

            OnPropertyChanged(nameof(HasNoPlugins));
            OnPropertyChanged(nameof(HasLoadErrors));
            RefreshStatuses();
            RebuildSettings();
        }

        /// <summary>plugins フォルダーをエクスプローラーで開く。</summary>
        [RelayCommand]
        private void OpenFolder() => _openFolder(PluginDirectory);

        /// <summary>
        /// 確認のダイアログを表示し、「有効にする」を選んだ場合だけ、選んでいるプラグインを有効にして反映する（仕様 7.6.3）。
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanEnable))]
        private async Task EnableAsync()
        {
            if (SelectedPlugin is not PluginListItem plugin)
            {
                return;
            }

            LocalizationManager text = LocalizationManager.Instance;
            string title = string.Format(CultureInfo.CurrentCulture, text["Plugins_ConfirmTitle"], plugin.Name);
            string message = string.Format(CultureInfo.CurrentCulture, text["Plugins_ConfirmMessage"], plugin.Name, plugin.Author, plugin.Version, plugin.CommandLine);
            if (!await _confirm(title, message))
            {
                return;
            }

            _pluginService.Enable(plugin.Manifest);
            await ApplyAsync();
        }

        private bool CanEnable() => !IsBusy && SelectedPlugin is { CanEnable: true };

        /// <summary>選んでいるプラグインを無効にして反映する（設定値は残す）。</summary>
        [RelayCommand(CanExecute = nameof(CanDisable))]
        private async Task DisableAsync()
        {
            if (SelectedPlugin is not PluginListItem plugin)
            {
                return;
            }

            _pluginService.Disable(plugin.Id);
            await ApplyAsync();
        }

        private bool CanDisable() => !IsBusy && SelectedPlugin is { CanDisable: true };

        /// <summary>プラグインを起動し直して、設定値の変更を反映する（プラグインを起動している間だけ）。</summary>
        [RelayCommand(CanExecute = nameof(CanRestart))]
        private Task RestartAsync() => ApplyAsync();

        private bool CanRestart() => !IsBusy && IsActive;

        partial void OnSelectedPluginChanged(PluginListItem? value)
        {
            if (!_isRebuilding)
            {
                RebuildSettings();
            }
        }

        /// <summary>変更を反映する（起動している間は、プラグインを起動し直す）。</summary>
        private async Task ApplyAsync()
        {
            RefreshStatuses();
            IsBusy = true;
            try
            {
                await _pluginService.ApplyChangesAsync();
            }
            finally
            {
                IsBusy = false;
                RefreshStatuses();
            }
        }

        /// <summary>選んでいるプラグインの設定項目を作り直す。</summary>
        private void RebuildSettings()
        {
            Settings.Clear();
            if (SelectedPlugin is PluginListItem plugin)
            {
                foreach (PluginSettingDefinition definition in plugin.Manifest.Settings)
                {
                    Settings.Add(new PluginSettingItem(_pluginService, plugin.Id, definition));
                }
            }

            OnPropertyChanged(nameof(HasNoSettings));
        }

        /// <summary>各プラグインの有効・無効と動作の状態の表示を更新する。</summary>
        private void RefreshStatuses()
        {
            IsActive = _pluginService.IsActive;
            LocalizationManager text = LocalizationManager.Instance;
            foreach (PluginListItem item in Plugins)
            {
                item.Status = PluginListItem.GetStatus(item.Manifest, _pluginService.GetConfig(item.Id));
                item.StatusText = text[item.Status switch
                {
                    PluginEnableStatus.Enabled => "Plugins_Status_Enabled",
                    PluginEnableStatus.NeedsApproval => "Plugins_Status_NeedsApproval",
                    _ => "Plugins_Status_Disabled",
                }];
                PluginState? state = item.IsEnabled ? _pluginService.GetState(item.Id) : null;
                item.RuntimeText = state switch
                {
                    PluginState.Starting => text["Plugins_State_Starting"],
                    PluginState.Running => text["Plugins_State_Running"],
                    PluginState.WaitingToRestart => text["Plugins_State_WaitingToRestart"],
                    PluginState.Failed => text["Plugins_State_Failed"],
                    PluginState.Stopped => text["Plugins_State_Stopped"],
                    _ => string.Empty,
                };
            }

            EnableCommand.NotifyCanExecuteChanged();
            DisableCommand.NotifyCanExecuteChanged();
        }

        /// <summary>表示言語が変わったときに、文言を更新する。</summary>
        private void RefreshTexts()
        {
            OnPropertyChanged(nameof(NoPluginsText));
            RefreshStatuses();
            foreach (PluginSettingItem setting in Settings)
            {
                setting.RefreshTexts();
            }
        }

        /// <summary>フォルダーを（なければ作ってから）エクスプローラーで開く。</summary>
        private static void OpenInExplorer(string path)
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
    }
}
