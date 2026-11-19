using DiscordBotLib.Services;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.Services.Commands;
using DiscordLLMChatBot.Services.Tools;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBot.ViewModels.Windows;
using DiscordLLMChatBot.Views.Pages;
using DiscordLLMChatBot.Views.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.IO;
using System.Reflection;
using System.Windows.Threading;
using Wpf.Ui;
using Wpf.Ui.DependencyInjection;
using Wpf.Ui.Extensions;
using DiscordLLMChatBot.Common;
using McpHostLib.Services;
using OllamaLib.Services;

namespace DiscordLLMChatBot
{
    /// <summary>
    /// アプリケーションのエントリポイント。
    /// .NET Generic Host を用いて DI コンテナを構築し、ホストのライフサイクルを管理する。
    /// </summary>
    public partial class App
    {
        // .NET Generic Host: DI・設定・ログ・ライフサイクル管理を一元提供する仕組み
        // https://docs.microsoft.com/dotnet/core/extensions/generic-host
        // https://docs.microsoft.com/dotnet/core/extensions/dependency-injection
        // https://docs.microsoft.com/dotnet/core/extensions/configuration
        // https://docs.microsoft.com/dotnet/core/extensions/logging
        private static readonly IHost _host = Host
            .CreateDefaultBuilder()
            .ConfigureAppConfiguration(c => { c.SetBasePath(Path.GetDirectoryName(AppContext.BaseDirectory)); })
            .ConfigureServices((context, services) =>
            {
                // 設定ファイルを実行ファイルのあるフォルダー直下の JSON に永続化するシングルトン
                // （起動時の作業フォルダーには左右されない。AppPaths を参照）
                var setting = new Setting<AppConfig>(AppPaths.SettingFilePath);
                services.AddNavigationViewPageProvider();

                // アプリ起動時にメインウィンドウを表示するホステッドサービス
                services.AddHostedService<ApplicationHostService>();

                services.AddSingleton(setting);

                // ボットのログ（実行ファイルのあるフォルダー直下の logs/ に日付ごとの JSON Lines で保存。仕様 4.2）
                services.AddSingleton<IBotLogService>(new BotLogService(AppPaths.LogDirectory));

                // チャンネル単位の会話履歴（メモリ上のみ。仕様 2.3）
                services.AddSingleton<IConversationHistoryStore, ConversationHistoryStore>();

                // Discord ボットトークンの暗号化・復号（DPAPI。仕様 3.5）
                services.AddSingleton<ITokenProtector, TokenProtector>();

                // MCP プラグイン（仕様 7.6）。プラグインの起動・停止は McpHostLib の PluginHost が行い、
                // ツール・コマンド・プロンプトの取り込みと状態の変化のログへの記録は PluginService が行う
                services.AddSingleton<IPluginHost>(_ => new PluginHost());
                services.AddSingleton<IPluginService>(sp => new PluginService(
                    sp.GetRequiredService<IPluginHost>(),
                    culture => PluginManifestLoader.LoadAll(AppPaths.PluginDirectory, culture),
                    setting,
                    sp.GetRequiredService<ITokenProtector>(),
                    sp.GetRequiredService<IBotLogService>(),
                    BuiltInPermissions.CommandNames,
                    () => LocalizationManager.Instance.CurrentCulture));

                // システムプロンプトのプリセットの管理と、チャンネルへの割り当て（仕様 7.3）。プラグインのプリセットも加える（仕様 7.3.5）
                services.AddSingleton<IPresetService>(sp => new PresetService(
                    setting,
                    sp.GetRequiredService<IConversationHistoryStore>(),
                    () => LocalizationManager.Instance.CurrentCulture,
                    sp.GetRequiredService<IPluginService>()));

                // ツールとコマンドの権限の読み書きと判定（仕様 7.5）
                services.AddSingleton<IPermissionService, PermissionService>();

                // Discord ボットクライアント（DiscordBotLib）と Ollama クライアント（OllamaLib）。
                // 表示言語と Ollama の URL は、起動時に BotControlService が設定する
                services.AddSingleton<IDiscordBotClient>(_ => new DiscordBotClient());
                services.AddSingleton<IOllamaClient>(_ => new OllamaClient());

                // LLM が使えるツール（仕様 7.4）。組み込みのツール（仕様 7.4.3）は IChatTool として、一覧に出す順に登録する。
                // モデルがツールに対応しているかどうかは、URL とモデルごとに一定時間覚えておく（仕様 7.4.1・7.4.2）
                services.AddSingleton<IChatTool>(_ => new CurrentTimeTool());
                services.AddSingleton<IToolService>(sp => new ToolService(
                    sp.GetServices<IChatTool>(),
                    sp.GetRequiredService<IPermissionService>(),
                    sp.GetRequiredService<IPluginService>()));
                services.AddSingleton<IModelCapabilityCache>(sp => new ModelCapabilityCache(sp.GetRequiredService<IOllamaClient>()));

                // 受信 → Ollama 問い合わせ → 返信の流れの制御（仕様 2.4〜2.8）。
                // 設定値は発言の処理を始めるたびに、現在の設定ファイルの内容と表示言語から組み立てる
                services.AddSingleton<IChatBotService>(sp => new ChatBotService(
                    sp.GetRequiredService<IOllamaClient>(),
                    sp.GetRequiredService<IConversationHistoryStore>(),
                    sp.GetRequiredService<IBotLogService>(),
                    message => ChatBotSettings.From(
                        setting.Data.BotSetting,
                        sp.GetRequiredService<IPresetService>().Resolve(PresetTarget.From(message)).Prompt,
                        LocalizationManager.Instance.CurrentCulture),
                    sp.GetRequiredService<IToolService>(),
                    sp.GetRequiredService<IModelCapabilityCache>()));

                // 組み込みのスラッシュコマンド（仕様 7.2.2）。登録の順に並べる
                services.AddSingleton<ISlashCommandHandler>(sp => new ResetCommandHandler(sp.GetRequiredService<IConversationHistoryStore>()));
                services.AddSingleton<ISlashCommandHandler>(sp => new PresetCommandHandler(
                    sp.GetRequiredService<IPresetService>(),
                    sp.GetRequiredService<IBotLogService>()));
                services.AddSingleton<ISlashCommandHandler>(sp => new ModelCommandHandler(
                    sp.GetRequiredService<IOllamaClient>(),
                    setting,
                    sp.GetRequiredService<IBotLogService>(),
                    UiThread.RunAsync));
                services.AddSingleton<ISlashCommandHandler>(sp => new ToolsCommandHandler(
                    sp.GetRequiredService<IToolService>(),
                    sp.GetRequiredService<IModelCapabilityCache>(),
                    () => setting.Data.BotSetting.Model));

                // スラッシュコマンドの受け付け（権限の確認・各コマンドへの振り分け。仕様 7.2・7.5）と、選んだサーバーへの登録（仕様 7.2.1）
                services.AddSingleton<ISlashCommandService>(sp => new SlashCommandService(
                    sp.GetServices<ISlashCommandHandler>(),
                    sp.GetRequiredService<IPermissionService>(),
                    sp.GetRequiredService<IBotLogService>(),
                    () => LocalizationManager.Instance.CurrentCulture,
                    pluginService: sp.GetRequiredService<IPluginService>()));
                services.AddSingleton<ICommandRegistrationService>(sp => new CommandRegistrationService(
                    sp.GetRequiredService<IDiscordBotClient>(),
                    sp.GetRequiredService<ISlashCommandService>(),
                    sp.GetRequiredService<IPermissionService>(),
                    sp.GetRequiredService<IBotLogService>(),
                    setting,
                    () => LocalizationManager.Instance.CurrentCulture));

                // ボットの起動・停止と状態管理、起動時の処理（仕様 3.2・3.3・4.3）
                services.AddSingleton<IBotControlService>(sp => new BotControlService(
                    sp.GetRequiredService<IDiscordBotClient>(),
                    sp.GetRequiredService<IOllamaClient>(),
                    sp.GetRequiredService<IChatBotService>(),
                    sp.GetRequiredService<ISlashCommandService>(),
                    sp.GetRequiredService<ICommandRegistrationService>(),
                    sp.GetRequiredService<ITokenProtector>(),
                    sp.GetRequiredService<IBotLogService>(),
                    setting,
                    () => LocalizationManager.Instance.CurrentCulture,
                    sp.GetRequiredService<IPluginService>()));

                // テーマ（ライト／ダーク）切り替えサービス
                services.AddSingleton<IThemeService, ThemeService>();

                // タスクバー操作サービス
                services.AddSingleton<ITaskBarService, TaskBarService>();

                // スナックバー通知サービス
                services.AddSingleton<ISnackbarService, SnackbarService>();

                // ダイアログ（プリセットの削除の確認など）
                services.AddSingleton<IContentDialogService, ContentDialogService>();

                // ナビゲーションサービス（ウィンドウを持たない画面遷移制御）
                services.AddSingleton<INavigationService, NavigationService>();

                // メインウィンドウ（ナビゲーションホスト）
                services.AddSingleton<INavigationWindow, MainWindow>();
                services.AddSingleton<MainWindowViewModel>();

                // 各ページと ViewModel
                services.AddSingleton<BotControlPage>();
                services.AddSingleton<BotControlViewModel>(sp => new BotControlViewModel(
                    sp.GetRequiredService<IBotControlService>(),
                    sp.GetRequiredService<ISnackbarService>()));
                services.AddSingleton<LogPage>();
                services.AddSingleton<LogViewModel>(sp => new LogViewModel(
                    sp.GetRequiredService<IBotLogService>(),
                    sp.GetRequiredService<ISnackbarService>()));
                services.AddSingleton<PresetsPage>();
                services.AddSingleton<PresetsViewModel>(sp => new PresetsViewModel(
                    sp.GetRequiredService<IPresetService>(),
                    async (title, message) =>
                    {
                        Wpf.Ui.Controls.ContentDialogResult result = await sp.GetRequiredService<IContentDialogService>().ShowSimpleDialogAsync(
                            new SimpleContentDialogCreateOptions
                            {
                                Title = title,
                                Content = message,
                                PrimaryButtonText = LocalizationManager.Instance["Presets_DeleteConfirmButton"],
                                CloseButtonText = LocalizationManager.Instance["Presets_Cancel"],
                            });
                        return result == Wpf.Ui.Controls.ContentDialogResult.Primary;
                    }));
                services.AddSingleton<ToolsAndCommandsPage>();
                services.AddSingleton<ToolsAndCommandsViewModel>(sp => new ToolsAndCommandsViewModel(
                    sp.GetRequiredService<IBotControlService>(),
                    sp.GetRequiredService<ISlashCommandService>(),
                    sp.GetRequiredService<IToolService>(),
                    sp.GetRequiredService<IPermissionService>(),
                    setting));
                services.AddSingleton<PluginsPage>();
                services.AddSingleton<PluginsViewModel>(sp => new PluginsViewModel(
                    sp.GetRequiredService<IPluginService>(),
                    async (title, message) =>
                    {
                        Wpf.Ui.Controls.ContentDialogResult result = await sp.GetRequiredService<IContentDialogService>().ShowSimpleDialogAsync(
                            new SimpleContentDialogCreateOptions
                            {
                                Title = title,
                                Content = message,
                                PrimaryButtonText = LocalizationManager.Instance["Plugins_ConfirmButton"],
                                CloseButtonText = LocalizationManager.Instance["Plugins_Cancel"],
                            });
                        return result == Wpf.Ui.Controls.ContentDialogResult.Primary;
                    },
                    AppPaths.PluginDirectory));
                services.AddSingleton<SettingsPage>();
                services.AddSingleton<SettingsViewModel>(sp => new SettingsViewModel(
                    setting,
                    sp.GetRequiredService<ITokenProtector>(),
                    sp.GetRequiredService<IOllamaClient>(),
                    sp.GetRequiredService<ISnackbarService>(),
                    sp.GetRequiredService<IModelCapabilityCache>()));
            }).Build();

        /// <summary>
        /// DI コンテナのサービスプロバイダーを取得する。
        /// </summary>
        public static IServiceProvider Services
        {
            get { return _host.Services; }
        }

        /// <summary>
        /// アプリケーション起動時に呼び出される。ホストを開始してサービスを起動する。
        /// </summary>
        private async void OnStartup(object sender, StartupEventArgs e)
        {
            await _host.StartAsync();
        }

        /// <summary>
        /// アプリケーション終了時に呼び出される。ホストをグレースフルシャットダウンして破棄する。
        /// </summary>
        private async void OnExit(object sender, ExitEventArgs e)
        {
            await _host.StopAsync();

            _host.Dispose();
        }

        /// <summary>
        /// ハンドルされない例外が発生したときに呼び出される。
        /// </summary>
        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            // 必要に応じてここでエラーダイアログ表示やログ記録を行う
        }
    }
}
