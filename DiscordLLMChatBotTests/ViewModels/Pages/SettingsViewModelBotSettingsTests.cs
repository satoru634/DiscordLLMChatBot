using System.Globalization;
using System.IO;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBotTests.Fakes;
using OllamaLib;
using OllamaLib.Models;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBotTests.ViewModels.Pages
{
    /// <summary>
    /// 設定画面のボット関連の設定（仕様 3.4・3.6）のテスト。
    /// スナックバーの文言・既定のシステムプロンプトは表示言語に依存するため、言語を固定して実行する。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class SettingsViewModelBotSettingsTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly string _settingPath;
        private readonly Setting<AppConfig> _setting;
        private readonly FakeTokenProtector _tokenProtector = new FakeTokenProtector();
        private readonly FakeOllamaClient _ollama = new FakeOllamaClient();
        private readonly FakeSnackbarService _snackbar = new FakeSnackbarService();
        private readonly PresetService _presets;
        private readonly CultureInfo _originalCulture;

        public SettingsViewModelBotSettingsTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _settingPath = Path.Combine(_tempDir, "setting.json");
            _setting = new Setting<AppConfig>(_settingPath, onLoad: false);
            _presets = new PresetService(_setting, new ConversationHistoryStore(), () => LocalizationManager.Instance.CurrentCulture);
            _originalCulture = LocalizationManager.Instance.CurrentCulture;
            LocalizationManager.Instance.CurrentCulture = new CultureInfo("ja");
        }

        public void Dispose()
        {
            LocalizationManager.Instance.CurrentCulture = _originalCulture;
            Directory.Delete(_tempDir, recursive: true);
        }

        private BotSettingData Bot => _setting.Data.BotSetting;

        /// <summary>設定ファイルに保存された内容を読み直す。</summary>
        private BotSettingData Saved => new Setting<AppConfig>(_settingPath).Data.BotSetting;

        private static OllamaModelInfo Model(string name) => new OllamaModelInfo(name, 0, null);

        private void ReturnModels(params string[] names)
        {
            _ollama.OnGetModels = _ => Task.FromResult<IReadOnlyList<OllamaModelInfo>>(names.Select(Model).ToArray());
        }

        /// <summary>ViewModel を作り、画面を表示したときの処理（モデル一覧の取得を含む）が終わるまで待つ。</summary>
        private async Task<SettingsViewModel> CreateAndNavigateAsync()
        {
            SettingsViewModel vm = new SettingsViewModel(_setting, _tokenProtector, _ollama, _snackbar, _presets);
            await vm.OnNavigatedToAsync();
            if (vm.RefreshModelsCommand.ExecutionTask is Task task)
            {
                await task;
            }

            return vm;
        }

        // ── 画面以外からの使用モデルの変更（仕様 7.2.2 の /model） ─────────

        [Fact]
        public async Task ModelChangedOutside_SelectedModelFollows()
        {
            ReturnModels("gemma3:12b", "qwen3:8b");
            Bot.Model = "gemma3:12b";
            SettingsViewModel vm = await CreateAndNavigateAsync();

            Bot.Model = "qwen3:8b";

            Assert.Equal("qwen3:8b", vm.SelectedModel);
            Assert.Equal(new[] { "gemma3:12b", "qwen3:8b" }, vm.ModelList);
        }

        [Fact]
        public async Task ModelChangedOutside_NotInList_AddedToList()
        {
            ReturnModels("gemma3:12b");
            Bot.Model = "gemma3:12b";
            SettingsViewModel vm = await CreateAndNavigateAsync();

            Bot.Model = "llama3.2:3b";

            Assert.Equal("llama3.2:3b", vm.SelectedModel);
            Assert.Contains("llama3.2:3b", vm.ModelList);
        }

        [Fact]
        public async Task ModelChangedOnScreen_StillSavedOnce()
        {
            ReturnModels("gemma3:12b", "qwen3:8b");
            Bot.Model = "gemma3:12b";
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.SelectedModel = "qwen3:8b";

            Assert.Equal("qwen3:8b", Bot.Model);
            Assert.Equal("qwen3:8b", Saved.Model);
            Assert.Equal(new[] { "gemma3:12b", "qwen3:8b" }, vm.ModelList);
        }

        [Fact]
        public async Task ConfigReloaded_SubscribesToNewBotSetting()
        {
            ReturnModels("gemma3:12b", "qwen3:8b");
            SettingsViewModel vm = await CreateAndNavigateAsync();
            _setting.Data = new AppConfig();
            await vm.OnNavigatedToAsync();

            _setting.Data.BotSetting.Model = "qwen3:8b";

            Assert.Equal("qwen3:8b", vm.SelectedModel);
        }

        // ── 読み込み ───────────────────────────────────────────────────────

        [Fact]
        public async Task OnNavigatedToAsync_LoadsBotSettings()
        {
            Bot.OllamaUrl = "http://192.168.0.10:11434";
            Bot.Model = "gemma3:12b";
            Bot.SystemPrompt = "関西弁で答えて";
            Bot.HistoryMaxCount = 8;
            Bot.LogRetentionDays = 90;
            Bot.AutoStart = true;

            SettingsViewModel vm = await CreateAndNavigateAsync();

            Assert.Equal("http://192.168.0.10:11434", vm.OllamaUrl);
            Assert.False(vm.IsOllamaUrlInvalid);
            Assert.Equal("gemma3:12b", vm.SelectedModel);
            Assert.Equal("関西弁で答えて", vm.SystemPrompt);
            Assert.Equal(8, vm.HistoryMaxCount);
            Assert.Equal(90, vm.LogRetentionDays);
            Assert.True(vm.AutoStart);
        }

        [Fact]
        public async Task OnNavigatedToAsync_DoesNotSaveWhileLoading()
        {
            Bot.Model = "gemma3:12b";
            // 既定のプリセットを作る（移行による保存）のは画面の読み込みとは別のため、先に済ませておく
            _presets.GetDefaultPreset();
            File.Delete(_settingPath);

            await CreateAndNavigateAsync();

            Assert.False(File.Exists(_settingPath));
        }

        [Fact]
        public void Range_ExposesSpecificationLimits()
        {
            SettingsViewModel vm = new SettingsViewModel(_setting, _tokenProtector, _ollama, _snackbar, _presets);

            Assert.Equal((1, 100), (vm.HistoryMaxCountMinimum, vm.HistoryMaxCountMaximum));
            Assert.Equal((1, 365), (vm.LogRetentionDaysMinimum, vm.LogRetentionDaysMaximum));
        }

        // ── Discord ボットトークン ────────────────────────────────────────

        [Fact]
        public async Task TokenStatus_NotSet()
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();

            Assert.True(vm.IsTokenNotSet);
            Assert.False(vm.IsTokenSet);
            Assert.False(vm.IsTokenUndecryptable);
            Assert.False(vm.ClearTokenCommand.CanExecute(null));
        }

        [Fact]
        public async Task TokenStatus_Set_DoesNotShowSavedToken()
        {
            Bot.EncryptedDiscordToken = _tokenProtector.Protect("secret-token");

            SettingsViewModel vm = await CreateAndNavigateAsync();

            Assert.True(vm.IsTokenSet);
            Assert.False(vm.IsTokenNotSet);
            Assert.Equal(string.Empty, vm.TokenInput);
            Assert.True(vm.ClearTokenCommand.CanExecute(null));
        }

        [Fact]
        public async Task TokenStatus_Undecryptable()
        {
            Bot.EncryptedDiscordToken = "別の PC で暗号化された値";

            SettingsViewModel vm = await CreateAndNavigateAsync();

            Assert.True(vm.IsTokenUndecryptable);
            Assert.False(vm.IsTokenSet);
            Assert.False(vm.IsTokenNotSet);
            Assert.True(vm.ClearTokenCommand.CanExecute(null));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task SaveToken_BlankInput_CannotExecute(string input)
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.TokenInput = input;

            Assert.False(vm.SaveTokenCommand.CanExecute(null));
        }

        [Fact]
        public async Task SaveToken_EncryptsTrimmedTokenSavesAndClearsInput()
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();
            vm.TokenInput = "  new-token  ";

            vm.SaveTokenCommand.Execute(null);

            Assert.Equal("enc:new-token", Bot.EncryptedDiscordToken);
            Assert.Equal("enc:new-token", Saved.EncryptedDiscordToken);
            Assert.Equal(string.Empty, vm.TokenInput);
            Assert.True(vm.IsTokenSet);
            var call = Assert.Single(_snackbar.Calls);
            Assert.Equal("Discord ボットトークンを保存しました。", call.Message);
            Assert.Equal(ControlAppearance.Success, call.Appearance);
        }

        [Fact]
        public async Task ClearToken_RemovesTokenAndSaves()
        {
            Bot.EncryptedDiscordToken = _tokenProtector.Protect("secret-token");
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.ClearTokenCommand.Execute(null);

            Assert.Equal(string.Empty, Saved.EncryptedDiscordToken);
            Assert.True(vm.IsTokenNotSet);
            Assert.False(vm.ClearTokenCommand.CanExecute(null));
            Assert.Equal("Discord ボットトークンを削除しました。", Assert.Single(_snackbar.Calls).Message);
        }

        // ── 自動起動 ───────────────────────────────────────────────────────

        [Fact]
        public async Task AutoStart_Changed_Saved()
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.AutoStart = true;

            Assert.True(Saved.AutoStart);
        }

        // ── Ollama の URL ───────────────────────────────────────────────────

        [Fact]
        public async Task OllamaUrl_ValidValue_SavedTrimmed()
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.OllamaUrl = " http://other-host:11434 ";

            Assert.False(vm.IsOllamaUrlInvalid);
            Assert.Equal("http://other-host:11434", Saved.OllamaUrl);
        }

        [Theory]
        [InlineData("localhost:11434")]
        [InlineData("ftp://localhost")]
        [InlineData("")]
        public async Task OllamaUrl_InvalidValue_ShowsErrorAndNotSaved(string url)
        {
            Bot.OllamaUrl = "http://saved-host:11434";
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.OllamaUrl = url;

            Assert.True(vm.IsOllamaUrlInvalid);
            Assert.Equal("http://saved-host:11434", Bot.OllamaUrl);
        }

        [Fact]
        public async Task OllamaUrl_InvalidThenValid_ClearsError()
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();
            vm.OllamaUrl = "入力途中";

            vm.OllamaUrl = "http://localhost:11434";

            Assert.False(vm.IsOllamaUrlInvalid);
        }

        // ── モデル一覧（仕様 3.6） ───────────────────────────────────────────

        [Fact]
        public async Task OnNavigatedToAsync_FetchesModelsFromSavedUrl()
        {
            Bot.OllamaUrl = "http://model-host:11434";
            ReturnModels("gemma3:12b", "llama3:8b");

            SettingsViewModel vm = await CreateAndNavigateAsync();

            Assert.Equal(new[] { "gemma3:12b", "llama3:8b" }, vm.ModelList);
            Assert.Equal("http://model-host:11434/", Assert.Single(_ollama.GetModelsCalls).AbsoluteUri);
        }

        [Fact]
        public async Task OnNavigatedToAsync_EveryTime_FetchesModelsAgain()
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();

            await vm.OnNavigatedToAsync();
            await vm.RefreshModelsCommand.ExecutionTask!;

            Assert.Equal(2, _ollama.GetModelsCalls.Count);
        }

        [Fact]
        public async Task ModelList_ConfiguredModelMissing_KeptAndSelected()
        {
            Bot.Model = "deleted-model:7b";
            ReturnModels("gemma3:12b");

            SettingsViewModel vm = await CreateAndNavigateAsync();

            Assert.Equal(new[] { "gemma3:12b", "deleted-model:7b" }, vm.ModelList);
            Assert.Equal("deleted-model:7b", vm.SelectedModel);
            Assert.Equal("deleted-model:7b", Bot.Model);
        }

        [Fact]
        public async Task ModelList_NoConfiguredModel_NothingSelected()
        {
            ReturnModels("gemma3:12b");

            SettingsViewModel vm = await CreateAndNavigateAsync();

            Assert.Null(vm.SelectedModel);
            Assert.Equal(string.Empty, Bot.Model);
        }

        [Fact]
        public async Task SelectedModel_Changed_Saved()
        {
            ReturnModels("gemma3:12b", "qwen3:8b");
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.SelectedModel = "qwen3:8b";

            Assert.Equal("qwen3:8b", Saved.Model);
        }

        [Fact]
        public async Task SelectedModel_SetToNull_DoesNotClearSetting()
        {
            // コンボボックスの選択肢を作り直したときに一時的に null が入っても、設定は消さない
            Bot.Model = "gemma3:12b";
            ReturnModels("gemma3:12b");
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.SelectedModel = null;

            Assert.Equal("gemma3:12b", Bot.Model);
        }

        [Fact]
        public async Task RefreshModels_Fails_ShowsSnackbarAndKeepsList()
        {
            ReturnModels("gemma3:12b");
            SettingsViewModel vm = await CreateAndNavigateAsync();
            _ollama.OnGetModels = _ => Task.FromException<IReadOnlyList<OllamaModelInfo>>(
                new OllamaException(OllamaErrorKind.ConnectionFailed, "Ollama（http://localhost:11434/）に接続できませんでした。"));

            await vm.RefreshModelsCommand.ExecuteAsync(null);

            Assert.Equal(new[] { "gemma3:12b" }, vm.ModelList);
            var call = Assert.Single(_snackbar.Calls);
            Assert.Equal("モデル一覧を取得できませんでした", call.Title);
            Assert.Equal("Ollama（http://localhost:11434/）に接続できませんでした。", call.Message);
            Assert.Equal(ControlAppearance.Danger, call.Appearance);
            Assert.False(vm.IsLoadingModels);
        }

        [Fact]
        public async Task RefreshModels_WhileLoading_CannotExecute()
        {
            TaskCompletionSource<IReadOnlyList<OllamaModelInfo>> pending = new TaskCompletionSource<IReadOnlyList<OllamaModelInfo>>();
            _ollama.OnGetModels = _ => pending.Task;
            SettingsViewModel vm = new SettingsViewModel(_setting, _tokenProtector, _ollama, _snackbar, _presets);

            await vm.OnNavigatedToAsync();

            Assert.True(vm.IsLoadingModels);
            Assert.False(vm.RefreshModelsCommand.CanExecute(null));

            pending.SetResult(new[] { Model("gemma3:12b") });
            await vm.RefreshModelsCommand.ExecutionTask!;

            Assert.False(vm.IsLoadingModels);
            Assert.True(vm.RefreshModelsCommand.CanExecute(null));
        }

        // ── システムプロンプト（既定のプリセットの本文。仕様 7.3.3） ─────────

        /// <summary>設定ファイルに保存された、既定のプリセットの本文。</summary>
        private string SavedDefaultPrompt
        {
            get
            {
                PresetSettingData data = new Setting<AppConfig>(_settingPath).Data.PresetSetting;
                return data.Presets.Single(p => p.Id == data.DefaultPresetId).Prompt;
            }
        }

        [Fact]
        public async Task SystemPrompt_Changed_SavedToDefaultPreset()
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.SystemPrompt = string.Empty;

            Assert.Equal(string.Empty, SavedDefaultPrompt);
            Assert.Equal(string.Empty, _presets.GetDefaultPreset().Prompt);
        }

        [Fact]
        public async Task SystemPrompt_ShowsDefaultPresetPrompt_ReloadedOnNavigation()
        {
            PromptPreset other = _presets.Add("関西弁", null, "関西弁で答えて");
            SettingsViewModel vm = await CreateAndNavigateAsync();
            Assert.Equal(BotSettingData.DefaultSystemPrompt, vm.SystemPrompt);

            _presets.SetDefault(other.Id);
            await vm.OnNavigatedToAsync();

            Assert.Equal("関西弁で答えて", vm.SystemPrompt);
        }

        [Fact]
        public async Task SystemPrompt_Changed_KeepsPresetNameAndDescription()
        {
            PromptPreset preset = _presets.Add("関西弁", "説明", "関西弁で答えて");
            _presets.SetDefault(preset.Id);
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.SystemPrompt = "標準語で答えて";

            PromptPreset saved = _presets.GetDefaultPreset();
            Assert.Equal(("関西弁", "説明", "標準語で答えて"), (saved.Name, saved.Description, saved.Prompt));
        }

        [Fact]
        public async Task ResetSystemPrompt_UsesCurrentLanguageDefault()
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();
            vm.SystemPrompt = "変更済み";

            LocalizationManager.Instance.CurrentCulture = new CultureInfo("en");
            vm.ResetSystemPromptCommand.Execute(null);

            Assert.Equal("You are a friendly assistant chatting on a Discord server. Answer concisely and clearly.", SavedDefaultPrompt);

            LocalizationManager.Instance.CurrentCulture = new CultureInfo("ja");
            vm.ResetSystemPromptCommand.Execute(null);

            Assert.Equal(BotSettingData.DefaultSystemPrompt, SavedDefaultPrompt);
        }

        // ── 数値の丸め ─────────────────────────────────────────────────────

        [Theory]
        [InlineData(10, 10)]
        [InlineData(0, 1)]
        [InlineData(150, 100)]
        [InlineData(7.6, 8)]
        public async Task HistoryMaxCount_ClampedAndSaved(double input, int expected)
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.HistoryMaxCount = input;

            Assert.Equal(expected, Saved.HistoryMaxCount);
            Assert.Equal(expected, vm.HistoryMaxCount);
        }

        [Theory]
        [InlineData(7, 7)]
        [InlineData(-5, 1)]
        [InlineData(1000, 365)]
        public async Task LogRetentionDays_ClampedAndSaved(double input, int expected)
        {
            SettingsViewModel vm = await CreateAndNavigateAsync();

            vm.LogRetentionDays = input;

            Assert.Equal(expected, Saved.LogRetentionDays);
            Assert.Equal(expected, vm.LogRetentionDays);
        }

        [Theory]
        [InlineData(double.NaN, 1)]
        [InlineData(2.5, 3)]
        [InlineData(2.4, 2)]
        [InlineData(double.PositiveInfinity, 100)]
        public void ClampToInt_Cases(double value, int expected)
        {
            Assert.Equal(expected, SettingsViewModel.ClampToInt(value, 1, 100));
        }
    }
}
