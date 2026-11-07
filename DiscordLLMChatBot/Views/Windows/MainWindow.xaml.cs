using System.ComponentModel;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.ViewModels.Windows;
using Wpf.Ui;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBot.Views.Windows
{
    /// <summary>
    /// アプリケーションのメインウィンドウ。
    /// <see cref="INavigationWindow"/> を実装し、ナビゲーションの起点となる。
    /// </summary>
    public partial class MainWindow : INavigationWindow
    {
        /// <summary>このウィンドウに対応する ViewModel。</summary>
        public MainWindowViewModel ViewModel { get; }

        /// <summary>ボットの制御サービス（ウィンドウを閉じる前にボットを停止するため）。</summary>
        private readonly IBotControlService _botControl;

        /// <summary>ボットの停止を終え、ウィンドウを閉じてよい状態かどうか。</summary>
        private bool _isReadyToClose;

        /// <summary>
        /// DI コンテナから依存サービスを受け取って初期化する。
        /// OS のテーマ変更を自動検知するために <see cref="SystemThemeWatcher"/> を登録する。
        /// </summary>
        public MainWindow(
            MainWindowViewModel viewModel,
            INavigationViewPageProvider navigationViewPageProvider,
            INavigationService navigationService,
            ISnackbarService snackbarService,
            IContentDialogService contentDialogService,
            IBotControlService botControl
        )
        {
            ViewModel = viewModel;
            _botControl = botControl;
            DataContext = this;

            // OS のテーマ変更（ライト/ダーク切り替え）を自動追従する
            SystemThemeWatcher.Watch(this);

            InitializeComponent();
            SetPageService(navigationViewPageProvider);

            navigationService.SetNavigationControl(RootNavigation);

            // スナックバー通知サービスにスナックバープレゼンターを設定する
            snackbarService.SetSnackbarPresenter(SnackbarPresenter);

            // ダイアログの表示先を設定する（プリセットの削除の確認など）
            contentDialogService.SetDialogHost(RootContentDialog);
        }

        #region INavigationWindow methods

        /// <summary>ナビゲーションビューコントロールを返す。</summary>
        public INavigationView GetNavigation() => RootNavigation;

        /// <summary>指定したページ型へ遷移する。</summary>
        public bool Navigate(Type pageType) => RootNavigation.Navigate(pageType);

        /// <summary>ページプロバイダーサービスをナビゲーションビューに設定する。</summary>
        public void SetPageService(INavigationViewPageProvider navigationViewPageProvider) => RootNavigation.SetPageProviderService(navigationViewPageProvider);

        /// <summary>ウィンドウを表示する。</summary>
        public void ShowWindow() => Show();

        /// <summary>ウィンドウを閉じる。</summary>
        public void CloseWindow() => Close();

        #endregion INavigationWindow methods

        /// <summary>
        /// ウィンドウを閉じる前に呼び出される。ボットが動いている場合は、いったん閉じるのを取りやめ、
        /// ボットを停止してから閉じ直す（仕様 3.2）。
        /// アプリの終了処理（App.OnExit）は非同期処理の完了を待たないため、停止はここで確実に済ませる。
        /// </summary>
        protected override async void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (e.Cancel || _isReadyToClose || !_botControl.IsStopRequiredBeforeExit)
            {
                return;
            }

            e.Cancel = true;
            try
            {
                await _botControl.StopAsync();
            }
            catch (Exception)
            {
                // 停止に失敗しても、アプリの終了は妨げない
            }

            _isReadyToClose = true;
            Close();
        }

        /// <summary>
        /// ウィンドウが閉じた後に呼び出される。アプリケーション全体を終了する。
        /// </summary>
        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);

            // このウィンドウが唯一のメインウィンドウのため、閉じたらアプリを終了する
            Application.Current.Shutdown();
        }

        /// <summary>
        /// <see cref="INavigationWindow"/> の明示的実装。<see cref="GetNavigation"/>（公開メンバー）と
        /// シグネチャが重複するため、こちらは未使用のプレースホルダーとして未実装のままにしている。
        /// </summary>
        INavigationView INavigationWindow.GetNavigation()
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// <see cref="INavigationWindow"/> のインターフェースメンバーだが、本アプリでは
        /// サービスプロバイダーをコンストラクター注入で受け取るため未使用・未実装。
        /// </summary>
        public void SetServiceProvider(IServiceProvider serviceProvider)
        {
            throw new NotImplementedException();
        }
    }
}
