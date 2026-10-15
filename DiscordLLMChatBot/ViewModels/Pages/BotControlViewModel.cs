using System.Globalization;
using DiscordBotLib;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using Wpf.Ui;
using Wpf.Ui.Abstractions.Controls;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBot.ViewModels.Pages
{
    /// <summary>
    /// ボット制御画面の ViewModel（仕様 3.2）。ボットの起動・停止と、状態・不足している設定・エラーの表示を担当する。
    /// </summary>
    public partial class BotControlViewModel : ObservableObject, INavigationAware
    {
        private readonly IBotControlService _botControl;
        private readonly ISnackbarService _snackbarService;

        /// <summary>UI スレッドで処理を実行する関数（テストでは同期実行に差し替える）。</summary>
        private readonly Action<Action> _dispatch;

        /// <summary>
        /// 起動の処理中に、エラー状態への変化としてすでにスナックバーで通知したかどうか（二重に通知しないため。仕様 3.2）。
        /// </summary>
        private bool _errorNotifiedDuringStart;

        /// <summary>ボットの状態。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsRunning))]
        [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StopCommand))]
        private BotConnectionState _state;

        /// <summary>ボットの状態の表示文言（現在の表示言語）。</summary>
        [ObservableProperty]
        private string _stateText = string.Empty;

        /// <summary>ボットのユーザー名（稼働中のみ）。</summary>
        [ObservableProperty]
        private string? _botUserName;

        /// <summary>エラー状態の原因（エラー状態のときのみ。仕様 3.2）。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasError))]
        private string? _errorMessage;

        /// <summary>起動に必要で未設定の項目。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasMissingSettings))]
        [NotifyCanExecuteChangedFor(nameof(StartCommand))]
        private MissingBotSettings _missingSettings;

        /// <summary>不足している設定の案内文（現在の表示言語。不足がなければ空）。</summary>
        [ObservableProperty]
        private string _missingSettingsMessage = string.Empty;

        /// <summary>起動・停止の処理中かどうか（処理中は両方のボタンを無効にする）。</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StopCommand))]
        private bool _isBusy;

        /// <summary>稼働中かどうか（ボットのユーザー名の表示に使う）。</summary>
        public bool IsRunning => State == BotConnectionState.Running;

        /// <summary>エラーの原因を表示するかどうか。</summary>
        public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

        /// <summary>不足している設定を表示するかどうか。</summary>
        public bool HasMissingSettings => MissingSettings != MissingBotSettings.None;

        /// <summary>
        /// DI コンテナから依存サービスを受け取って初期化する。
        /// </summary>
        /// <param name="botControl">ボットの制御サービス</param>
        /// <param name="snackbarService">スナックバー通知サービス</param>
        /// <param name="dispatch">UI スレッドで処理を実行する関数（null の場合はアプリの Dispatcher を使う）</param>
        public BotControlViewModel(IBotControlService botControl, ISnackbarService snackbarService, Action<Action>? dispatch = null)
        {
            _botControl = botControl;
            _snackbarService = snackbarService;
            _dispatch = dispatch ?? UiThread.Run;

            // 状態の変化は Discord.Net のスレッドから届くため、UI スレッドに戻して反映する
            _botControl.StateChanged += (_, e) => _dispatch(() => ApplyStateChange(e));

            // 表示言語を切り替えたら、状態・不足している設定の文言を作り直す
            LocalizationManager.Instance.PropertyChanged += (_, _) => _dispatch(RefreshTexts);

            Refresh();
        }

        /// <summary>
        /// ページへナビゲートされたときに呼び出される。設定画面で変更された内容を反映するため、毎回最新の状態に更新する（仕様 3.2）。
        /// </summary>
        public Task OnNavigatedToAsync()
        {
            Refresh();
            return Task.CompletedTask;
        }

        /// <summary>ページから離れるときに呼び出される。</summary>
        public Task OnNavigatedFromAsync() => Task.CompletedTask;

        /// <summary>
        /// ボットを起動できるかどうか（停止中・エラーで、必要な設定がそろっていて、処理中でないとき。仕様 3.2）。
        /// </summary>
        private bool CanStart()
            => !IsBusy
            && State is BotConnectionState.Stopped or BotConnectionState.Error
            && MissingSettings == MissingBotSettings.None;

        /// <summary>
        /// ボットを起動する。起動できなかった場合は、理由をスナックバーで通知する（仕様 3.2）。
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanStart))]
        private async Task StartAsync()
        {
            IsBusy = true;
            ErrorMessage = null;
            _errorNotifiedDuringStart = false;
            try
            {
                await _botControl.StartAsync();
            }
            catch (InvalidOperationException ex)
            {
                // 必要な設定がない・Ollama の URL が正しくないなど（状態は変わらないため、ここで通知する）
                ShowError("BotControl_StartFailed", ex.Message);
            }
            catch (DiscordBotException ex)
            {
                // ログインの失敗は、エラー状態への変化（ApplyStateChange）で通知済み。通知されていなかった場合だけ通知する
                if (!_errorNotifiedDuringStart)
                {
                    ShowError("BotControl_StartFailed", ex.Message);
                }
            }
            finally
            {
                IsBusy = false;
                Refresh();
            }
        }

        /// <summary>ボットを停止できるかどうか（接続中・稼働中で、処理中でないとき。仕様 3.2）。</summary>
        private bool CanStop()
            => !IsBusy && State is BotConnectionState.Connecting or BotConnectionState.Running;

        /// <summary>
        /// ボットを停止する（応答を生成中の処理は中断する）。
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanStop))]
        private async Task StopAsync()
        {
            IsBusy = true;
            try
            {
                await _botControl.StopAsync();
            }
            catch (Exception ex)
            {
                ShowError("BotControl_StopFailed", ex.Message);
            }
            finally
            {
                IsBusy = false;
                Refresh();
            }
        }

        /// <summary>
        /// ボットの状態・ユーザー名・不足している設定を、制御サービスから読み直して表示に反映する。
        /// </summary>
        private void Refresh()
        {
            State = _botControl.State;
            BotUserName = State == BotConnectionState.Running ? _botControl.BotUserName : null;
            if (State != BotConnectionState.Error)
            {
                ErrorMessage = null;
            }

            MissingSettings = _botControl.GetMissingSettings();
            RefreshTexts();
        }

        /// <summary>
        /// 状態の変化を表示に反映する（UI スレッドで呼ぶ）。
        /// </summary>
        private void ApplyStateChange(BotConnectionStateChangedEventArgs e)
        {
            State = e.NewState;
            BotUserName = e.NewState == BotConnectionState.Running ? _botControl.BotUserName : null;
            if (e.NewState == BotConnectionState.Error)
            {
                ErrorMessage = e.Error?.Message;

                // 無効なトークンなどのログインの失敗は、起動の処理が終わったあとに非同期に届くことがあるため、
                // エラー状態に変わったときに通知する。稼働中の回復しない切断も同じ（仕様 3.2）
                if (!string.IsNullOrEmpty(ErrorMessage))
                {
                    ShowError(e.OldState == BotConnectionState.Running ? "BotControl_ErrorTitle" : "BotControl_StartFailed", ErrorMessage);
                    if (IsBusy)
                    {
                        _errorNotifiedDuringStart = true;
                    }
                }
            }
            else if (e.NewState == BotConnectionState.Connecting && e.OldState is BotConnectionState.Stopped or BotConnectionState.Error)
            {
                // 次に起動を始めたら、前回のエラーの表示を消す（仕様 3.2）
                ErrorMessage = null;
            }

            RefreshTexts();
        }

        /// <summary>
        /// 状態と不足している設定の文言を、現在の表示言語で作り直す。
        /// </summary>
        private void RefreshTexts()
        {
            StateText = GetStateText(State);
            if (MissingSettings == MissingBotSettings.None)
            {
                MissingSettingsMessage = string.Empty;
            }
            else
            {
                CultureInfo culture = LocalizationManager.Instance.CurrentCulture;
                MissingSettingsMessage = string.Format(
                    culture,
                    LocalizationManager.Instance["BotControl_MissingSettingsMessage"],
                    _botControl.FormatMissingSettings(MissingSettings, culture));
            }
        }

        /// <summary>
        /// 状態の表示文言を返す（現在の表示言語）。
        /// </summary>
        internal static string GetStateText(BotConnectionState state)
        {
            string key = state switch
            {
                BotConnectionState.Connecting => "BotControl_StateConnecting",
                BotConnectionState.Running => "BotControl_StateRunning",
                BotConnectionState.Stopping => "BotControl_StateStopping",
                BotConnectionState.Error => "BotControl_StateError",
                _ => "BotControl_StateStopped",
            };

            return LocalizationManager.Instance[key];
        }

        /// <summary>
        /// エラーをスナックバーで通知する。
        /// </summary>
        private void ShowError(string titleKey, string message)
        {
            _snackbarService.Show(
                LocalizationManager.Instance[titleKey],
                message,
                ControlAppearance.Danger,
                null,
                _snackbarService.DefaultTimeOut);
        }
    }
}
