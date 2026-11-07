using System.Globalization;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のボット制御サービス。状態や不足している設定を自由に変えられ、起動・停止の処理を差し替えられる。
    /// </summary>
    public sealed class FakeBotControlService : IBotControlService
    {
        public BotConnectionState State { get; private set; } = BotConnectionState.Stopped;

        public string? BotUserName { get; set; }

        public bool IsStopRequiredBeforeExit => State is not (BotConnectionState.Stopped or BotConnectionState.Error);

        /// <summary>GetMissingSettings が返す値。</summary>
        public MissingBotSettings Missing { get; set; }

        /// <summary>StartAsync の処理（null の場合は Connecting → Running に遷移する）。</summary>
        public Func<Task>? OnStart { get; set; }

        /// <summary>StopAsync の処理（null の場合は Stopping → Stopped に遷移する）。</summary>
        public Func<Task>? OnStop { get; set; }

        public int StartCount { get; private set; }

        public int StopCount { get; private set; }

        public event EventHandler<BotConnectionStateChangedEventArgs>? StateChanged;

        public MissingBotSettings GetMissingSettings() => Missing;

        public string FormatMissingSettings(MissingBotSettings missing, CultureInfo culture)
        {
            List<string> names = new List<string>();
            if (missing.HasFlag(MissingBotSettings.Token))
            {
                names.Add(culture.TwoLetterISOLanguageName == "en" ? "Discord token" : "Discord トークン");
            }

            if (missing.HasFlag(MissingBotSettings.Model))
            {
                names.Add(culture.TwoLetterISOLanguageName == "en" ? "model" : "使用モデル");
            }

            return string.Join(culture.TwoLetterISOLanguageName == "en" ? ", " : "、", names);
        }

        public async Task StartAsync()
        {
            StartCount++;
            if (OnStart != null)
            {
                await OnStart();
                return;
            }

            SetState(BotConnectionState.Connecting);
            BotUserName = "TestBot";
            SetState(BotConnectionState.Running);
        }

        public async Task StopAsync()
        {
            StopCount++;
            if (OnStop != null)
            {
                await OnStop();
                return;
            }

            SetState(BotConnectionState.Stopping);
            BotUserName = null;
            SetState(BotConnectionState.Stopped);
        }

        public void UpdateCulture(CultureInfo culture)
        {
        }

        public Task RunStartupAsync() => Task.CompletedTask;

        /// <summary>GetGuilds が返すサーバーの一覧（稼働中のときだけ返す）。</summary>
        public List<GuildInfo> Guilds { get; } = new List<GuildInfo>();

        public IReadOnlyList<GuildInfo> GetGuilds() => State == BotConnectionState.Running ? Guilds.ToArray() : Array.Empty<GuildInfo>();

        public event EventHandler? GuildsChanged;

        /// <summary>サーバーの一覧の変化を発生させる。</summary>
        public void RaiseGuildsChanged() => GuildsChanged?.Invoke(this, EventArgs.Empty);

        /// <summary>状態を変更し、StateChanged を発生させる。</summary>
        public void SetState(BotConnectionState newState, Exception? error = null)
        {
            BotConnectionState old = State;
            State = newState;
            StateChanged?.Invoke(this, new BotConnectionStateChangedEventArgs(old, newState, error));
        }
    }
}
