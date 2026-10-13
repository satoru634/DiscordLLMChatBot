using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBot.Views.Pages;
using DiscordLLMChatBotTests.Fakes;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBotTests.Views.Pages
{
    /// <summary>
    /// ログ画面の XAML を実際に読み込み、XAML の誤りがないことと、主なバインドが ViewModel につながっていることを確認する。
    /// 画面は表示しない（描画もしない）。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class LogPageTests : IDisposable
    {
        private readonly FakeBotLogService _log = new FakeBotLogService();
        private readonly CultureInfo _originalCulture;

        public LogPageTests()
        {
            _originalCulture = LocalizationManager.Instance.CurrentCulture;
            LocalizationManager.Instance.CurrentCulture = new CultureInfo("ja");
        }

        public void Dispose()
        {
            LocalizationManager.Instance.CurrentCulture = _originalCulture;
        }

        /// <summary>
        /// WPF の要素の生成に必要な STA スレッドで処理を実行する（最後に Dispatcher を止める）。
        /// </summary>
        private static void RunOnSta(Action action)
        {
            Exception? caught = null;
            Thread thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception ex) { caught = ex; }
                finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (caught is not null)
                ExceptionDispatchInfo.Capture(caught).Throw();
        }

        /// <summary>論理ツリーから指定した型の要素をすべて集める。</summary>
        private static List<T> FindAll<T>(DependencyObject root) where T : DependencyObject
        {
            List<T> found = new List<T>();
            foreach (object child in LogicalTreeHelper.GetChildren(root))
            {
                if (child is DependencyObject element)
                {
                    if (element is T match)
                    {
                        found.Add(match);
                    }

                    found.AddRange(FindAll<T>(element));
                }
            }

            return found;
        }

        private LogViewModel CreateViewModel()
            => new LogViewModel(_log, new FakeSnackbarService(), new FakeTimeProvider(new DateTimeOffset(2026, 10, 13, 12, 0, 0, TimeSpan.FromHours(9))), action => action());

        [Fact]
        public void LogPage_LoadsXamlWithoutError()
        {
            RunOnSta(() =>
            {
                LogPage page = new LogPage(CreateViewModel());

                Assert.NotNull(page.Content);
            });
        }

        [Fact]
        public async Task LogPage_ListAndDates_BoundToViewModel()
        {
            _log.Raise(new DateTimeOffset(2026, 10, 13, 9, 0, 0, TimeSpan.FromHours(9)), BotLogKind.Received, "こんにちは");
            LogViewModel vm = CreateViewModel();
            await vm.OnNavigatedToAsync();

            RunOnSta(() =>
            {
                LogPage page = new LogPage(vm);

                ListBox list = Assert.Single(FindAll<ListBox>(page));
                Assert.Same(vm.Entries, list.ItemsSource);
                Assert.Single(list.Items);

                ComboBox dates = Assert.Single(FindAll<ComboBox>(page));
                Assert.Same(vm.AvailableDates, dates.ItemsSource);
                Assert.Equal("yyyy-MM-dd", dates.ItemStringFormat);
            });
        }

        [Fact]
        public void LogPage_DisablesOuterScrollViewerForVirtualization()
        {
            // WPF-UI の NavigationViewContentPresenter.OnNavigated は、外側のスクロール（IsDynamicScrollViewerEnabled）を
            // ページの ScrollViewer.CanContentScroll と同じ値にする（Wpf.Ui 4.3.0 の IL で確認）。
            // 外側のスクロールを無効にし、一覧（ListBox）自身にスクロールさせて仮想化を効かせるため、false であることを確認する。
            // OnNavigated は実際のページ移動でしか呼ばれないため、ここではページ側の指定だけを確認する
            RunOnSta(() =>
            {
                LogPage page = new LogPage(CreateViewModel());

                Assert.False(ScrollViewer.GetCanContentScroll(page));
                Assert.True(VirtualizingPanel.GetIsVirtualizing(Assert.Single(FindAll<ListBox>(page))));
            });
        }
    }
}
