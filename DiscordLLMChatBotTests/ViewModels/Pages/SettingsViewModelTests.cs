using System.ComponentModel;
using System.Globalization;
using System.IO;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBotTests.Fakes;
using Wpf.Ui.Appearance;

namespace DiscordLLMChatBotTests.ViewModels.Pages
{
    [Collection(LocalizationCollection.Name)]
    public class SettingsViewModelTests : IDisposable
    {
        private readonly string _tempDir;

        public SettingsViewModelTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        private Setting<AppConfig> CreateSetting()
            => new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json"), onLoad: false);

        private static SettingsViewModel CreateViewModel(Setting<AppConfig> setting)
            => new SettingsViewModel(setting, new FakeTokenProtector(), new FakeOllamaClient(), new FakeSnackbarService(),
                new DiscordLLMChatBot.Services.PresetService(setting, new DiscordLLMChatBot.Services.ConversationHistoryStore(), () => CultureInfo.GetCultureInfo("ja")));

        // ── コンストラクター ───────────────────────────────────────────────────

        [Fact]
        public void Constructor_Config_IsSet()
        {
            var setting = CreateSetting();

            var vm = CreateViewModel(setting);

            Assert.Same(setting, vm.Config);
        }

        // ── ThemeList ─────────────────────────────────────────────────────────

        [Fact]
        public void ThemeList_Count_IsTwo()
        {
            var vm = CreateViewModel(CreateSetting());

            Assert.Equal(2, vm.ThemeList.Count);
        }

        [Fact]
        public void ThemeList_ContainsLight()
        {
            var vm = CreateViewModel(CreateSetting());

            Assert.Contains(ApplicationTheme.Light, vm.ThemeList);
        }

        [Fact]
        public void ThemeList_ContainsDark()
        {
            var vm = CreateViewModel(CreateSetting());

            Assert.Contains(ApplicationTheme.Dark, vm.ThemeList);
        }

        // ── OnNavigatedToAsync ────────────────────────────────────────────────

        [Fact]
        public async Task OnNavigatedToAsync_AppVersion_StartsWithAppName()
        {
            var vm = CreateViewModel(CreateSetting());

            await vm.OnNavigatedToAsync();

            Assert.StartsWith("DiscordLLMChatBot - ", vm.AppVersion);
        }

        [Fact]
        public async Task OnNavigatedToAsync_SelectedTheme_LoadedFromConfig()
        {
            var setting = CreateSetting();
            setting.Data.WindowSetting.Theme = ApplicationTheme.Dark;
            var vm = CreateViewModel(setting);

            await vm.OnNavigatedToAsync();

            Assert.Equal(ApplicationTheme.Dark, vm.SelectedTheme);
        }

        [Fact]
        public async Task OnNavigatedToAsync_CalledTwice_DoesNotReset()
        {
            var setting = CreateSetting();
            var vm = CreateViewModel(setting);
            await vm.OnNavigatedToAsync();
            var versionAfterFirst = vm.AppVersion;

            await vm.OnNavigatedToAsync();

            Assert.Equal(versionAfterFirst, vm.AppVersion);
        }

        // ── SelectedTheme ──────────────────────────────────────────────────────

        [Fact]
        public void SelectedTheme_Set_UpdatesConfigTheme()
        {
            var setting = CreateSetting();
            var vm = CreateViewModel(setting);

            vm.SelectedTheme = ApplicationTheme.Dark;

            Assert.Equal(ApplicationTheme.Dark, setting.Data.WindowSetting.Theme);
        }

        [Fact]
        public void SelectedTheme_SetToLight_UpdatesConfigTheme()
        {
            var setting = CreateSetting();
            setting.Data.WindowSetting.Theme = ApplicationTheme.Dark;
            var vm = CreateViewModel(setting);

            vm.SelectedTheme = ApplicationTheme.Light;

            Assert.Equal(ApplicationTheme.Light, setting.Data.WindowSetting.Theme);
        }

        [Fact]
        public void SelectedTheme_Set_RaisesPropertyChanged()
        {
            var vm = CreateViewModel(CreateSetting());
            var changed = new List<string?>();
            ((INotifyPropertyChanged)vm).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            vm.SelectedTheme = ApplicationTheme.Dark;

            Assert.Contains("SelectedTheme", changed);
        }

        // ── OnNavigatedFromAsync ──────────────────────────────────────────────

        [Fact]
        public async Task OnNavigatedFromAsync_ReturnsCompletedTask()
        {
            var vm = CreateViewModel(CreateSetting());

            var task = vm.OnNavigatedFromAsync();
            await task;

            Assert.True(task.IsCompletedSuccessfully);
        }

        // ── LanguageList ──────────────────────────────────────────────────────

        [Fact]
        public void LanguageList_Count_IsTwo()
        {
            var vm = CreateViewModel(CreateSetting());

            Assert.Equal(2, vm.LanguageList.Count);
        }

        [Fact]
        public void LanguageList_ContainsJa()
        {
            var vm = CreateViewModel(CreateSetting());

            Assert.Contains(vm.LanguageList, l => l.Key == "ja");
        }

        [Fact]
        public void LanguageList_ContainsEn()
        {
            var vm = CreateViewModel(CreateSetting());

            Assert.Contains(vm.LanguageList, l => l.Key == "en");
        }

        // ── SelectedLanguage ────────────────────────────────────────────────────
        // LocalizationManager はプロセス全体で共有されるシングルトンのため、
        // テスト間で状態が漏れないよう各テストで元のカルチャを保存・復元する。

        [Fact]
        public void SelectedLanguage_Set_UpdatesConfigLanguage()
        {
            var original = LocalizationManager.Instance.CurrentCulture;
            try
            {
                var setting = CreateSetting();
                var vm = CreateViewModel(setting);

                vm.SelectedLanguage = "en";

                Assert.Equal("en", setting.Data.Language);
            }
            finally
            {
                LocalizationManager.Instance.CurrentCulture = original;
            }
        }

        [Fact]
        public void SelectedLanguage_Set_UpdatesLocalizationManagerCulture()
        {
            var original = LocalizationManager.Instance.CurrentCulture;
            try
            {
                var vm = CreateViewModel(CreateSetting());

                vm.SelectedLanguage = "en";

                Assert.Equal("en", LocalizationManager.Instance.CurrentCulture.TwoLetterISOLanguageName);
            }
            finally
            {
                LocalizationManager.Instance.CurrentCulture = original;
            }
        }

        [Fact]
        public void SelectedLanguage_Set_RaisesPropertyChanged()
        {
            var original = LocalizationManager.Instance.CurrentCulture;
            try
            {
                var vm = CreateViewModel(CreateSetting());
                var changed = new List<string?>();
                ((INotifyPropertyChanged)vm).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

                vm.SelectedLanguage = "en";

                Assert.Contains("SelectedLanguage", changed);
            }
            finally
            {
                LocalizationManager.Instance.CurrentCulture = original;
            }
        }

        [Fact]
        public async Task OnNavigatedToAsync_SelectedLanguage_LoadedFromConfig()
        {
            var original = LocalizationManager.Instance.CurrentCulture;
            try
            {
                var setting = CreateSetting();
                setting.Data.Language = "en";
                var vm = CreateViewModel(setting);

                await vm.OnNavigatedToAsync();

                Assert.Equal("en", vm.SelectedLanguage);
            }
            finally
            {
                LocalizationManager.Instance.CurrentCulture = original;
            }
        }
    }
}
