using ComfyUIToolsTemplate.Helpers;
using ComfyUIToolsTemplate.Models;
using ComfyUIToolsTemplate.Common;
using System.Globalization;
using Wpf.Ui.Abstractions.Controls;
using Wpf.Ui.Appearance;

namespace ComfyUIToolsTemplate.ViewModels.Pages
{
    /// <summary>
    /// 設定ページの ViewModel。テーマ切り替えの管理を担当する。
    /// </summary>
    public partial class SettingsViewModel : ObservableObject, INavigationAware
    {
        /// <summary>アプリケーション設定。</summary>
        public Setting<AppConfig> Config { get; }

        private bool _isInitialized = false;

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

        /// <summary>DI コンテナから設定を受け取って初期化する。</summary>
        public SettingsViewModel(Setting<AppConfig> config)
        {
            Config = config;
        }

        /// <summary>ページへナビゲートされたときに呼び出される。初回のみ初期化する。</summary>
        public Task OnNavigatedToAsync()
        {
            if (!_isInitialized)
                InitializeViewModel();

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
            AppVersion = $"ComfyUIToolsTemplate - {GetAssemblyVersion()}";
            SelectedTheme = Config.Data.WindowSetting.Theme;
            SelectedLanguage = Config.Data.Language;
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
    }
}
