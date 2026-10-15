using System.Globalization;
using DiscordBotLib;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.ViewModels.Pages;
using DiscordLLMChatBotTests.Fakes;
using Wpf.Ui.Controls;

namespace DiscordLLMChatBotTests.ViewModels.Pages
{
    /// <summary>
    /// ボット制御画面の ViewModel のテスト（仕様 3.2）。表示文言が表示言語に依存するため、言語を固定して実行する。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class BotControlViewModelTests : IDisposable
    {
        private readonly FakeBotControlService _botControl = new FakeBotControlService();
        private readonly FakeSnackbarService _snackbar = new FakeSnackbarService();
        private readonly CultureInfo _originalCulture;

        public BotControlViewModelTests()
        {
            _originalCulture = LocalizationManager.Instance.CurrentCulture;
            LocalizationManager.Instance.CurrentCulture = new CultureInfo("ja");
        }

        public void Dispose()
        {
            LocalizationManager.Instance.CurrentCulture = _originalCulture;
        }

        /// <summary>UI スレッドへの切り替えをせず、その場で実行する ViewModel を作る。</summary>
        private BotControlViewModel CreateViewModel() => new BotControlViewModel(_botControl, _snackbar, action => action());

        // ── 初期表示 ───────────────────────────────────────────────────────

        [Fact]
        public void Constructor_ReflectsCurrentState()
        {
            BotControlViewModel vm = CreateViewModel();

            Assert.Equal(BotConnectionState.Stopped, vm.State);
            Assert.Equal("停止中", vm.StateText);
            Assert.False(vm.IsRunning);
            Assert.False(vm.HasError);
            Assert.False(vm.HasMissingSettings);
        }

        [Theory]
        [InlineData(BotConnectionState.Stopped, "停止中")]
        [InlineData(BotConnectionState.Connecting, "接続中")]
        [InlineData(BotConnectionState.Running, "稼働中")]
        [InlineData(BotConnectionState.Stopping, "停止処理中")]
        [InlineData(BotConnectionState.Error, "エラー")]
        public void GetStateText_Japanese(BotConnectionState state, string expected)
        {
            Assert.Equal(expected, BotControlViewModel.GetStateText(state));
        }

        [Fact]
        public void StateText_FollowsLanguageChange()
        {
            BotControlViewModel vm = CreateViewModel();

            LocalizationManager.Instance.CurrentCulture = new CultureInfo("en");

            Assert.Equal("Stopped", vm.StateText);
        }

        // ── ボタンの有効・無効（仕様 3.2 の表） ───────────────────────────────

        [Theory]
        [InlineData(BotConnectionState.Stopped, true, false)]
        [InlineData(BotConnectionState.Connecting, false, true)]
        [InlineData(BotConnectionState.Running, false, true)]
        [InlineData(BotConnectionState.Stopping, false, false)]
        [InlineData(BotConnectionState.Error, true, false)]
        public void Buttons_EnabledByState(BotConnectionState state, bool canStart, bool canStop)
        {
            BotControlViewModel vm = CreateViewModel();

            _botControl.SetState(state);

            Assert.Equal(canStart, vm.StartCommand.CanExecute(null));
            Assert.Equal(canStop, vm.StopCommand.CanExecute(null));
        }

        [Fact]
        public void StartButton_DisabledWhenSettingsMissing()
        {
            _botControl.Missing = MissingBotSettings.Token | MissingBotSettings.Model;

            BotControlViewModel vm = CreateViewModel();

            Assert.False(vm.StartCommand.CanExecute(null));
            Assert.True(vm.HasMissingSettings);
            Assert.Equal("ボットを起動するには、設定画面で次の項目を設定してください: Discord トークン、使用モデル", vm.MissingSettingsMessage);
        }

        [Fact]
        public async Task OnNavigatedToAsync_RefreshesMissingSettings()
        {
            // 設定画面で設定したあとにボット制御画面へ戻ると、起動ボタンが有効になる（仕様 3.2）
            _botControl.Missing = MissingBotSettings.Model;
            BotControlViewModel vm = CreateViewModel();
            _botControl.Missing = MissingBotSettings.None;

            await vm.OnNavigatedToAsync();

            Assert.False(vm.HasMissingSettings);
            Assert.Equal(string.Empty, vm.MissingSettingsMessage);
            Assert.True(vm.StartCommand.CanExecute(null));
        }

        [Fact]
        public void MissingSettingsMessage_FollowsLanguageChange()
        {
            _botControl.Missing = MissingBotSettings.Model;
            BotControlViewModel vm = CreateViewModel();

            LocalizationManager.Instance.CurrentCulture = new CultureInfo("en");

            Assert.Equal("To start the bot, please set the following on the Settings page: model", vm.MissingSettingsMessage);
        }

        // ── 起動 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task Start_Succeeds_ShowsRunningAndBotUserName()
        {
            BotControlViewModel vm = CreateViewModel();

            await vm.StartCommand.ExecuteAsync(null);

            Assert.Equal(1, _botControl.StartCount);
            Assert.Equal(BotConnectionState.Running, vm.State);
            Assert.True(vm.IsRunning);
            Assert.Equal("TestBot", vm.BotUserName);
            Assert.Equal("稼働中", vm.StateText);
            Assert.Empty(_snackbar.Calls);
        }

        [Fact]
        public async Task Start_WhileBusy_BothButtonsDisabled()
        {
            TaskCompletionSource pending = new TaskCompletionSource();
            _botControl.OnStart = () => pending.Task;
            BotControlViewModel vm = CreateViewModel();

            Task running = vm.StartCommand.ExecuteAsync(null);

            Assert.True(vm.IsBusy);
            Assert.False(vm.StartCommand.CanExecute(null));
            Assert.False(vm.StopCommand.CanExecute(null));

            pending.SetResult();
            await running;

            Assert.False(vm.IsBusy);
        }

        [Fact]
        public async Task Start_InvalidOperation_ShowsSnackbar()
        {
            _botControl.OnStart = () => Task.FromException(new InvalidOperationException("Ollama の URL が正しくありません: localhost"));
            BotControlViewModel vm = CreateViewModel();

            await vm.StartCommand.ExecuteAsync(null);

            var call = Assert.Single(_snackbar.Calls);
            Assert.Equal("ボットを起動できませんでした", call.Title);
            Assert.Equal("Ollama の URL が正しくありません: localhost", call.Message);
            Assert.Equal(ControlAppearance.Danger, call.Appearance);
            Assert.False(vm.IsBusy);
        }

        [Fact]
        public async Task Start_LoginFails_ShowsErrorStateMessageAndSnackbar()
        {
            DiscordBotException error = new DiscordBotException("Discord の認証に失敗しました。");
            _botControl.OnStart = () =>
            {
                _botControl.SetState(BotConnectionState.Connecting);
                _botControl.SetState(BotConnectionState.Error, error);
                return Task.FromException(error);
            };
            BotControlViewModel vm = CreateViewModel();

            await vm.StartCommand.ExecuteAsync(null);

            Assert.Equal(BotConnectionState.Error, vm.State);
            Assert.True(vm.HasError);
            Assert.Equal("Discord の認証に失敗しました。", vm.ErrorMessage);
            Assert.Equal("Discord の認証に失敗しました。", Assert.Single(_snackbar.Calls).Message);
            Assert.True(vm.StartCommand.CanExecute(null));
        }

        [Fact]
        public async Task Start_LoginFails_SnackbarTitleIsStartFailed()
        {
            DiscordBotException error = new DiscordBotException("Discord の認証に失敗しました。");
            _botControl.OnStart = () =>
            {
                _botControl.SetState(BotConnectionState.Connecting);
                _botControl.SetState(BotConnectionState.Error, error);
                return Task.FromException(error);
            };
            BotControlViewModel vm = CreateViewModel();

            await vm.StartCommand.ExecuteAsync(null);

            Assert.Equal("ボットを起動できませんでした", Assert.Single(_snackbar.Calls).Title);
        }

        [Fact]
        public async Task Start_LoginFailsAfterStartReturns_ShowsErrorAndSnackbarOnce()
        {
            // 無効なトークンは、起動の処理（StartAsync）が正常に終わったあとに、非同期にエラー状態として届く
            // （Discord.Net は Gateway の接続前の REST 呼び出しで HTTP 401 になる。実環境で確認した不具合の再現）
            _botControl.OnStart = () =>
            {
                _botControl.SetState(BotConnectionState.Connecting);
                return Task.CompletedTask;
            };
            BotControlViewModel vm = CreateViewModel();
            await vm.StartCommand.ExecuteAsync(null);
            Assert.Equal(BotConnectionState.Connecting, vm.State);
            Assert.Empty(_snackbar.Calls);

            _botControl.SetState(BotConnectionState.Error, new DiscordBotException("Discord の認証に失敗しました。"));

            Assert.Equal(BotConnectionState.Error, vm.State);
            Assert.Equal("Discord の認証に失敗しました。", vm.ErrorMessage);
            var call = Assert.Single(_snackbar.Calls);
            Assert.Equal("ボットを起動できませんでした", call.Title);
            Assert.Equal("Discord の認証に失敗しました。", call.Message);
            Assert.Equal(ControlAppearance.Danger, call.Appearance);
            Assert.True(vm.StartCommand.CanExecute(null));
        }

        [Fact]
        public async Task Start_DiscordBotExceptionWithoutStateChange_ShowsSnackbar()
        {
            // 念のため: エラー状態への変化が通知されないまま例外になった場合も、通知する
            _botControl.OnStart = () => Task.FromException(new DiscordBotException("ログインに失敗しました。"));
            BotControlViewModel vm = CreateViewModel();

            await vm.StartCommand.ExecuteAsync(null);

            Assert.Equal("ログインに失敗しました。", Assert.Single(_snackbar.Calls).Message);
        }

        [Fact]
        public void FatalDisconnectWhileRunning_ShowsSnackbarWithErrorTitle()
        {
            BotControlViewModel vm = CreateViewModel();
            _botControl.SetState(BotConnectionState.Running);

            _botControl.SetState(BotConnectionState.Error, new DiscordBotException("Message Content Intent を有効にしてください。"));

            var call = Assert.Single(_snackbar.Calls);
            Assert.Equal("エラーが発生しました", call.Title);
            Assert.Equal("Message Content Intent を有効にしてください。", call.Message);
        }

        [Fact]
        public void ErrorStateWithoutException_NoSnackbar()
        {
            BotControlViewModel vm = CreateViewModel();

            _botControl.SetState(BotConnectionState.Error);

            Assert.Empty(_snackbar.Calls);
            Assert.False(vm.HasError);
        }

        [Fact]
        public void ErrorMessage_ClearedWhenStartingAgain()
        {
            BotControlViewModel vm = CreateViewModel();
            _botControl.SetState(BotConnectionState.Error, new DiscordBotException("前回のエラー"));
            Assert.True(vm.HasError);

            _botControl.SetState(BotConnectionState.Connecting);

            Assert.False(vm.HasError);
            Assert.Null(vm.ErrorMessage);
        }

        [Fact]
        public void FatalDisconnectWhileRunning_ShowsError()
        {
            BotControlViewModel vm = CreateViewModel();
            _botControl.SetState(BotConnectionState.Running);

            _botControl.SetState(BotConnectionState.Error, new DiscordBotException("Message Content Intent を有効にしてください。"));

            Assert.Equal("Message Content Intent を有効にしてください。", vm.ErrorMessage);
            Assert.Equal("エラー", vm.StateText);
        }

        [Fact]
        public void Reconnecting_ShowsConnectingWithoutError()
        {
            BotControlViewModel vm = CreateViewModel();
            _botControl.SetState(BotConnectionState.Running);

            _botControl.SetState(BotConnectionState.Connecting, new System.IO.IOException("切断"));

            Assert.Equal("接続中", vm.StateText);
            Assert.False(vm.HasError);
            Assert.False(vm.IsRunning);
            Assert.Null(vm.BotUserName);
        }

        // ── 停止 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task Stop_Succeeds_ShowsStopped()
        {
            BotControlViewModel vm = CreateViewModel();
            await vm.StartCommand.ExecuteAsync(null);

            await vm.StopCommand.ExecuteAsync(null);

            Assert.Equal(1, _botControl.StopCount);
            Assert.Equal(BotConnectionState.Stopped, vm.State);
            Assert.Null(vm.BotUserName);
            Assert.True(vm.StartCommand.CanExecute(null));
        }

        [Fact]
        public async Task Stop_Fails_ShowsSnackbar()
        {
            BotControlViewModel vm = CreateViewModel();
            await vm.StartCommand.ExecuteAsync(null);
            _botControl.OnStop = () => Task.FromException(new InvalidOperationException("停止に失敗"));

            await vm.StopCommand.ExecuteAsync(null);

            var call = Assert.Single(_snackbar.Calls);
            Assert.Equal("ボットを停止できませんでした", call.Title);
            Assert.Equal("停止に失敗", call.Message);
        }

        // ── UI スレッドへの切り替え ─────────────────────────────────────────

        [Fact]
        public void StateChanged_IsAppliedThroughDispatch()
        {
            List<Action> queued = new List<Action>();
            BotControlViewModel vm = new BotControlViewModel(_botControl, _snackbar, queued.Add);

            _botControl.SetState(BotConnectionState.Running);

            // UI スレッドで実行されるまでは反映されない
            Assert.Equal(BotConnectionState.Stopped, vm.State);

            foreach (Action action in queued.ToArray())
            {
                action();
            }

            Assert.Equal(BotConnectionState.Running, vm.State);
        }
    }
}
