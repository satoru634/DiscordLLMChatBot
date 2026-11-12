using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBot.Views.Pages;
using DiscordLLMChatBotTests.Fakes;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBotTests.Views.Pages
{
    /// <summary>
    /// 設定画面の XAML を実際に読み込み、XAML の誤りがないことと、主なバインドが ViewModel につながっていることを確認する。
    /// 画面は表示しない（描画もしない）。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class SettingsPageTests : IDisposable
    {
        private readonly string _tempDir;

        public SettingsPageTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        /// <summary>
        /// WPF の要素の生成に必要な STA スレッドで処理を実行する。
        /// </summary>
        private static void RunOnSta(Action action)
        {
            Exception? caught = null;
            Thread thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception ex) { caught = ex; }
                finally
                {
                    // 画面の生成で作られた Dispatcher を止める（残っているとテストの終了が待たされる）
                    System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (caught is not null)
                ExceptionDispatchInfo.Capture(caught).Throw();
        }

        private SettingsViewModel CreateViewModel(Action<BotSettingData>? configure = null)
        {
            Setting<AppConfig> setting = new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json"), onLoad: false);
            configure?.Invoke(setting.Data.BotSetting);
            return new SettingsViewModel(setting, new FakeTokenProtector(), new FakeOllamaClient(), new FakeSnackbarService());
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

        [Fact]
        public void SettingsPage_LoadsXamlWithoutError()
        {
            RunOnSta(() =>
            {

                SettingsPage page = new SettingsPage(CreateViewModel());

                Assert.NotNull(page.Content);
            });
        }

        [Fact]
        public void SettingsPage_NumberBoxes_BoundToSpecificationRange()
        {
            RunOnSta(() =>
            {
                SettingsPage page = new SettingsPage(CreateViewModel());

                List<NumberBox> numberBoxes = FindAll<NumberBox>(page);

                // 会話履歴の保持件数・ツールを呼べる回数（仕様 7.4.1）・ログの保持日数の順
                Assert.Equal(3, numberBoxes.Count);
                Assert.Equal((1d, 100d), (numberBoxes[0].Minimum, numberBoxes[0].Maximum));
                Assert.Equal((1d, 20d), (numberBoxes[1].Minimum, numberBoxes[1].Maximum));
                Assert.Equal((1d, 365d), (numberBoxes[2].Minimum, numberBoxes[2].Maximum));
            });
        }

        [Fact]
        public async Task SettingsPage_ModelComboBox_BoundToModelList()
        {
            SettingsViewModel vm = CreateViewModel(bot => bot.Model = "gemma3:12b");
            await vm.OnNavigatedToAsync();
            await vm.RefreshModelsCommand.ExecutionTask!;

            RunOnSta(() =>
            {
                SettingsPage page = new SettingsPage(vm);

                // 3 つのコンボボックス（テーマ・言語・モデル）のうち、モデルのものに設定済みのモデルが入っている
                ComboBox modelCombo = Assert.Single(FindAll<ComboBox>(page), c => ReferenceEquals(c.ItemsSource, vm.ModelList));
                Assert.Contains("gemma3:12b", modelCombo.Items.Cast<ModelListItem>().Select(m => m.Name));
                Assert.Equal("Name", modelCombo.SelectedValuePath);
                Assert.Equal("gemma3:12b", modelCombo.SelectedValue);
            });
        }

        [Fact]
        public async Task SettingsPage_TokenStatus_VisibilityFollowsViewModel()
        {
            SettingsViewModel vm = CreateViewModel(bot => bot.EncryptedDiscordToken = "復号できない値");
            await vm.OnNavigatedToAsync();

            RunOnSta(() =>
            {
                SettingsPage page = new SettingsPage(vm);

                // 「復号できない」旨のメッセージだけが表示され、「設定済み」「未設定」は表示されない
                List<System.Windows.Controls.TextBlock> visible = FindAll<System.Windows.Controls.TextBlock>(page)
                    .Where(t => t.Visibility == Visibility.Visible)
                    .ToList();
                Assert.Contains(visible, t => t.Text.StartsWith("保存されているトークンを復号できません"));
                Assert.DoesNotContain(visible, t => t.Text == "設定済み" || t.Text == "未設定");
            });
        }
    }
}
