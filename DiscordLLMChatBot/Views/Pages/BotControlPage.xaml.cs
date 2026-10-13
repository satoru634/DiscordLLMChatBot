using DiscordLLMChatBot.ViewModels.Pages;
using Wpf.Ui.Abstractions.Controls;

namespace DiscordLLMChatBot.Views.Pages
{
    /// <summary>ボット制御画面（ホーム）。ボットの起動・停止と状態の表示を提供する（仕様 3.2）。</summary>
    public partial class BotControlPage : INavigableView<BotControlViewModel>
    {
        /// <summary>このページに対応する ViewModel。</summary>
        public BotControlViewModel ViewModel { get; }

        /// <summary>DI コンテナから ViewModel を受け取って初期化する。</summary>
        public BotControlPage(BotControlViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;

            InitializeComponent();
        }
    }
}
