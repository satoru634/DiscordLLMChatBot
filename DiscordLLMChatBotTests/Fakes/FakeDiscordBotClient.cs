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

        public event EventHandler<SlashCommandEventArgs>? SlashCommandReceived;

        public event EventHandler<AutocompleteEventArgs>? AutocompleteReceived;

        public event EventHandler? GuildsChanged;

        /// <summary>GetGuilds が返すサーバーの一覧。</summary>
        public List<GuildInfo> Guilds { get; } = new List<GuildInfo>();

        /// <summary>RegisterGuildCommandsAsync で登録されたコマンド（サーバー ID → コマンドの一覧。最後に登録したもの）。</summary>
        public Dictionary<ulong, IReadOnlyList<SlashCommandDefinition>> RegisteredCommands { get; } = new();

        /// <summary>RegisterGuildCommandsAsync の処理（null の場合は記録するだけ）。例外を投げると登録の失敗を再現できる。</summary>
        public Func<ulong, IReadOnlyList<SlashCommandDefinition>, Task>? OnRegisterCommands { get; set; }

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

        public IReadOnlyList<GuildInfo> GetGuilds() => State == BotConnectionState.Running ? Guilds.ToArray() : Array.Empty<GuildInfo>();

        public async Task RegisterGuildCommandsAsync(ulong guildId, IReadOnlyList<SlashCommandDefinition> commands, CancellationToken cancellationToken = default)
        {
            Calls.Add("Register:" + guildId);
            if (OnRegisterCommands != null)
            {
                await OnRegisterCommands(guildId, commands);
            }

            RegisteredCommands[guildId] = commands.ToArray();
        }

        /// <summary>スラッシュコマンドの受信を発生させる。</summary>
        public void RaiseSlashCommand(ISlashCommandContext command)
        {
            SlashCommandReceived?.Invoke(this, new SlashCommandEventArgs(command));
        }

        /// <summary>オートコンプリートの問い合わせの受信を発生させる。</summary>
        public void RaiseAutocomplete(IAutocompleteContext request)
        {
            AutocompleteReceived?.Invoke(this, new AutocompleteEventArgs(request));
        }

        /// <summary>サーバーの一覧の変化を発生させる。</summary>
        public void RaiseGuildsChanged()
        {
            GuildsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>応答対象の発言の受信を発生させる。</summary>
        public void RaiseMessage(IIncomingMessage message)
        {
            MessageReceived?.Invoke(this, new IncomingMessageEventArgs(message));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
