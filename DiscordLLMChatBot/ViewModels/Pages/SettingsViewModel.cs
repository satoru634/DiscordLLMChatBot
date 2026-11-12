using System.Collections.ObjectModel;
using System.ComponentModel;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Services;
using OllamaLib.Models;
using OllamaLib.Services;
using System.Globalization;
using Wpf.Ui;
using Wpf.Ui.Abstractions.Controls;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBot.ViewModels.Pages
{
    /// <summary>
    /// 設定ページの ViewModel。テーマ・言語の切り替えと、ボット関連の設定（仕様 3.4・3.6）を担当する。
    /// 設定値は変更した時点で設定ファイルに保存する（トークンは「保存」「削除」ボタンを押した時点）。
    /// </summary>
    public partial class SettingsViewModel : ObservableObject, INavigationAware
    {
        private readonly ITokenProtector _tokenProtector;
        private readonly IOllamaClient _ollamaClient;
        private readonly ISnackbarService _snackbarService;
        private readonly IModelCapabilityCache? _capabilityCache;

        /// <summary>アプリケーション設定。</summary>
        public Setting<AppConfig> Config { get; }

        private bool _isInitialized = false;

        /// <summary>設定ファイルの値を画面に読み込んでいる最中かどうか（その間の変更通知では保存しない）。</summary>
        private bool _isLoading;

        /// <summary>モデル一覧を作り直している最中かどうか（その間の選択の変化では保存しない）。</summary>
        private bool _isUpdatingModelList;

        /// <summary>変更を購読しているボット設定（設定ファイルの再読み込みで差し替わった場合に購読し直すため保持する）。</summary>
        private BotSettingData? _subscribedBotSetting;

        /// <summary>アプリバージョン文字列。</summary>
        [ObservableProperty]
        private string _appVersion = String.Empty;

        /// <summary>選択中のテーマ。変更時に即時適用される。</summary>
        [ObservableProperty]
        private ApplicationTheme _selectedTheme;

        /// <summary>テーマ選択コンボボックスに表示する選択肢。</summary>
        public List<ApplicationTheme> ThemeList { get; } = new List<ApplicationTheme>
        {
            ApplicationTheme.Light,
            ApplicationTheme.Dark
        };

        /// <summary>選択中の表示言語（"ja" / "en"）。変更時に即時適用される。</summary>
        [ObservableProperty]
        private string _selectedLanguage = "ja";

        /// <summary>
        /// 言語選択コンボボックスに表示する選択肢。ラベルは翻訳せず現地語表記のまま固定する。
        /// </summary>
        public List<LanguageOption> LanguageList { get; } = new List<LanguageOption>
        {
            new("ja", "日本語"),
            new("en", "English"),
        };

        // ── Discord ボットトークン ────────────────────────────────────────

        /// <summary>新しいトークンの入力欄の値（保存後は空にする。保存済みのトークンは表示しない）。</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveTokenCommand))]
        private string _tokenInput = string.Empty;

        /// <summary>トークンが設定済み（復号できる）かどうか。</summary>
        [ObservableProperty]
        private bool _isTokenSet;

        /// <summary>トークンが未設定かどうか。</summary>
        [ObservableProperty]
        private bool _isTokenNotSet = true;

        /// <summary>保存されているトークンを復号できない（設定し直しが必要）かどうか。</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ClearTokenCommand))]
        private bool _isTokenUndecryptable;

        /// <summary>アプリ起動時にボットを自動起動するかどうか。</summary>
        [ObservableProperty]
        private bool _autoStart;

        // ── Ollama ──────────────────────────────────────────────────────

        /// <summary>Ollama の URL の入力欄の値。</summary>
        [ObservableProperty]
        private string _ollamaUrl = string.Empty;

        /// <summary>Ollama の URL の入力が正しくないかどうか（正しくない値は保存しない）。</summary>
        [ObservableProperty]
        private bool _isOllamaUrlInvalid;

        /// <summary>
        /// 使用モデルの選択肢（名前順。設定済みのモデルが Ollama にない場合も含める。仕様 3.6）。
        /// それぞれ、ツールに対応しているかどうかを持つ（仕様 7.4.2）。
        /// </summary>
        public ObservableCollection<ModelListItem> ModelList { get; } = new ObservableCollection<ModelListItem>();

        /// <summary>選択中の使用モデル（モデル名）。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsSelectedModelToolUnsupported))]
        private string? _selectedModel;

        /// <summary>
        /// 選んでいるモデルがツールに対応していない（または確認できなかった）かどうか（選択欄の下の案内に使う。仕様 7.4.2）。
        /// 確認中・確認していないモデルでは false。
        /// </summary>
        public bool IsSelectedModelToolUnsupported
            => ModelList.FirstOrDefault(m => m.Name == SelectedModel)?.SupportsTools == false;

        /// <summary>モデル一覧を取得中かどうか（取得中は「更新」ボタンを押せない）。</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RefreshModelsCommand))]
        private bool _isLoadingModels;

        // ── 会話・ログ ──────────────────────────────────────────────────

        /// <summary>会話履歴の保持件数（NumberBox の値が double のため double で持ち、保存時に整数へ丸める）。</summary>
        [ObservableProperty]
        private double _historyMaxCount = ConversationHistoryStore.DefaultMaxCount;

        /// <summary>ログの保持日数（保存時に整数へ丸める）。</summary>
        [ObservableProperty]
        private double _logRetentionDays = BotLogService.DefaultRetentionDays;

        // ── ツール ──────────────────────────────────────────────────────

        /// <summary>1 回の応答でツールを呼べる回数（保存時に整数へ丸める。仕様 7.4.1）。</summary>
        [ObservableProperty]
        private double _toolCallLimit = ChatBotSettings.DefaultToolCallLimit;

        /// <summary>使用したツールを応答に表示するかどうか（仕様 7.4.1）。</summary>
        [ObservableProperty]
        private bool _showUsedTools = true;

        /// <summary>ツールを呼べる回数の最小値（画面の入力範囲用）。</summary>
        public int ToolCallLimitMinimum => ChatBotSettings.MinToolCallLimit;

        /// <summary>ツールを呼べる回数の最大値（画面の入力範囲用）。</summary>
        public int ToolCallLimitMaximum => ChatBotSettings.MaxToolCallLimit;

        /// <summary>会話履歴の保持件数の最小値（画面の入力範囲用）。</summary>
        public int HistoryMaxCountMinimum => ConversationHistoryStore.MinMaxCount;

        /// <summary>会話履歴の保持件数の最大値（画面の入力範囲用）。</summary>
        public int HistoryMaxCountMaximum => ConversationHistoryStore.MaxMaxCount;

        /// <summary>ログの保持日数の最小値（画面の入力範囲用）。</summary>
        public int LogRetentionDaysMinimum => BotLogService.MinRetentionDays;

        /// <summary>ログの保持日数の最大値（画面の入力範囲用）。</summary>
        public int LogRetentionDaysMaximum => BotLogService.MaxRetentionDays;

        /// <summary>DI コンテナから設定と依存サービスを受け取って初期化する。</summary>
        /// <param name="config">設定</param>
        /// <param name="tokenProtector">トークンの暗号化</param>
        /// <param name="ollamaClient">Ollama クライアント（モデル一覧の取得）</param>
        /// <param name="snackbarService">スナックバー</param>
        /// <param name="capabilityCache">
        /// モデルがツールに対応しているかどうかの確認（仕様 7.4.2）。null の場合は確認せず、表示もしない
        /// </param>
        public SettingsViewModel(
            Setting<AppConfig> config,
            ITokenProtector tokenProtector,
            IOllamaClient ollamaClient,
            ISnackbarService snackbarService,
            IModelCapabilityCache? capabilityCache = null)
        {
            Config = config;
            _tokenProtector = tokenProtector;
            _ollamaClient = ollamaClient;
            _snackbarService = snackbarService;
            _capabilityCache = capabilityCache;
        }

        /// <summary>現在のボット設定。</summary>
        private BotSettingData BotSetting => Config.Data.BotSetting;

        /// <summary>
        /// ページへナビゲートされたときに呼び出される。初回のみ設定値を読み込み、毎回モデル一覧を取得し直す（仕様 3.6）。
        /// モデル一覧の取得は待たずに戻る（Ollama の応答が遅くても画面の表示を妨げないため）。
        /// </summary>
        public Task OnNavigatedToAsync()
        {
            if (!_isInitialized)
                InitializeViewModel();

            SubscribeBotSetting();
            UpdateTokenStatus();
            if (RefreshModelsCommand.CanExecute(null))
            {
                _ = RefreshModelsCommand.ExecuteAsync(null);
            }

            return Task.CompletedTask;
        }

        /// <summary>ページから離れるときに設定を保存する。</summary>
        public Task OnNavigatedFromAsync()
        {
            Config.Save();
            return Task.CompletedTask;
        }

        /// <summary>設定ファイルの値を各プロパティへ反映し、初期化済みフラグを立てる。</summary>
        private void InitializeViewModel()
        {
            _isLoading = true;
            try
            {
                AppVersion = $"DiscordLLMChatBot - {GetAssemblyVersion()}";
                SelectedTheme = Config.Data.WindowSetting.Theme;
                SelectedLanguage = Config.Data.Language;

                OllamaUrl = BotSetting.OllamaUrl;
                IsOllamaUrlInvalid = !OllamaClient.TryCreateBaseAddress(OllamaUrl, out _);
                UpdateModelList(Array.Empty<string>());
                HistoryMaxCount = BotSetting.HistoryMaxCount;
                LogRetentionDays = BotSetting.LogRetentionDays;
                AutoStart = BotSetting.AutoStart;
                ToolCallLimit = BotSetting.ToolCallLimit;
                ShowUsedTools = BotSetting.ShowUsedTools;
            }
            finally
            {
                _isLoading = false;
            }

            _isInitialized = true;
        }

        /// <summary>実行アセンブリのバージョン文字列を取得する。</summary>
        private string GetAssemblyVersion()
        {
            return System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString()
                ?? String.Empty;
        }

        /// <summary>テーマが変更されたとき、設定へ保存してアプリに即時適用する。</summary>
        partial void OnSelectedThemeChanged(ApplicationTheme value)
        {
            Config.Data.WindowSetting.Theme = value;
            ApplicationThemeManager.Apply(value);
        }

        /// <summary>言語が変更されたとき、設定へ保存してアプリに即時適用する（再起動不要）。</summary>
        partial void OnSelectedLanguageChanged(string value)
        {
            Config.Data.Language = value;
            LocalizationManager.Instance.CurrentCulture = new CultureInfo(value);
        }

        // ── Discord ボットトークン ────────────────────────────────────────

        /// <summary>
        /// 保存されているトークンの状態（設定済み・未設定・復号できない）を表示に反映する。
        /// </summary>
        private void UpdateTokenStatus()
        {
            string encrypted = BotSetting.EncryptedDiscordToken;
            bool decrypted = _tokenProtector.TryUnprotect(encrypted, out _);
            IsTokenSet = decrypted;
            IsTokenUndecryptable = !decrypted && !string.IsNullOrEmpty(encrypted);
            IsTokenNotSet = !decrypted && string.IsNullOrEmpty(encrypted);
            ClearTokenCommand.NotifyCanExecuteChanged();
        }

        /// <summary>入力されたトークンを保存できるかどうか（空白以外の入力があるとき）。</summary>
        private bool CanSaveToken() => !string.IsNullOrWhiteSpace(TokenInput);

        /// <summary>
        /// 入力されたトークンを暗号化して保存し、入力欄を空にする（仕様 3.4・3.5）。
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanSaveToken))]
        private void SaveToken()
        {
            BotSetting.EncryptedDiscordToken = _tokenProtector.Protect(TokenInput.Trim());
            Config.Save();
            TokenInput = string.Empty;
            UpdateTokenStatus();
            _snackbarService.Show(
                LocalizationManager.Instance["Settings_TokenLabel"],
                LocalizationManager.Instance["Settings_TokenSaved"],
                ControlAppearance.Success,
                null,
                _snackbarService.DefaultTimeOut);
        }

        /// <summary>保存済みのトークンを削除できるかどうか（設定済み、または復号できないトークンがあるとき）。</summary>
        private bool CanClearToken() => IsTokenSet || IsTokenUndecryptable;

        /// <summary>
        /// 保存済みのトークンを削除する（未設定に戻す）。
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanClearToken))]
        private void ClearToken()
        {
            BotSetting.EncryptedDiscordToken = string.Empty;
            Config.Save();
            UpdateTokenStatus();
            _snackbarService.Show(
                LocalizationManager.Instance["Settings_TokenLabel"],
                LocalizationManager.Instance["Settings_TokenCleared"],
                ControlAppearance.Info,
                null,
                _snackbarService.DefaultTimeOut);
        }

        /// <summary>自動起動の設定が変更されたとき、保存する。</summary>
        partial void OnAutoStartChanged(bool value)
        {
            if (_isLoading)
                return;

            BotSetting.AutoStart = value;
            Config.Save();
        }

        // ── Ollama ──────────────────────────────────────────────────────

        /// <summary>
        /// Ollama の URL が変更されたとき、正しい URL の場合だけ保存する（正しくない間はエラーを表示する）。
        /// 保存すると、BotControlService が Ollama クライアントに反映する。
        /// </summary>
        partial void OnOllamaUrlChanged(string value)
        {
            if (_isLoading)
                return;

            bool isValid = OllamaClient.TryCreateBaseAddress(value, out _);
            IsOllamaUrlInvalid = !isValid;
            if (isValid)
            {
                BotSetting.OllamaUrl = value.Trim();
                Config.Save();
            }
        }

        /// <summary>モデル一覧を取得できるかどうか（取得中でないとき）。</summary>
        private bool CanRefreshModels() => !IsLoadingModels;

        /// <summary>
        /// Ollama からモデル一覧を取得し直す（仕様 3.6）。失敗した場合はスナックバーで通知し、一覧は前回の内容のままにする。
        /// 一覧を表示したあと、各モデルがツールに対応しているかどうかを確認する（仕様 7.4.2）。確認が終わるまで「更新」は押せない。
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanRefreshModels))]
        private async Task RefreshModelsAsync()
        {
            IsLoadingModels = true;
            try
            {
                // ボットが停止中でも、保存されている URL に問い合わせる
                if (OllamaClient.TryCreateBaseAddress(BotSetting.OllamaUrl, out Uri? baseAddress) && baseAddress != null)
                {
                    _ollamaClient.BaseAddress = baseAddress;
                }

                IReadOnlyList<OllamaModelInfo> models = await _ollamaClient.GetModelsAsync();
                string[] names = models.Select(m => m.Name).ToArray();
                UpdateModelList(names);
                await CheckToolSupportAsync(names);
            }
            catch (Exception ex)
            {
                _snackbarService.Show(
                    LocalizationManager.Instance["Settings_ModelLoadFailed"],
                    ex.Message,
                    ControlAppearance.Danger,
                    null,
                    _snackbarService.DefaultTimeOut);
            }
            finally
            {
                IsLoadingModels = false;
            }
        }

        /// <summary>
        /// Ollama の一覧にあるモデルについて、ツールに対応しているかどうかを確認して選択肢に反映する（仕様 7.4.2）。
        /// 確認の結果は <see cref="IModelCapabilityCache"/> が一定時間覚えているため、応答の流れと共有される。
        /// </summary>
        private async Task CheckToolSupportAsync(IReadOnlyCollection<string> names)
        {
            if (_capabilityCache == null)
                return;

            IModelCapabilityCache cache = _capabilityCache;
            (string Name, bool Supports)[] results = await Task.WhenAll(names.Distinct(StringComparer.Ordinal).Select(async name =>
                (name, await cache.SupportsToolsAsync(name, CancellationToken.None))));

            foreach ((string name, bool supports) in results)
            {
                // 確認中に一覧が作り直されていても、同じ名前の選択肢があれば反映する
                ModelListItem? item = ModelList.FirstOrDefault(m => m.Name == name);
                if (item != null)
                    item.SupportsTools = supports;
            }

            OnPropertyChanged(nameof(IsSelectedModelToolUnsupported));
        }

        /// <summary>
        /// モデルの選択肢を作り直し、設定済みのモデルを選択状態にする。
        /// 設定済みのモデルが一覧にない場合も、消さずに選択肢に加える（仕様 3.6）。
        /// 作り直す前に確認済みだった、ツールに対応しているかどうかは引き継ぐ。
        /// </summary>
        private void UpdateModelList(IEnumerable<string> names)
        {
            string configured = BotSetting.Model;
            Dictionary<string, bool?> known = ModelList
                .GroupBy(m => m.Name, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First().SupportsTools, StringComparer.Ordinal);
            _isUpdatingModelList = true;
            try
            {
                ModelList.Clear();
                foreach (string name in names)
                {
                    ModelList.Add(new ModelListItem(name, known.GetValueOrDefault(name)));
                }

                if (!string.IsNullOrWhiteSpace(configured) && ModelList.All(m => m.Name != configured))
                {
                    ModelList.Add(new ModelListItem(configured, known.GetValueOrDefault(configured)));
                }

                SelectedModel = string.IsNullOrWhiteSpace(configured) ? null : configured;
            }
            finally
            {
                _isUpdatingModelList = false;
            }

            OnPropertyChanged(nameof(IsSelectedModelToolUnsupported));
        }

        /// <summary>
        /// ボット設定の変更を購読する。スラッシュコマンド（<c>/model</c>）で使用モデルが変更された場合に、画面の表示に反映するため（仕様 7.2.2）。
        /// </summary>
        private void SubscribeBotSetting()
        {
            BotSettingData current = BotSetting;
            if (ReferenceEquals(current, _subscribedBotSetting))
                return;

            if (_subscribedBotSetting != null)
                _subscribedBotSetting.PropertyChanged -= OnBotSettingPropertyChanged;

            current.PropertyChanged += OnBotSettingPropertyChanged;
            _subscribedBotSetting = current;
        }

        /// <summary>
        /// 使用モデルが画面以外から変更されたら、選択状態を合わせる（選択肢にないモデルなら選択肢に加える）。
        /// </summary>
        private void OnBotSettingPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(BotSettingData.Model))
                return;

            UiThread.Run(() =>
            {
                if (!_isUpdatingModelList && SelectedModel != BotSetting.Model)
                    UpdateModelList(ModelList.Select(m => m.Name).ToArray());
            });
        }

        /// <summary>使用モデルが選択されたとき、保存する（選択肢の作り直し中の変化は無視する）。</summary>
        partial void OnSelectedModelChanged(string? value)
        {
            if (_isLoading || _isUpdatingModelList || string.IsNullOrWhiteSpace(value))
                return;

            BotSetting.Model = value;
            Config.Save();
        }

        // ── 会話・ログ ──────────────────────────────────────────────────

        /// <summary>会話履歴の保持件数が変更されたとき、範囲内の整数に丸めて保存する。</summary>
        partial void OnHistoryMaxCountChanged(double value)
        {
            if (_isLoading)
                return;

            int clamped = ClampToInt(value, ConversationHistoryStore.MinMaxCount, ConversationHistoryStore.MaxMaxCount);
            BotSetting.HistoryMaxCount = clamped;
            Config.Save();
            if (clamped != value)
            {
                HistoryMaxCount = clamped;
            }
        }

        /// <summary>ログの保持日数が変更されたとき、範囲内の整数に丸めて保存する。</summary>
        partial void OnLogRetentionDaysChanged(double value)
        {
            if (_isLoading)
                return;

            int clamped = ClampToInt(value, BotLogService.MinRetentionDays, BotLogService.MaxRetentionDays);
            BotSetting.LogRetentionDays = clamped;
            Config.Save();
            if (clamped != value)
            {
                LogRetentionDays = clamped;
            }
        }

        // ── ツール ──────────────────────────────────────────────────────

        /// <summary>ツールを呼べる回数が変更されたとき、範囲内の整数に丸めて保存する。</summary>
        partial void OnToolCallLimitChanged(double value)
        {
            if (_isLoading)
                return;

            int clamped = ClampToInt(value, ChatBotSettings.MinToolCallLimit, ChatBotSettings.MaxToolCallLimit);
            BotSetting.ToolCallLimit = clamped;
            Config.Save();
            if (clamped != value)
            {
                ToolCallLimit = clamped;
            }
        }

        /// <summary>使用したツールの表示の設定が変更されたとき、保存する。</summary>
        partial void OnShowUsedToolsChanged(bool value)
        {
            if (_isLoading)
                return;

            BotSetting.ShowUsedTools = value;
            Config.Save();
        }

        /// <summary>
        /// 数値を四捨五入して整数にし、範囲内に収める（NaN は最小値にする）。
        /// </summary>
        internal static int ClampToInt(double value, int minimum, int maximum)
        {
            if (double.IsNaN(value))
            {
                return minimum;
            }

            double rounded = Math.Round(value, MidpointRounding.AwayFromZero);
            return (int)Math.Clamp(rounded, minimum, maximum);
        }
    }
}
