using System.Globalization;
using DiscordBotLib.Models;
using DiscordBotLib.Services;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用の Discord ボットクライアント。起動・停止の呼び出しを記録し、状態の変化や受信を任意に発生させられる。
    /// </summary>
    public sealed class FakeDiscordBotClient : IDiscordBotClient
    {
        /// <summary>呼び出しの記録（"Start:トークン"、"Stop" など。呼び出し順の確認用）。</summary>
        public List<string> Calls { get; }

        /// <summary>StartAsync の処理（null の場合は Connecting → Running に遷移する）。</summary>
        public Func<string, Task>? OnStart { get; set; }

        public BotConnectionState State { get; private set; } = BotConnectionState.Stopped;

        public string? BotUserName { get; set; }

        public Exception? LastError { get; private set; }

        public CultureInfo Culture { get; set; } = CultureInfo.GetCultureInfo("ja");

        public event EventHandler<BotConnectionStateChangedEventArgs>? StateChanged;

        public event EventHandler<IncomingMessageEventArgs>? MessageReceived;

        /// <param name="calls">呼び出しの記録先（ほかのフェイクと共有して、呼び出し順を確認するため）</param>
        public FakeDiscordBotClient(List<string>? calls = null)
        {
            Calls = calls ?? new List<string>();
        }

        public async Task StartAsync(string token, CancellationToken cancellationToken = default)
        {
            Calls.Add("Start:" + token);
            if (OnStart != null)
            {
                await OnStart(token);
                return;
            }

            SetState(BotConnectionState.Connecting);
            BotUserName = "TestBot";
            SetState(BotConnectionState.Running);
        }

        public Task StopAsync()
        {
            Calls.Add("Stop");
            if (State is not (BotConnectionState.Stopped or BotConnectionState.Error))
            {
                SetState(BotConnectionState.Stopping);
                BotUserName = null;
                SetState(BotConnectionState.Stopped);
            }

            return Task.CompletedTask;
        }

        /// <summary>状態を変更し、StateChanged を発生させる。</summary>
        public void SetState(BotConnectionState newState, Exception? error = null)
        {
            BotConnectionState old = State;
            State = newState;
            if (newState == BotConnectionState.Error)
            {
                LastError = error;
            }

            StateChanged?.Invoke(this, new BotConnectionStateChangedEventArgs(old, newState, error));
        }

        /// <summary>応答対象の発言の受信を発生させる。</summary>
        public void RaiseMessage(IIncomingMessage message)
        {
            MessageReceived?.Invoke(this, new IncomingMessageEventArgs(message));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
