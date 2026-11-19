using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Windows;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBot.Views.Pages;
using DiscordLLMChatBotTests.Fakes;
using McpHostLib.Models;

namespace DiscordLLMChatBotTests.Views.Pages
{
    /// <summary>
    /// 「プラグイン」画面の XAML を実際に読み込み、XAML の誤りがないことと、主なバインドが ViewModel につながっていることを確認する。
    /// 画面は表示しない（描画もしない）。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class PluginsPageTests : IDisposable
    {
        private readonly CultureInfo _originalCulture;
        private readonly FakePluginService _service = new FakePluginService();

        public PluginsPageTests()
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

        private PluginsPage CreatePage(bool withPlugin = true)
        {
            if (withPlugin)
            {
                PluginSettingDefinition[] settings =
                {
                    new PluginSettingDefinition("CITY", "都市", PluginSettingType.String, "大阪", "説明", Array.Empty<string>()),
                    new PluginSettingDefinition("KEY", "API キー", PluginSettingType.Secret, null, null, Array.Empty<string>()),
                    new PluginSettingDefinition("DETAIL", "詳細", PluginSettingType.Boolean, "true", null, Array.Empty<string>()),
                    new PluginSettingDefinition("UNIT", "単位", PluginSettingType.Choice, "c", null, new[] { "c", "f" }),
                };
                _service.Discovery = new PluginDiscoveryResult(
                    new[] { new PluginManifest("p", "天気", "1.0.0", "作者", "説明", "node", new[] { "server.js" }, settings, Array.Empty<PluginSlashCommandDefinition>(), @"C:\plugins\p") },
                    new[] { new PluginLoadError(@"C:\plugins\broken", "壊れています") });
            }

            PluginsViewModel vm = new PluginsViewModel(_service, (_, _) => Task.FromResult(false), @"C:\plugins", action => action(), _ => { });
            vm.OnNavigatedToAsync();
            return new PluginsPage(vm);
        }

        [Fact]
        public void LoadsXamlWithoutError()
        {
            RunOnSta(() =>
            {
                Assert.NotNull(CreatePage().Content);
                Assert.NotNull(CreatePage(withPlugin: false).Content);
            });
        }

        [Fact]
        public void Buttons_BoundToCommands()
        {
            RunOnSta(() =>
            {
                PluginsPage page = CreatePage();

                List<Wpf.Ui.Controls.Button> buttons = FindAll<Wpf.Ui.Controls.Button>(page);

                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.ReloadCommand));
                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.OpenFolderCommand));
                Assert.Equal(2, buttons.Count(b => ReferenceEquals(b.Command, page.ViewModel.EnableCommand)));
                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.DisableCommand));
                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.RestartCommand));
            });
        }

        [Fact]
        public void PluginList_BoundAndDetailsShowSelected()
        {
            RunOnSta(() =>
            {
                PluginsPage page = CreatePage();

                System.Windows.Controls.ListBox list = Assert.Single(FindAll<System.Windows.Controls.ListBox>(page));
                Assert.Same(page.ViewModel.Plugins, list.ItemsSource);
                Assert.Same(page.ViewModel.SelectedPlugin, list.SelectedItem);

                List<string> texts = FindAll<System.Windows.Controls.TextBlock>(page).Select(t => t.Text).ToList();
                Assert.Contains("node server.js", texts);
                Assert.Contains(@"C:\plugins\p", texts);

                List<System.Windows.Controls.ItemsControl> itemsControls = FindAll<System.Windows.Controls.ItemsControl>(page);
                Assert.Contains(itemsControls, c => ReferenceEquals(c.ItemsSource, page.ViewModel.Settings));
                Assert.Contains(itemsControls, c => ReferenceEquals(c.ItemsSource, page.ViewModel.LoadErrors));
            });
        }
    }
}
