using System.Collections.ObjectModel;
using System.Globalization;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using Wpf.Ui.Abstractions.Controls;

namespace DiscordLLMChatBot.ViewModels.Pages
{
    /// <summary>
    /// 「プリセット」画面の ViewModel（仕様 7.3.4）。
    /// プリセットの一覧・追加・複製・削除・既定の選択、編集（名前・説明・本文）、チャンネルへの割り当ての確認・解除を担当する。
    /// 変更は、その場で <see cref="IPresetService"/> に保存する。
    /// </summary>
    public partial class PresetsViewModel : ObservableObject, INavigationAware
    {
        private readonly IPresetService _presetService;

        /// <summary>確認のダイアログを表示し、「はい」が選ばれたら true を返す関数（引数はタイトルと本文）。</summary>
        private readonly Func<string, string, Task<bool>> _confirm;

        /// <summary>UI スレッドで処理を実行する関数（テストでは同期実行に差し替える）。</summary>
        private readonly Action<Action> _dispatch;

        /// <summary>編集欄に読み込んでいる最中かどうか（その間の変更では保存しない）。</summary>
        private bool _isLoading;

        /// <summary>この画面から変更している最中かどうか（その間の変更の通知では画面を作り直さない）。</summary>
        private bool _isApplying;

        /// <summary>プリセットの一覧。</summary>
        public ObservableCollection<PresetListItem> Presets { get; } = new ObservableCollection<PresetListItem>();

        /// <summary>チャンネルへの割り当ての一覧。</summary>
        public ObservableCollection<PresetAssignmentItem> Assignments { get; } = new ObservableCollection<PresetAssignmentItem>();

        /// <summary>選んでいるプリセット。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelectedPreset), nameof(IsSelectedReadOnly), nameof(IsSelectedEditable))]
        [NotifyCanExecuteChangedFor(nameof(DuplicateCommand), nameof(SetDefaultCommand), nameof(DeleteCommand), nameof(InsertDefaultPromptCommand))]
        private PresetListItem? _selectedPreset;

        /// <summary>編集中の名前。</summary>
        [ObservableProperty]
        private string _editName = string.Empty;

        /// <summary>編集中の説明。</summary>
        [ObservableProperty]
        private string _editDescription = string.Empty;

        /// <summary>編集中の本文。</summary>
        [ObservableProperty]
        private string _editPrompt = string.Empty;

        /// <summary>名前が制限を満たさない理由（満たしていれば null）。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNameError))]
        private string? _nameError;

        /// <summary>説明が制限を満たさない理由（満たしていれば null）。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasDescriptionError))]
        private string? _descriptionError;

        /// <summary>プリセットを選んでいるかどうか。</summary>
        public bool HasSelectedPreset => SelectedPreset != null;

        /// <summary>選んでいるのがプラグインのプリセット（読み取り専用）かどうか（仕様 7.3.5）。</summary>
        public bool IsSelectedReadOnly => SelectedPreset?.IsReadOnly == true;

        /// <summary>選んでいるプリセットを編集できるかどうか（編集欄を読み取り専用にするかどうか）。</summary>
        public bool IsSelectedEditable => SelectedPreset is { IsReadOnly: false };

        /// <summary>名前のエラーを表示するかどうか。</summary>
        public bool HasNameError => NameError != null;

        /// <summary>説明のエラーを表示するかどうか。</summary>
        public bool HasDescriptionError => DescriptionError != null;

        /// <summary>割り当てがないかどうか（その旨を表示する）。</summary>
        public bool HasNoAssignments => Assignments.Count == 0;

        /// <summary>名前の最大文字数（入力欄の上限）。</summary>
        public int MaxNameLength => PromptPreset.MaxNameLength;

        /// <summary>説明の最大文字数（入力欄の上限）。</summary>
        public int MaxDescriptionLength => PromptPreset.MaxDescriptionLength;

        /// <param name="presetService">プリセット</param>
        /// <param name="confirm">確認のダイアログを表示する関数（タイトル・本文を受け取り、「削除」が選ばれたら true を返す）</param>
        /// <param name="dispatch">UI スレッドで処理を実行する関数（null の場合はアプリの Dispatcher を使う）</param>
        public PresetsViewModel(IPresetService presetService, Func<string, string, Task<bool>> confirm, Action<Action>? dispatch = null)
        {
            _presetService = presetService ?? throw new ArgumentNullException(nameof(presetService));
            _confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
            _dispatch = dispatch ?? UiThread.Run;

            // /preset での割り当ての変更など、ほかのスレッドからの変更は UI スレッドに戻してから反映する
            _presetService.PresetsChanged += (_, _) =>
            {
                if (!_isApplying)
                {
                    _dispatch(Refresh);
                }
            };
        }

        /// <summary>画面を表示するたびに読み直す（選んでいたプリセットがなければ、既定のプリセットを選ぶ）。</summary>
        public Task OnNavigatedToAsync()
        {
            Rebuild(SelectedPreset?.Id);
            return Task.CompletedTask;
        }

        /// <summary>ページから離れるときは何もしない（変更は都度保存している）。</summary>
        public Task OnNavigatedFromAsync() => Task.CompletedTask;

        // ── 一覧の操作 ───────────────────────────────────────────────────

        /// <summary>「新しいプリセット」を追加して選ぶ。</summary>
        [RelayCommand]
        private void Add()
        {
            string baseName = LocalizationManager.Instance["Preset_NewName"];
            string name = baseName;
            for (int number = 2; _presetService.ValidateName(name) != null; number++)
            {
                name = $"{baseName} ({number})";
            }

            PromptPreset added = Apply(() => _presetService.Add(name, string.Empty, string.Empty));
            Rebuild(added.Id);
        }

        /// <summary>選んでいるプリセットを複製して選ぶ。</summary>
        [RelayCommand(CanExecute = nameof(HasSelectedPreset))]
        private void Duplicate()
        {
            if (SelectedPreset is not PresetListItem selected)
            {
                return;
            }

            PromptPreset copy = Apply(() => _presetService.Duplicate(selected.Id));
            Rebuild(copy.Id);
        }

        private bool CanChangeSelected() => SelectedPreset is { IsDefault: false, IsReadOnly: false };

        /// <summary>選んでいるプリセットを既定にする。</summary>
        [RelayCommand(CanExecute = nameof(CanChangeSelected))]
        private void SetDefault()
        {
            if (SelectedPreset is not PresetListItem selected)
            {
                return;
            }

            Apply(() => _presetService.SetDefault(selected.Id));
            Refresh();
        }

        /// <summary>確認のうえ、選んでいるプリセットを削除する（既定のプリセットは削除できない）。</summary>
        [RelayCommand(CanExecute = nameof(CanChangeSelected))]
        private async Task DeleteAsync()
        {
            if (SelectedPreset is not PresetListItem selected)
            {
                return;
            }

            string message = string.Format(CultureInfo.CurrentCulture, LocalizationManager.Instance["Presets_DeleteConfirmMessage"], selected.Name);
            if (selected.AssignmentCount > 0)
            {
                message += "\n" + string.Format(
                    CultureInfo.CurrentCulture, LocalizationManager.Instance["Presets_DeleteConfirmAssigned"], selected.AssignmentCount);
            }

            if (!await _confirm(LocalizationManager.Instance["Presets_DeleteConfirmTitle"], message))
            {
                return;
            }

            try
            {
                Apply(() => _presetService.Delete(selected.Id));
            }
            catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
            {
                // 確認している間に、ほかの操作で削除・既定に変更された
            }

            Rebuild(null);
        }

        /// <summary>チャンネルへの割り当てを解除する（そのチャンネルは既定のプリセットに戻り、会話履歴を消去する）。</summary>
        [RelayCommand]
        private void Unassign(PresetAssignmentItem? assignment)
        {
            if (assignment == null)
            {
                return;
            }

            Apply(() => _presetService.Unassign(PresetTarget.Channel(assignment.ChannelId)));
            Refresh();
        }

        // ── 編集 ─────────────────────────────────────────────────────────

        /// <summary>本文を、現在の表示言語の既定のシステムプロンプトにする。</summary>
        [RelayCommand(CanExecute = nameof(IsSelectedEditable))]
        private void InsertDefaultPrompt()
        {
            EditPrompt = LocalizationManager.Instance["BotSetting_DefaultSystemPrompt"];
        }

        partial void OnSelectedPresetChanged(PresetListItem? value)
        {
            if (!_isLoading)
            {
                LoadEditor();
            }
        }

        partial void OnEditNameChanged(string value) => SaveEditor();

        partial void OnEditDescriptionChanged(string value) => SaveEditor();

        partial void OnEditPromptChanged(string value) => SaveEditor();

        /// <summary>
        /// 編集欄の内容を保存する。名前・説明が制限を満たさない間は、その項目だけ最後に保存した値のままにする（本文は常に保存する）。
        /// </summary>
        private void SaveEditor()
        {
            if (_isLoading || SelectedPreset is not PresetListItem selected || selected.IsReadOnly)
            {
                // プラグインのプリセットは変更できない（仕様 7.3.5）
                return;
            }

            NameError = _presetService.ValidateName(EditName, selected.Id);
            DescriptionError = _presetService.ValidateDescription(EditDescription);
            PromptPreset? saved = _presetService.FindById(selected.Id);
            if (saved == null)
            {
                return;
            }

            string name = NameError == null ? EditName : saved.Name;
            string description = DescriptionError == null ? EditDescription : saved.Description;
            PromptPreset updated = Apply(() => _presetService.Update(selected.Id, name, description, EditPrompt));
            selected.Name = updated.Name;
            selected.Description = updated.Description;
            RefreshAssignments();
        }

        /// <summary>選んでいるプリセットを編集欄に読み込む。</summary>
        private void LoadEditor()
        {
            _isLoading = true;
            try
            {
                PromptPreset? preset = SelectedPreset == null ? null : _presetService.FindById(SelectedPreset.Id);
                EditName = preset?.Name ?? string.Empty;
                EditDescription = preset?.Description ?? string.Empty;
                EditPrompt = preset?.Prompt ?? string.Empty;
                NameError = null;
                DescriptionError = null;
            }
            finally
            {
                _isLoading = false;
            }
        }

        // ── 一覧の作り直し ───────────────────────────────────────────────

        /// <summary>
        /// 一覧を作り直し、指定したプリセット（なければ既定のプリセット）を選んで編集欄に読み込む。
        /// </summary>
        private void Rebuild(string? selectId)
        {
            IReadOnlyList<PromptPreset> presets = _presetService.GetPresets();
            string defaultId = _presetService.GetDefaultPreset().Id;
            _isLoading = true;
            try
            {
                Presets.Clear();
                foreach (PromptPreset preset in presets)
                {
                    Presets.Add(new PresetListItem(preset.Id, preset.IsReadOnly));
                }

                UpdateListItems(presets, defaultId);
                SelectedPreset = Presets.FirstOrDefault(p => p.Id == selectId) ?? Presets.FirstOrDefault(p => p.Id == defaultId);
            }
            finally
            {
                _isLoading = false;
            }

            LoadEditor();
            NotifySelectionCommands();
        }

        /// <summary>
        /// ほかの操作による変更を反映する。プリセットの増減があれば一覧を作り直し、なければ表示だけを更新する（編集中の入力欄は変えない）。
        /// </summary>
        private void Refresh()
        {
            IReadOnlyList<PromptPreset> presets = _presetService.GetPresets();
            if (!presets.Select(p => p.Id).SequenceEqual(Presets.Select(p => p.Id)))
            {
                Rebuild(SelectedPreset?.Id);
                return;
            }

            UpdateListItems(presets, _presetService.GetDefaultPreset().Id);
            NotifySelectionCommands();
        }

        /// <summary>一覧の各項目の表示（名前・説明・既定・割り当ての数）と、割り当ての一覧を更新する。</summary>
        private void UpdateListItems(IReadOnlyList<PromptPreset> presets, string defaultId)
        {
            IReadOnlyDictionary<ulong, ChannelPresetAssignment> assignments = _presetService.GetAssignments();
            foreach (PresetListItem item in Presets)
            {
                PromptPreset? preset = presets.FirstOrDefault(p => p.Id == item.Id);
                if (preset == null)
                {
                    continue;
                }

                item.Name = preset.Name;
                item.Description = preset.Description;
                item.IsDefault = preset.Id == defaultId;
                item.AssignmentCount = assignments.Values.Count(a => a.PresetId == preset.Id);
                item.AssignmentText = string.Format(
                    CultureInfo.CurrentCulture, LocalizationManager.Instance["Presets_AssignmentCount"], item.AssignmentCount);
            }

            RefreshAssignments(assignments, presets);
        }

        private void RefreshAssignments()
            => RefreshAssignments(_presetService.GetAssignments(), _presetService.GetPresets());

        /// <summary>割り当ての一覧を、場所の順に作り直す。</summary>
        private void RefreshAssignments(IReadOnlyDictionary<ulong, ChannelPresetAssignment> assignments, IReadOnlyList<PromptPreset> presets)
        {
            Assignments.Clear();
            foreach (KeyValuePair<ulong, ChannelPresetAssignment> assignment in assignments
                .OrderBy(a => a.Value.Location, StringComparer.CurrentCulture)
                .ThenBy(a => a.Key))
            {
                string location = string.IsNullOrEmpty(assignment.Value.Location)
                    ? string.Format(CultureInfo.CurrentCulture, LocalizationManager.Instance["Presets_UnknownLocation"], assignment.Key)
                    : assignment.Value.Location;
                string presetName = presets.FirstOrDefault(p => p.Id == assignment.Value.PresetId)?.Name ?? string.Empty;
                Assignments.Add(new PresetAssignmentItem(assignment.Key, location, presetName));
            }

            OnPropertyChanged(nameof(HasNoAssignments));
        }

        private void NotifySelectionCommands()
        {
            DuplicateCommand.NotifyCanExecuteChanged();
            SetDefaultCommand.NotifyCanExecuteChanged();
            DeleteCommand.NotifyCanExecuteChanged();
            InsertDefaultPromptCommand.NotifyCanExecuteChanged();
        }

        /// <summary>この画面からの変更を行う（変更の通知で画面を作り直さないようにする）。</summary>
        private T Apply<T>(Func<T> action)
        {
            _isApplying = true;
            try
            {
                return action();
            }
            finally
            {
                _isApplying = false;
            }
        }

        private void Apply(Action action) => Apply(() =>
        {
            action();
            return true;
        });
    }
}
