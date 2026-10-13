using DiscordLLMChatBot.ViewModels.Pages;
using Wpf.Ui.Abstractions.Controls;

namespace DiscordLLMChatBot.Views.Pages
{
    /// <summary>ログ画面。日付ごとのログを新しい順に表示し、今日のログは自動で追加する（仕様 4.4）。</summary>
    public partial class LogPage : INavigableView<LogViewModel>
    {
        /// <summary>このページに対応する ViewModel。</summary>
        public LogViewModel ViewModel { get; }

        /// <summary>DI コンテナから ViewModel を受け取って初期化する。</summary>
        public LogPage(LogViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;

            InitializeComponent();
        }
    }
}
