using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBotTests.Fakes;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBotTests.ViewModels.Pages
{
    /// <summary>
    /// ログ画面の ViewModel のテスト（仕様 4.4）。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class LogViewModelTests
    {
        private static readonly TimeSpan Jst = TimeSpan.FromHours(9);
        private static readonly DateOnly Today = new DateOnly(2026, 10, 13);
        private static readonly DateOnly Yesterday = new DateOnly(2026, 10, 12);

        private readonly FakeBotLogService _log = new FakeBotLogService();
        private readonly FakeSnackbarService _snackbar = new FakeSnackbarService();
        private readonly FakeTimeProvider _time = new FakeTimeProvider(new DateTimeOffset(2026, 10, 13, 12, 0, 0, Jst));

        /// <summary>UI スレッドへの切り替えをせず、その場で実行する ViewModel を作る。</summary>
        private LogViewModel CreateViewModel() => new LogViewModel(_log, _snackbar, _time, action => action());

        private static DateTimeOffset At(DateOnly date, int hour, int minute = 0)
            => new DateTimeOffset(date.Year, date.Month, date.Day, hour, minute, 0, Jst);

        // ── 日付の選択肢 ───────────────────────────────────────────────────

        [Fact]
        public async Task OnNavigatedToAsync_DatesNewestFirstAndTodaySelected()
        {
            _log.AvailableDates = new List<DateOnly> { new DateOnly(2026, 10, 1), Today, Yesterday };
            LogViewModel vm = CreateViewModel();

            await vm.OnNavigatedToAsync();

            Assert.Equal(new[] { Today, Yesterday, new DateOnly(2026, 10, 1) }, vm.AvailableDates);
            Assert.Equal(Today, vm.SelectedDate);
        }

        [Fact]
        public async Task OnNavigatedToAsync_NoLogToday_TodayStillIncluded()
        {
            // 今日のログファイルがまだなくても、今日を選択肢に含めて選ぶ（仕様 4.4）
            _log.AvailableDates = new List<DateOnly> { Yesterday };
            LogViewModel vm = CreateViewModel();

            await vm.OnNavigatedToAsync();

            Assert.Equal(new[] { Today, Yesterday }, vm.AvailableDates);
            Assert.Equal(Today, vm.SelectedDate);
        }

        [Fact]
        public async Task OnNavigatedToAsync_KeepsSelectedDateIfStillAvailable()
        {
            _log.AvailableDates = new List<DateOnly> { Today, Yesterday };
            LogViewModel vm = CreateViewModel();
            await vm.OnNavigatedToAsync();
            vm.SelectedDate = Yesterday;

            await vm.OnNavigatedToAsync();

            Assert.Equal(Yesterday, vm.SelectedDate);
        }

        [Fact]
        public async Task Reload_SelectedDateDeleted_SelectsToday()
        {
            _log.AvailableDates = new List<DateOnly> { Today, Yesterday };
            LogViewModel vm = CreateViewModel();
            await vm.OnNavigatedToAsync();
            vm.SelectedDate = Yesterday;
            _log.AvailableDates = new List<DateOnly> { Today };

            await vm.ReloadCommand.ExecuteAsync(null);

            Assert.Equal(Today, vm.SelectedDate);
        }

        // ── 一覧 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task Entries_NewestFirst()
        {
            _log.Raise(At(Today, 9), BotLogKind.Received, "1 件目");
            _log.Raise(At(Today, 10), BotLogKind.Response, "2 件目");
            _log.Raise(At(Today, 11), BotLogKind.System, "3 件目");
            LogViewModel vm = CreateViewModel();

            await vm.OnNavigatedToAsync();

            Assert.Equal(new[] { "3 件目", "2 件目", "1 件目" }, vm.Entries.Select(e => e.Message));
            Assert.False(vm.IsEmpty);
        }

        [Fact]
        public async Task SelectingAnotherDate_LoadsThatDate()
        {
            _log.AvailableDates = new List<DateOnly> { Today, Yesterday };
            _log.Raise(At(Today, 9), BotLogKind.Received, "今日");
            _log.Raise(At(Yesterday, 9), BotLogKind.Received, "昨日");
            LogViewModel vm = CreateViewModel();
            await vm.OnNavigatedToAsync();

            vm.SelectedDate = Yesterday;
            await WaitUntilAsync(() => !vm.IsLoading && vm.Entries.Count == 1 && vm.Entries[0].Message == "昨日");

            Assert.Equal(new[] { "昨日" }, vm.Entries.Select(e => e.Message));
        }

        [Fact]
        public async Task NoEntries_IsEmpty()
        {
            LogViewModel vm = CreateViewModel();

            await vm.OnNavigatedToAsync();

            Assert.Empty(vm.Entries);
            Assert.True(vm.IsEmpty);
        }

        [Fact]
        public async Task ReadFails_ShowsSnackbar()
        {
            _log.OnRead = _ => Task.FromException<IReadOnlyList<BotLogEntry>>(new System.IO.IOException("ファイルを開けません"));
            LogViewModel vm = CreateViewModel();

            await vm.OnNavigatedToAsync();

            var call = Assert.Single(_snackbar.Calls);
            Assert.Equal("ファイルを開けません", call.Message);
            Assert.Equal(ControlAppearance.Danger, call.Appearance);
            Assert.False(vm.IsLoading);
        }

        // ── 自動追加（仕様 4.4） ─────────────────────────────────────────────

        [Fact]
        public async Task EntryWritten_Today_AddedToTop()
        {
            _log.Raise(At(Today, 9), BotLogKind.Received, "既存");
            LogViewModel vm = CreateViewModel();
            await vm.OnNavigatedToAsync();

            _log.Raise(At(Today, 12), BotLogKind.Response, "新しいログ");

            Assert.Equal(new[] { "新しいログ", "既存" }, vm.Entries.Select(e => e.Message));
        }

        [Fact]
        public async Task EntryWritten_WhileViewingAnotherDate_NotAdded()
        {
            _log.AvailableDates = new List<DateOnly> { Today, Yesterday };
            LogViewModel vm = CreateViewModel();
            await vm.OnNavigatedToAsync();
            vm.SelectedDate = Yesterday;
            await WaitUntilAsync(() => !vm.IsLoading);

            _log.Raise(At(Today, 12), BotLogKind.Response, "今日のログ");

            Assert.Empty(vm.Entries);
        }

        [Fact]
        public async Task EntryWritten_NewDate_AddedToAvailableDates()
        {
            // 日付が変わった直後のログで、選択肢に新しい日付が加わる
            LogViewModel vm = CreateViewModel();
            await vm.OnNavigatedToAsync();

            _log.Raise(At(new DateOnly(2026, 10, 14), 0, 1), BotLogKind.System, "翌日");

            Assert.Equal(new[] { new DateOnly(2026, 10, 14), Today }, vm.AvailableDates);
            Assert.Equal(Today, vm.SelectedDate);
        }

        [Fact]
        public async Task EntryWritten_WhileLoading_ReloadedWithoutDuplicates()
        {
            // 読み込み中に記録されたログは、読み込み後に読み直して反映する（重複・取りこぼしを防ぐ）
            _log.Raise(At(Today, 9), BotLogKind.Received, "既存");
            TaskCompletionSource<IReadOnlyList<BotLogEntry>> firstRead = new TaskCompletionSource<IReadOnlyList<BotLogEntry>>();
            int reads = 0;
            _log.OnRead = date =>
            {
                if (Interlocked.Increment(ref reads) == 1)
                {
                    return firstRead.Task;
                }

                return Task.FromResult<IReadOnlyList<BotLogEntry>>(
                    _log.Entries.Where(e => DateOnly.FromDateTime(e.Timestamp.DateTime) == date).ToArray());
            };
            LogViewModel vm = CreateViewModel();

            Task navigating = vm.OnNavigatedToAsync();
            _log.Raise(At(Today, 12), BotLogKind.Response, "読み込み中に記録");
            firstRead.SetResult(_log.Entries.Take(1).ToArray());
            await navigating;

            Assert.Equal(new[] { "読み込み中に記録", "既存" }, vm.Entries.Select(e => e.Message));
            Assert.Equal(2, reads);
        }

        [Fact]
        public async Task EntryWritten_IsAppliedThroughDispatch()
        {
            List<Action> queued = new List<Action>();
            LogViewModel vm = new LogViewModel(_log, _snackbar, _time, queued.Add);
            await vm.OnNavigatedToAsync();

            _log.Raise(At(Today, 12), BotLogKind.System, "通知");

            // UI スレッドで実行されるまでは一覧に入らない
            Assert.Empty(vm.Entries);

            foreach (Action action in queued.ToArray())
            {
                action();
            }

            Assert.Single(vm.Entries);
        }

        // ── 再読み込み ─────────────────────────────────────────────────────

        [Fact]
        public async Task Reload_WhileLoading_CannotExecute()
        {
            TaskCompletionSource<IReadOnlyList<BotLogEntry>> pending = new TaskCompletionSource<IReadOnlyList<BotLogEntry>>();
            _log.OnRead = _ => pending.Task;
            LogViewModel vm = CreateViewModel();

            Task navigating = vm.OnNavigatedToAsync();

            Assert.True(vm.IsLoading);
            Assert.False(vm.ReloadCommand.CanExecute(null));
            Assert.False(vm.IsEmpty);

            pending.SetResult(Array.Empty<BotLogEntry>());
            await navigating;

            Assert.True(vm.ReloadCommand.CanExecute(null));
        }

        [Fact]
        public async Task SwitchingDateDuringLoad_OnlyLatestResultShown()
        {
            _log.AvailableDates = new List<DateOnly> { Today, Yesterday };
            TaskCompletionSource<IReadOnlyList<BotLogEntry>> todayRead = new TaskCompletionSource<IReadOnlyList<BotLogEntry>>();
            _log.OnRead = date => date == Today
                ? todayRead.Task
                : Task.FromResult<IReadOnlyList<BotLogEntry>>(new[] { new BotLogEntry(At(Yesterday, 9), BotLogKind.System, "昨日") });
            LogViewModel vm = CreateViewModel();

            Task navigating = vm.OnNavigatedToAsync();
            vm.SelectedDate = Yesterday;
            await WaitUntilAsync(() => vm.Entries.Count == 1);

            // 遅れて完了した今日の読み込み結果では上書きしない
            todayRead.SetResult(new[] { new BotLogEntry(At(Today, 9), BotLogKind.System, "今日") });
            await navigating;

            Assert.Equal(new[] { "昨日" }, vm.Entries.Select(e => e.Message));
            Assert.False(vm.IsLoading);
        }

        /// <summary>条件が満たされるまで待つ（上限 5 秒）。</summary>
        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            DateTime limit = DateTime.UtcNow.AddSeconds(5);
            while (!condition())
            {
                Assert.True(DateTime.UtcNow < limit, "条件が満たされませんでした");
                await Task.Delay(10, TestContext.Current.CancellationToken);
            }
        }
    }
}
