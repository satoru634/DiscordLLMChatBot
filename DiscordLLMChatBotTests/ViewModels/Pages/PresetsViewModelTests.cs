using System.Globalization;
using System.IO;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.ViewModels.Pages;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.ViewModels.Pages
{
    /// <summary>
    /// 「プリセット」画面（仕様 7.3.4）のテスト。文言は表示言語に依存するため、言語を固定して実行する。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class PresetsViewModelTests : IDisposable
    {
        private const ulong Channel = 100;
        private const ulong OtherChannel = 101;

        private readonly string _tempDir;
        private readonly string _settingPath;
        private readonly Setting<AppConfig> _config;
        private readonly ConversationHistoryStore _history = new ConversationHistoryStore();
        private readonly PresetService _presets;
        private readonly List<(string Title, string Message)> _confirmations = new();
        private readonly List<Action> _dispatched = new();
        private bool _confirmResult = true;
        private readonly CultureInfo _originalCulture;

        public PresetsViewModelTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _settingPath = Path.Combine(_tempDir, "setting.json");
            _config = new Setting<AppConfig>(_settingPath, onLoad: false);
            _originalCulture = LocalizationManager.Instance.CurrentCulture;
            LocalizationManager.Instance.CurrentCulture = new CultureInfo("ja");
            _presets = new PresetService(_config, _history, () => LocalizationManager.Instance.CurrentCulture);
        }

        public void Dispose()
        {
            LocalizationManager.Instance.CurrentCulture = _originalCulture;
            Directory.Delete(_tempDir, recursive: true);
        }

        private PresetsViewModel CreateViewModel(bool dispatchImmediately = true)
            => new PresetsViewModel(_presets, (title, message) =>
            {
                _confirmations.Add((title, message));
                return Task.FromResult(_confirmResult);
            }, dispatchImmediately ? action => action() : _dispatched.Add);

        private async Task<PresetsViewModel> CreateAndNavigateAsync()
        {
            PresetsViewModel vm = CreateViewModel();
            await vm.OnNavigatedToAsync();
            return vm;
        }

        private static void Select(PresetsViewModel vm, string name) => vm.SelectedPreset = vm.Presets.Single(p => p.Name == name);

        private PromptPreset SavedPreset(string id)
            => new Setting<AppConfig>(_settingPath).Data.PresetSetting.Presets.Single(p => p.Id == id);

        private void AddHistory(ulong channelId)
            => _history.AddExchange(channelId, new ChatMessage(ChatRole.User, "u"), new ChatMessage(ChatRole.Assistant, "a"), 20);

        // ── 一覧 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task Navigate_ListsPresetsAndSelectsDefault()
        {
            PromptPreset kansai = _presets.Add("関西弁", "関西弁で話す", "関西弁で答えて");
            _presets.Assign(PresetTarget.Channel(Channel), kansai.Id, "サーバー#a");

            PresetsViewModel vm = await CreateAndNavigateAsync();

            Assert.Equal(new[] { "標準", "関西弁" }, vm.Presets.Select(p => p.Name));
            Assert.True(vm.Presets[0].IsDefault);
            Assert.False(vm.Presets[1].IsDefault);
            Assert.Equal("関西弁で話す", vm.Presets[1].Description);
            Assert.True(vm.Presets[1].HasDescription);
            Assert.Equal(1, vm.Presets[1].AssignmentCount);
            Assert.Equal("1 チャンネルで使用中", vm.Presets[1].AssignmentText);
            Assert.False(vm.Presets[0].HasAssignments);
            Assert.Equal("標準", vm.SelectedPreset?.Name);
            Assert.Equal(BotSettingData.DefaultSystemPrompt, vm.EditPrompt);
        }

        [Fact]
        public async Task Navigate_KeepsPreviousSelection()
        {
            _presets.Add("関西弁", null, "関西弁で答えて");
            PresetsViewModel vm = await CreateAndNavigateAsync();
            Select(vm, "関西弁");

            await vm.OnNavigatedToAsync();

            Assert.Equal("関西弁", vm.SelectedPreset?.Name);
            Assert.Equal("関西弁で答えて", vm.EditPrompt);
        }

        [Fact]
        public async Task Select_LoadsEditorWithoutSaving()
        {
            _presets.Add("関西弁", "説明", "関西弁で答えて");
            PresetsViewModel vm = await CreateAndNavigateAsync();
            string beforeJson = File.ReadAllText(_settingPath);

            Select(vm, "関西弁");

            Assert.Equal(("関西弁", "説明", "関西弁で答えて"), (vm.EditName, vm.EditDescription, vm.EditPrompt));
            Assert.Equal(beforeJson, File.ReadAllText(_settingPath));
            Assert.False(vm.HasNameError);
        }

        // ── 編集 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task EditFields_SavedImmediately()
        {
            PresetsViewModel vm = await CreateAndNavigateAsync();
            string id = vm.SelectedPreset!.Id;

            vm.EditName = "標準2";
            vm.EditDescription = "説明";
            vm.EditPrompt = "丁寧に答えて";

            PromptPreset saved = SavedPreset(id);
            Assert.Equal(("標準2", "説明", "丁寧に答えて"), (saved.Name, saved.Description, saved.Prompt));
            Assert.Equal("標準2", vm.SelectedPreset.Name);
            Assert.Equal("説明", vm.SelectedPreset.Description);
        }

        [Fact]
        public async Task InvalidName_ShowsErrorAndKeepsSavedNameButSavesPrompt()
        {
            _presets.Add("関西弁", null, null);
            PresetsViewModel vm = await CreateAndNavigateAsync();
            string id = vm.SelectedPreset!.Id;

            vm.EditName = "関西弁";
            vm.EditPrompt = "新しい本文";

            Assert.True(vm.HasNameError);
            Assert.Equal("「関西弁」という名前のプリセットはすでにあります。", vm.NameError);
            Assert.Equal(("標準", "新しい本文"), (SavedPreset(id).Name, SavedPreset(id).Prompt));
            Assert.Equal("標準", vm.SelectedPreset.Name);

            vm.EditName = "";
            Assert.Equal("プリセットの名前を入力してください。", vm.NameError);

            vm.EditName = "標準に戻す";
            Assert.False(vm.HasNameError);
            Assert.Equal("標準に戻す", SavedPreset(id).Name);
        }

        [Fact]
        public async Task InvalidDescription_ShowsErrorAndKeepsSavedDescription()
        {
            PresetsViewModel vm = await CreateAndNavigateAsync();
            string id = vm.SelectedPreset!.Id;
            vm.EditDescription = "前の説明";

            vm.EditDescription = new string('あ', 101);

            Assert.True(vm.HasDescriptionError);
            Assert.Equal("前の説明", SavedPreset(id).Description);
        }

        [Fact]
        public async Task InsertDefaultPrompt_UsesCurrentLanguage()
        {
            PresetsViewModel vm = await CreateAndNavigateAsync();
            vm.EditPrompt = "変更済み";

            LocalizationManager.Instance.CurrentCulture = new CultureInfo("en");
            vm.InsertDefaultPromptCommand.Execute(null);

            Assert.Equal("You are a friendly assistant chatting on a Discord server. Answer concisely and clearly.", _presets.GetDefaultPreset().Prompt);
        }

        // ── 追加・複製・既定・削除 ─────────────────────────────────────────

        [Fact]
        public async Task Add_CreatesUniqueNewPresetAndSelectsIt()
        {
            PresetsViewModel vm = await CreateAndNavigateAsync();

            vm.AddCommand.Execute(null);
            vm.AddCommand.Execute(null);

            Assert.Equal(new[] { "標準", "新しいプリセット", "新しいプリセット (2)" }, vm.Presets.Select(p => p.Name));
            Assert.Equal("新しいプリセット (2)", vm.SelectedPreset?.Name);
            Assert.Equal(("新しいプリセット (2)", string.Empty, string.Empty), (vm.EditName, vm.EditDescription, vm.EditPrompt));
        }

        [Fact]
        public async Task Duplicate_CopiesSelectedAndSelectsCopy()
        {
            PresetsViewModel vm = await CreateAndNavigateAsync();

            vm.DuplicateCommand.Execute(null);

            Assert.Equal("標準 のコピー", vm.SelectedPreset?.Name);
            Assert.Equal(BotSettingData.DefaultSystemPrompt, vm.EditPrompt);
            Assert.Equal(2, vm.Presets.Count);
        }

        [Fact]
        public async Task SetDefault_UpdatesListAndCommands()
        {
            _presets.Add("関西弁", null, null);
            PresetsViewModel vm = await CreateAndNavigateAsync();
            Assert.False(vm.SetDefaultCommand.CanExecute(null));
            Assert.False(vm.DeleteCommand.CanExecute(null));
            Select(vm, "関西弁");
            Assert.True(vm.SetDefaultCommand.CanExecute(null));

            vm.SetDefaultCommand.Execute(null);

            Assert.Equal("関西弁", _presets.GetDefaultPreset().Name);
            Assert.False(vm.Presets[0].IsDefault);
            Assert.True(vm.Presets[1].IsDefault);
            Assert.False(vm.SetDefaultCommand.CanExecute(null));
            Assert.False(vm.DeleteCommand.CanExecute(null));
        }

        [Fact]
        public async Task Delete_Confirmed_DeletesAndSelectsDefault()
        {
            PromptPreset kansai = _presets.Add("関西弁", null, null);
            _presets.Assign(PresetTarget.Channel(Channel), kansai.Id, "サーバー#a");
            _presets.Assign(PresetTarget.Channel(OtherChannel), kansai.Id, "サーバー#b");
            AddHistory(Channel);
            PresetsViewModel vm = await CreateAndNavigateAsync();
            Select(vm, "関西弁");

            await vm.DeleteCommand.ExecuteAsync(null);

            (string title, string message) = Assert.Single(_confirmations);
            Assert.Equal("プリセットの削除", title);
            Assert.Equal("プリセット「関西弁」を削除しますか？\nこのプリセットを使っている 2 個のチャンネルは既定のプリセットに戻り、会話履歴が消去されます。", message);
            Assert.Null(_presets.FindById(kansai.Id));
            Assert.Equal(new[] { "標準" }, vm.Presets.Select(p => p.Name));
            Assert.Equal("標準", vm.SelectedPreset?.Name);
            Assert.Empty(vm.Assignments);
            Assert.Empty(_history.GetHistory(Channel, 20));
        }

        [Fact]
        public async Task Delete_NotAssigned_ConfirmationWithoutChannelNote()
        {
            _presets.Add("関西弁", null, null);
            PresetsViewModel vm = await CreateAndNavigateAsync();
            Select(vm, "関西弁");

            await vm.DeleteCommand.ExecuteAsync(null);

            Assert.Equal("プリセット「関西弁」を削除しますか？", Assert.Single(_confirmations).Message);
        }

        [Fact]
        public async Task Delete_Cancelled_KeepsPreset()
        {
            PromptPreset kansai = _presets.Add("関西弁", null, null);
            _confirmResult = false;
            PresetsViewModel vm = await CreateAndNavigateAsync();
            Select(vm, "関西弁");

            await vm.DeleteCommand.ExecuteAsync(null);

            Assert.NotNull(_presets.FindById(kansai.Id));
            Assert.Equal("関西弁", vm.SelectedPreset?.Name);
        }

        // ── 割り当て ───────────────────────────────────────────────────────

        [Fact]
        public async Task Assignments_ListedByLocation()
        {
            PromptPreset kansai = _presets.Add("関西弁", null, null);
            _presets.Assign(PresetTarget.Channel(OtherChannel), kansai.Id, "サーバー#b");
            _presets.Assign(PresetTarget.Channel(Channel), _presets.GetDefaultPreset().Id, "サーバー#a");
            _presets.Assign(PresetTarget.Channel(300), kansai.Id, "");

            PresetsViewModel vm = await CreateAndNavigateAsync();

            Assert.False(vm.HasNoAssignments);
            Assert.Equal(
                new[] { ("（場所不明: ID 300）", "関西弁"), ("サーバー#a", "標準"), ("サーバー#b", "関西弁") },
                vm.Assignments.Select(a => (a.Location, a.PresetName)));
        }

        [Fact]
        public async Task NoAssignments_Flag()
        {
            PresetsViewModel vm = await CreateAndNavigateAsync();

            Assert.True(vm.HasNoAssignments);
        }

        [Fact]
        public async Task Unassign_RemovesAndClearsHistory()
        {
            PromptPreset kansai = _presets.Add("関西弁", null, null);
            _presets.Assign(PresetTarget.Channel(Channel), kansai.Id, "サーバー#a");
            AddHistory(Channel);
            PresetsViewModel vm = await CreateAndNavigateAsync();

            vm.UnassignCommand.Execute(vm.Assignments.Single());

            Assert.Empty(_presets.GetAssignments());
            Assert.Empty(vm.Assignments);
            Assert.Equal(0, vm.Presets[1].AssignmentCount);
            Assert.Empty(_history.GetHistory(Channel, 20));
        }

        [Fact]
        public async Task RenamingPreset_UpdatesAssignmentList()
        {
            PromptPreset kansai = _presets.Add("関西弁", null, null);
            _presets.Assign(PresetTarget.Channel(Channel), kansai.Id, "サーバー#a");
            PresetsViewModel vm = await CreateAndNavigateAsync();
            Select(vm, "関西弁");

            vm.EditName = "大阪弁";

            Assert.Equal("大阪弁", vm.Assignments.Single().PresetName);
        }

        // ── ほかの操作による変更（/preset など） ───────────────────────────

        [Fact]
        public async Task ExternalAssignment_RefreshesListOnUiThreadWithoutTouchingEditor()
        {
            PromptPreset kansai = _presets.Add("関西弁", null, null);
            PresetsViewModel vm = CreateViewModel(dispatchImmediately: false);
            await vm.OnNavigatedToAsync();
            vm.EditPrompt = "編集中";
            Assert.Empty(_dispatched);

            _presets.Assign(PresetTarget.Channel(Channel), kansai.Id, "サーバー#a");
            Action refresh = Assert.Single(_dispatched);
            refresh();

            Assert.Single(vm.Assignments);
            Assert.Equal(1, vm.Presets[1].AssignmentCount);
            Assert.Equal("編集中", vm.EditPrompt);
            Assert.Equal("標準", vm.SelectedPreset?.Name);
        }

        [Fact]
        public async Task ExternalDeletionOfSelected_SelectsDefault()
        {
            PromptPreset kansai = _presets.Add("関西弁", null, null);
            PresetsViewModel vm = await CreateAndNavigateAsync();
            Select(vm, "関西弁");

            _presets.Delete(kansai.Id);

            Assert.Equal(new[] { "標準" }, vm.Presets.Select(p => p.Name));
            Assert.Equal("標準", vm.SelectedPreset?.Name);
        }

        [Fact]
        public async Task OwnChanges_DoNotDispatchRefresh()
        {
            PresetsViewModel vm = CreateViewModel(dispatchImmediately: false);
            await vm.OnNavigatedToAsync();

            vm.EditPrompt = "変更";
            vm.AddCommand.Execute(null);

            Assert.Empty(_dispatched);
        }

        [Fact]
        public void Constructor_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new PresetsViewModel(null!, (_, _) => Task.FromResult(true)));
            Assert.Throws<ArgumentNullException>(() => new PresetsViewModel(_presets, null!));
        }
    }
}
