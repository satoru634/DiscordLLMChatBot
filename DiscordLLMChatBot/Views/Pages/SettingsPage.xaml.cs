using DiscordLLMChatBot.ViewModels.Pages;
using Wpf.Ui.Abstractions.Controls;

namespace DiscordLLMChatBot.Views.Pages
{
    /// <summary>設定ページ。テーマ・言語の切り替えと、ボット関連の設定（仕様 3.4・3.6）を提供する。</summary>
    public partial class SettingsPage : INavigableView<SettingsViewModel>
    {
        /// <summary>このページに対応する ViewModel。</summary>
        public SettingsViewModel ViewModel { get; }

        /// <summary>DI コンテナから ViewModel を受け取って初期化する。</summary>
        public SettingsPage(SettingsViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;

            InitializeComponent();
        }
    }
}
