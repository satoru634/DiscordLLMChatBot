using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBot.Views.Pages;

namespace DiscordLLMChatBotTests.Views.Pages
{
    /// <summary>
    /// 「プリセット」画面の XAML を実際に読み込み、XAML の誤りがないことと、主なバインドが ViewModel につながっていることを確認する。
    /// 画面は表示しない（描画もしない）。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class PresetsPageTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly PresetService _presets;
        private readonly CultureInfo _originalCulture;

        public PresetsPageTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _originalCulture = LocalizationManager.Instance.CurrentCulture;
            LocalizationManager.Instance.CurrentCulture = new CultureInfo("ja");
            Setting<AppConfig> config = new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json"), onLoad: false);
            _presets = new PresetService(config, new ConversationHistoryStore(), () => LocalizationManager.Instance.CurrentCulture);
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

        private PresetsPage CreatePage()
        {
            PresetsViewModel vm = new PresetsViewModel(_presets, (_, _) => Task.FromResult(false), action => action());
            vm.OnNavigatedToAsync();
            return new PresetsPage(vm);
        }

        [Fact]
        public void LoadsXamlWithoutError()
        {
            RunOnSta(() =>
            {
                PresetsPage page = CreatePage();

                Assert.NotNull(page.Content);
            });
        }

        [Fact]
        public void Buttons_BoundToCommands()
        {
            RunOnSta(() =>
            {
                PresetsPage page = CreatePage();

                List<Wpf.Ui.Controls.Button> buttons = FindAll<Wpf.Ui.Controls.Button>(page);

                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.AddCommand));
                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.DuplicateCommand));
                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.SetDefaultCommand));
                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.DeleteCommand));
                Assert.Contains(buttons, b => ReferenceEquals(b.Command, page.ViewModel.InsertDefaultPromptCommand));
            });
        }

        [Fact]
        public void PresetList_BoundAndEditorShowsSelected()
        {
            RunOnSta(() =>
            {
                PresetsPage page = CreatePage();

                System.Windows.Controls.ListBox list = Assert.Single(FindAll<System.Windows.Controls.ListBox>(page));
                Assert.Same(page.ViewModel.Presets, list.ItemsSource);
                Assert.Same(page.ViewModel.SelectedPreset, list.SelectedItem);

                List<string> texts = FindAll<Wpf.Ui.Controls.TextBox>(page).Select(t => t.Text).ToList();
                Assert.Contains("標準", texts);
                Assert.Contains(BotSettingData.DefaultSystemPrompt, texts);
            });
        }
    }
}
