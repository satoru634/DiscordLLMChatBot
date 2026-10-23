using System.Globalization;
using System.Windows.Data;
using DiscordLLMChatBot.ViewModels.Pages;
using Wpf.Ui.Abstractions.Controls;

namespace DiscordLLMChatBot.Views.Pages
{
    /// <summary>「ツールとコマンド」画面。スラッシュコマンドの登録先と、ツール・コマンドの権限を設定する（仕様 7.5.3）。</summary>
    public partial class ToolsAndCommandsPage : INavigableView<ToolsAndCommandsViewModel>
    {
        /// <summary>真偽値を反転するコンバーター（稼働中でないときの案内の表示に使う）。</summary>
        public static readonly IValueConverter InvertBoolean = new InvertBooleanConverter();

        /// <summary>このページに対応する ViewModel。</summary>
        public ToolsAndCommandsViewModel ViewModel { get; }

        /// <summary>DI コンテナから ViewModel を受け取って初期化する。</summary>
        public ToolsAndCommandsPage(ToolsAndCommandsViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;

            InitializeComponent();
        }

        /// <summary>真偽値を反転する。</summary>
        private sealed class InvertBooleanConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
        }
    }
}
