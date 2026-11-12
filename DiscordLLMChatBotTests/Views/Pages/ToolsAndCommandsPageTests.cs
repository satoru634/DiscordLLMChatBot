using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBot.Views.Pages;
using DiscordLLMChatBotTests.Fakes;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBotTests.Views.Pages
{
    /// <summary>
    /// 「ツールとコマンド」画面の XAML を実際に読み込み、XAML の誤りがないことと、主なバインドが ViewModel につながっていることを確認する。
    /// 画面は表示しない（描画もしない）。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class ToolsAndCommandsPageTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly Setting<AppConfig> _config;
        private readonly FakeBotControlService _botControl = new FakeBotControlService();
        private readonly FakeSlashCommandService _commands = new FakeSlashCommandService();
        private readonly CultureInfo _originalCulture;

        public ToolsAndCommandsPageTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _config = new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json"), onLoad: false);
            _commands.Definitions.Add(new SlashCommandDefinition("reset", "説明"));
            _commands.Definitions.Add(new SlashCommandDefinition("model", "説明"));
            _originalCulture = LocalizationManager.Instance.CurrentCulture;
            LocalizationManager.Instance.CurrentCulture = new CultureInfo("ja");
        }

        public void Dispose()
        {
            LocalizationManager.Instance.CurrentCulture = _originalCulture;
            Directory.Delete(_tempDir, recursive: true);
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

        private ToolsAndCommandsPage CreatePage()
        {
            ToolsAndCommandsViewModel vm = new ToolsAndCommandsViewModel(
                _botControl, _commands, new FakeToolService(), new PermissionService(_config), _config, action => action());
            vm.OnNavigatedToAsync();
            return new ToolsAndCommandsPage(vm);
        }

        [Fact]
        public void LoadsXamlWithoutError()
        {
            RunOnSta(() =>
            {
                ToolsAndCommandsPage page = CreatePage();

                Assert.NotNull(page.Content);
            });
        }

        [Fact]
        public void Buttons_BoundToCommands()
        {
            RunOnSta(() =>
            {
                ToolsAndCommandsPage page = CreatePage();

                List<Wpf.Ui.Controls.Button> buttons = FindAll<Wpf.Ui.Controls.Button>(page);

                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.ReloadCommand));
                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.ResetPermissionCommand));
            });
        }

        [Fact]
        public void NotRunning_InfoBarOpen()
        {
            RunOnSta(() =>
            {
                ToolsAndCommandsPage page = CreatePage();

                InfoBar info = Assert.Single(FindAll<InfoBar>(page));
                Assert.True(info.IsOpen);
                Assert.Equal("ボットが稼働していません", info.Title);
            });
        }

        [Fact]
        public void Running_InfoBarClosed()
        {
            _botControl.SetState(BotConnectionState.Running);

            RunOnSta(() =>
            {
                ToolsAndCommandsPage page = CreatePage();

                Assert.False(Assert.Single(FindAll<InfoBar>(page)).IsOpen);
            });
        }

        [Fact]
        public void FeatureList_BoundToFeatures()
        {
            RunOnSta(() =>
            {
                ToolsAndCommandsPage page = CreatePage();

                System.Windows.Controls.ListBox list = Assert.Single(FindAll<System.Windows.Controls.ListBox>(page));
                Assert.Same(page.ViewModel.Features, list.ItemsSource);
                Assert.Equal(2, list.Items.Count);
            });
        }

        [Fact]
        public void RadioButtons_BoundToViewModel()
        {
            RunOnSta(() =>
            {
                ToolsAndCommandsPage page = CreatePage();
                page.ViewModel.SelectedFeature = page.ViewModel.Features.Single(f => f.Name == "model");

                List<System.Windows.Controls.RadioButton> radios = FindAll<System.Windows.Controls.RadioButton>(page);

                Assert.Equal(5, radios.Count);
                System.Windows.Controls.RadioButton administrators = radios.Single(r => (string)r.Content == "サーバーの管理者（Administrator 権限を持つ人）だけ");
                Assert.True(administrators.IsChecked);
                Assert.True(radios.Single(r => (string)r.Content == "すべてのチャンネル").IsChecked);
            });
        }
    }
}
