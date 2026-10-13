using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Views.Pages;
using DiscordLLMChatBot.Views.Windows;
using DiscordLLMChatBot.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.ComponentModel;
using System.Globalization;
using Wpf.Ui;
using Wpf.Ui.Appearance;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// Managed host of the application.
    /// </summary>
    public class ApplicationHostService : IHostedService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly Setting<AppConfig> _config;
        private readonly IBotControlService _botControl;

        /// <summary>アプリケーションのメインウィンドウ（<see cref="HandleActivationAsync"/> で生成される）。</summary>
        private INavigationWindow _navigationWindow;

        /// <summary>
        /// DI コンテナからサービスプロバイダー・設定・ボットの制御サービスを受け取って初期化する。
        /// </summary>
        public ApplicationHostService(IServiceProvider serviceProvider, Setting<AppConfig> config, IBotControlService botControl)
        {
            _serviceProvider = serviceProvider;
            _config = config;
            _botControl = botControl;
        }

        /// <summary>
        /// Triggered when the application host is ready to start the service.
        /// </summary>
        /// <param name="cancellationToken">Indicates that the start process has been aborted.</param>
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            ApplyCulture();

            // 表示言語を切り替えたら、ライブラリの例外メッセージの言語も合わせる（仕様 2.8）
            LocalizationManager.Instance.PropertyChanged += OnLocalizationChanged;

            await HandleActivationAsync();

            // ウィンドウを表示してから、古いログの削除と自動起動を行う（仕様 3.3・4.3）
            await _botControl.RunStartupAsync();
        }

        /// <summary>
        /// 表示言語が変わったときに、ボットのライブラリへ新しい言語を渡す。
        /// </summary>
        private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs e)
        {
            _botControl.UpdateCulture(LocalizationManager.Instance.CurrentCulture);
        }

        /// <summary>
        /// 保存済みの Config.Data.Language から表示言語を適用する。
        /// OS ロケールに関わらず、既定値（"ja"）に固定するため起動時に明示的に設定する。
        /// </summary>
        private void ApplyCulture()
        {
            var culture = new CultureInfo(_config.Data.Language);
            LocalizationManager.Instance.CurrentCulture = culture;
        }

        /// <summary>
        /// Triggered when the application host is performing a graceful shutdown.
        /// </summary>
        /// <param name="cancellationToken">Indicates that the shutdown process should no longer be graceful.</param>
        public async Task StopAsync(CancellationToken cancellationToken)
        {
            LocalizationManager.Instance.PropertyChanged -= OnLocalizationChanged;

            // 通常はメインウィンドウを閉じる時点で停止済み（MainWindow.OnClosing）。念のためここでも停止する
            await _botControl.StopAsync();
        }

        /// <summary>
        /// Creates main window during activation.
        /// </summary>
        private async Task HandleActivationAsync()
        {
            if (!Application.Current.Windows.OfType<MainWindow>().Any())
            {
                _navigationWindow = (
                    _serviceProvider.GetService(typeof(INavigationWindow)) as INavigationWindow
                )!;

                // テーマを適用
                ApplicationThemeManager.Apply(_config.Data.WindowSetting.Theme);

                _navigationWindow!.ShowWindow();

                _navigationWindow.Navigate(typeof(Views.Pages.BotControlPage));
            }

            await Task.CompletedTask;
        }
    }
}
