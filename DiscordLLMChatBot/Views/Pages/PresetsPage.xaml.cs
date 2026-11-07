using DiscordLLMChatBot.ViewModels.Pages;
using Wpf.Ui.Abstractions.Controls;

namespace DiscordLLMChatBot.Views.Pages
{
    /// <summary>「プリセット」画面。システムプロンプトのプリセットの管理と、チャンネルへの割り当ての確認・解除を行う（仕様 7.3.4）。</summary>
    public partial class PresetsPage : INavigableView<PresetsViewModel>
    {
        /// <summary>このページに対応する ViewModel。</summary>
        public PresetsViewModel ViewModel { get; }

        /// <summary>DI コンテナから ViewModel を受け取って初期化する。</summary>
        public PresetsPage(PresetsViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;

            InitializeComponent();
        }
    }
}
