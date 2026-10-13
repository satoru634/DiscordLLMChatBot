using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Windows;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBot.Views.Pages;
using DiscordLLMChatBotTests.Fakes;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBotTests.Views.Pages
{
    /// <summary>
    /// ボット制御画面の XAML を実際に読み込み、XAML の誤りがないことと、主なバインドが ViewModel につながっていることを確認する。
    /// 画面は表示しない（描画もしない）。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class BotControlPageTests : IDisposable
    {
        private readonly FakeBotControlService _botControl = new FakeBotControlService();
        private readonly CultureInfo _originalCulture;

        public BotControlPageTests()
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

        private BotControlPage CreatePage()
            => new BotControlPage(new BotControlViewModel(_botControl, new FakeSnackbarService(), action => action()));

        [Fact]
        public void BotControlPage_LoadsXamlWithoutError()
        {
            RunOnSta(() =>
            {
                BotControlPage page = CreatePage();

                Assert.NotNull(page.Content);
            });
        }

        [Fact]
        public void BotControlPage_Buttons_BoundToCommands()
        {
            RunOnSta(() =>
            {
                BotControlPage page = CreatePage();

                List<Wpf.Ui.Controls.Button> buttons = FindAll<Wpf.Ui.Controls.Button>(page);

                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.StartCommand));
                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.StopCommand));
            });
        }

        [Fact]
        public void BotControlPage_StateText_Shown()
        {
            _botControl.SetState(BotConnectionState.Running);
            _botControl.BotUserName = "MyBot";

            RunOnSta(() =>
            {
                BotControlPage page = CreatePage();

                List<string> texts = FindAll<System.Windows.Controls.TextBlock>(page).Select(t => t.Text).ToList();
                Assert.Contains("稼働中", texts);
                Assert.Contains("MyBot", texts);
            });
        }

        [Fact]
        public void BotControlPage_MissingSettings_InfoBarOpen()
        {
            _botControl.Missing = MissingBotSettings.Token;

            RunOnSta(() =>
            {
                BotControlPage page = CreatePage();

                List<InfoBar> infoBars = FindAll<InfoBar>(page);
                InfoBar warning = Assert.Single(infoBars, i => i.Severity == InfoBarSeverity.Warning);
                Assert.True(warning.IsOpen);
                Assert.Equal("ボットを起動するには、設定画面で次の項目を設定してください: Discord トークン", warning.Message);
                Assert.False(Assert.Single(infoBars, i => i.Severity == InfoBarSeverity.Error).IsOpen);
            });
        }
    }
}
