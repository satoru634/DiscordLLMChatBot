using System.Globalization;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// ボットの起動・停止と状態管理、アプリ起動時の処理（古いログの削除・自動起動）を行う（仕様 3.2・3.3・4.3）。
    /// </summary>
    public interface IBotControlService
    {
        /// <summary>ボットの状態。</summary>
        BotConnectionState State { get; }

        /// <summary>ボットのユーザー名（稼働中のみ）。</summary>
        string? BotUserName { get; }

        /// <summary>
        /// アプリを終了する前にボットの停止が必要かどうか（停止中・エラー以外の状態のとき true。仕様 3.2）。
        /// </summary>
        bool IsStopRequiredBeforeExit { get; }

        /// <summary>
        /// ボットの状態が変化したときに発生する。UI スレッド以外から発生することがある。
        /// </summary>
        event EventHandler<BotConnectionStateChangedEventArgs>? StateChanged;

        /// <summary>
        /// ボットの起動に必要で、未設定の項目を返す（起動ボタンの有効・無効の判定と、不足している設定の表示に使う）。
        /// 保存されている Discord トークンを復号できない場合も、トークンが未設定として扱う（仕様 3.5）。
        /// </summary>
        MissingBotSettings GetMissingSettings();

        /// <summary>
        /// 未設定の項目の名前を、指定した言語で「、」区切りなどにつないで返す（例: 「Discord トークン、使用モデル」）。
        /// </summary>
        /// <param name="missing">未設定の項目</param>
        /// <param name="culture">言語</param>
        string FormatMissingSettings(MissingBotSettings missing, CultureInfo culture);

        /// <summary>
        /// ボットを起動する。接続の完了は <see cref="StateChanged"/> で通知する。
        /// </summary>
        /// <exception cref="InvalidOperationException">必要な設定がない、Ollama の URL が正しくない、すでに起動している場合</exception>
        /// <exception cref="DiscordBotLib.DiscordBotException">Discord へのログインに失敗した場合（ログには記録済み）</exception>
        Task StartAsync();

        /// <summary>
        /// ボットを停止する。応答を生成中の処理は中断し、Discord には何も送らない（仕様 3.2）。停止中のときは何もしない。
        /// </summary>
        Task StopAsync();

        /// <summary>
        /// ライブラリ（DiscordBotLib・OllamaLib）が返す例外メッセージの言語を変更する（仕様 2.8）。
        /// GUI の表示言語を切り替えたときに呼ぶ。
        /// </summary>
        void UpdateCulture(CultureInfo culture);

        /// <summary>
        /// アプリ起動時の処理を行う。保持期間を過ぎたログを削除し（仕様 4.3）、自動起動が有効なら起動する（仕様 3.3）。
        /// 例外は外に出さない（ログに記録する）。
        /// </summary>
        Task RunStartupAsync();

        /// <summary>
        /// ボットが参加しているサーバー（チャンネル・ロールを含む）の一覧を返す。稼働中でない場合は空の一覧を返す（仕様 7.5.3）。
        /// </summary>
        IReadOnlyList<GuildInfo> GetGuilds();

        /// <summary>
        /// 稼働中に、<see cref="GetGuilds"/> が返すサーバーの一覧が変わったときに発生する（Discord.Net のスレッドから発生する。仕様 7.2.1）。
        /// </summary>
        event EventHandler? GuildsChanged;
    }
}
