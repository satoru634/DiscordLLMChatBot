using System.Globalization;
using System.Windows.Data;
using DiscordLLMChatBot.ViewModels.Pages;
using Wpf.Ui.Abstractions.Controls;

namespace DiscordLLMChatBot.Views.Pages
{
    /// <summary>「プラグイン」画面。MCP プラグインの一覧・有効化（内容の確認）・設定値の入力を行う（仕様 7.6.3）。</summary>
    public partial class PluginsPage : INavigableView<PluginsViewModel>
    {
        /// <summary>true のときに隠すコンバーター（secret 以外にだけ「既定に戻す」を表示するために使う）。</summary>
        public static readonly IValueConverter InvertBooleanToVisibility = new InvertBooleanToVisibilityConverter();

        /// <summary>このページに対応する ViewModel。</summary>
        public PluginsViewModel ViewModel { get; }

        /// <summary>DI コンテナから ViewModel を受け取って初期化する。</summary>
        public PluginsPage(PluginsViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;

            InitializeComponent();
        }

        /// <summary>true を Collapsed、それ以外を Visible にする。</summary>
        private sealed class InvertBooleanToVisibilityConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
                => value is true ? Visibility.Collapsed : Visibility.Visible;

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
                => throw new NotSupportedException();
        }
    }
}
