using System.Collections.ObjectModel;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using Wpf.Ui;
using Wpf.Ui.Abstractions.Controls;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBot.ViewModels.Pages
{
    /// <summary>
    /// ログ画面の ViewModel（仕様 4.4）。日付の選択、選択した日付のログの一覧（新しい順）、今日のログの自動追加を担当する。
    /// </summary>
    public partial class LogViewModel : ObservableObject, INavigationAware
    {
        private readonly IBotLogService _logService;
        private readonly ISnackbarService _snackbarService;
        private readonly TimeProvider _timeProvider;

        /// <summary>UI スレッドで処理を実行する関数（テストでは同期実行に差し替える）。</summary>
        private readonly Action<Action> _dispatch;

        /// <summary>日付の選択肢を作り直している最中かどうか（その間の選択の変化では読み込まない）。</summary>
        private bool _isUpdatingDates;

        /// <summary>読み込み中に新しいログが記録されたかどうか（読み込み後に読み直すため）。</summary>
        private bool _reloadRequested;

        /// <summary>読み込みの通し番号。最新の読み込みだけが一覧と読み込み中の表示を更新する。</summary>
        private int _loadVersion;

        /// <summary>日付の選択肢（新しい順。今日は常に含める）。</summary>
        public ObservableCollection<DateOnly> AvailableDates { get; } = new ObservableCollection<DateOnly>();

        /// <summary>選択中の日付のログ（新しい順）。</summary>
        public ObservableCollection<BotLogEntry> Entries { get; } = new ObservableCollection<BotLogEntry>();

        /// <summary>選択中の日付。</summary>
        [ObservableProperty]
        private DateOnly? _selectedDate;

        /// <summary>ログを読み込み中かどうか。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        [NotifyCanExecuteChangedFor(nameof(ReloadCommand))]
        private bool _isLoading;

        /// <summary>表示するログがない（「この日のログはありません」を表示する）かどうか。</summary>
        public bool IsEmpty => !IsLoading && Entries.Count == 0;

        /// <summary>
        /// DI コンテナから依存サービスを受け取って初期化する。
        /// </summary>
        /// <param name="logService">ログ</param>
        /// <param name="snackbarService">スナックバー通知サービス</param>
        /// <param name="timeProvider">時刻の取得元（null の場合はシステム時刻。今日の日付の判定に使う）</param>
        /// <param name="dispatch">UI スレッドで処理を実行する関数（null の場合はアプリの Dispatcher を使う）</param>
        public LogViewModel(
            IBotLogService logService,
            ISnackbarService snackbarService,
            TimeProvider? timeProvider = null,
            Action<Action>? dispatch = null)
        {
            _logService = logService;
            _snackbarService = snackbarService;
            _timeProvider = timeProvider ?? TimeProvider.System;
            _dispatch = dispatch ?? UiThread.Run;

            Entries.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));

            // ログは記録したスレッドから通知されるため、UI スレッドに戻して一覧に追加する（仕様 4.4）
            _logService.EntryWritten += (_, entry) => _dispatch(() => OnEntryWritten(entry));
        }

        /// <summary>今日の日付（ローカル時刻）。</summary>
        private DateOnly Today => DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);

        /// <summary>
        /// ページへナビゲートされたときに呼び出される。日付の選択肢とログを読み直す（仕様 4.4）。
        /// </summary>
        public Task OnNavigatedToAsync() => ReloadAsync();

        /// <summary>ページから離れるときに呼び出される。</summary>
        public Task OnNavigatedFromAsync() => Task.CompletedTask;

        /// <summary>読み直せるかどうか（読み込み中でないとき）。</summary>
        private bool CanReload() => !IsLoading;

        /// <summary>
        /// 日付の選択肢と、選択中の日付のログを読み直す（「再読み込み」ボタン）。
        /// 選択中の日付が選択肢から消えた場合は、今日を選ぶ。
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanReload))]
        private async Task ReloadAsync()
        {
            UpdateAvailableDates();
            await LoadEntriesAsync();
        }

        /// <summary>
        /// 日付の選択肢を作り直す。ログファイルがある日付に、今日を加える（仕様 4.4）。
        /// </summary>
        private void UpdateAvailableDates()
        {
            DateOnly today = Today;
            DateOnly? selected = SelectedDate;
            List<DateOnly> dates = _logService.GetAvailableDates().ToList();
            if (!dates.Contains(today))
            {
                dates.Add(today);
            }

            _isUpdatingDates = true;
            try
            {
                AvailableDates.Clear();
                foreach (DateOnly date in dates.OrderByDescending(d => d))
                {
                    AvailableDates.Add(date);
                }

                SelectedDate = selected.HasValue && AvailableDates.Contains(selected.Value) ? selected : today;
            }
            finally
            {
                _isUpdatingDates = false;
            }
        }

        /// <summary>日付が選択されたとき、その日のログを読み込む（選択肢の作り直し中の変化は無視する）。</summary>
        partial void OnSelectedDateChanged(DateOnly? value)
        {
            if (_isUpdatingDates || value == null)
                return;

            _ = LoadEntriesAsync();
        }

        /// <summary>
        /// 選択中の日付のログを読み込み、新しい順に並べて表示する。
        /// 読み込み中に新しいログが記録された場合は、取りこぼしや重複を防ぐため、読み込み後にもう一度読み直す。
        /// </summary>
        private async Task LoadEntriesAsync()
        {
            if (SelectedDate is not DateOnly date)
            {
                return;
            }

            int version = ++_loadVersion;
            IsLoading = true;
            try
            {
                do
                {
                    _reloadRequested = false;
                    IReadOnlyList<BotLogEntry> entries = await _logService.ReadAsync(date);

                    // 読み込み中に別の日付が選ばれた（新しい読み込みが始まった）場合は、そちらに任せる
                    if (version != _loadVersion)
                    {
                        return;
                    }

                    Entries.Clear();
                    for (int i = entries.Count - 1; i >= 0; i--)
                    {
                        Entries.Add(entries[i]);
                    }
                }
                while (_reloadRequested);
            }
            catch (Exception ex) when (version == _loadVersion)
            {
                _snackbarService.Show(
                    LocalizationManager.Instance["LogPage_LoadFailed"],
                    ex.Message,
                    ControlAppearance.Danger,
                    null,
                    _snackbarService.DefaultTimeOut);
            }
            catch (Exception)
            {
                // 古い読み込みの失敗は通知しない（新しい読み込みの結果を表示する）
            }
            finally
            {
                if (version == _loadVersion)
                {
                    IsLoading = false;
                }
            }
        }

        /// <summary>
        /// 新しく記録されたログを、表示中の日付のものであれば一覧の先頭に追加する（UI スレッドで呼ぶ。仕様 4.4）。
        /// 日付の選択肢にない日付（日付が変わった直後など）であれば、選択肢に加える。
        /// </summary>
        private void OnEntryWritten(BotLogEntry entry)
        {
            DateOnly date = DateOnly.FromDateTime(entry.Timestamp.DateTime);
            if (!AvailableDates.Contains(date))
            {
                int index = 0;
                while (index < AvailableDates.Count && AvailableDates[index] > date)
                {
                    index++;
                }

                AvailableDates.Insert(index, date);
            }

            if (SelectedDate != date)
            {
                return;
            }

            if (IsLoading)
            {
                _reloadRequested = true;
                return;
            }

            Entries.Insert(0, entry);
        }
    }
}
