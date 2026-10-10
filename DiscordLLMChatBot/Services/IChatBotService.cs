using DiscordBotLib.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// 受信した発言に対して Ollama に問い合わせ、Discord に返信する流れを制御する（仕様 2.4〜2.8）。
    /// </summary>
    public interface IChatBotService
    {
        /// <summary>
        /// 応答対象の発言を処理待ちに追加する。すぐに戻り、処理はバックグラウンドで行う。
        /// 同じチャンネルの発言は追加した順に 1 件ずつ、別のチャンネルの発言は並行して処理する（仕様 2.7）。
        /// Discord の受信イベントから直接呼んでよい。
        /// </summary>
        /// <param name="message">受信した発言</param>
        void Enqueue(IIncomingMessage message);

        /// <summary>
        /// 処理中・処理待ちのすべての発言の処理を中断する。中断した発言には何も返信せず、会話履歴にも追加しない（仕様 3.2）。
        /// 呼び出し後に追加した発言は、通常どおり処理する。
        /// </summary>
        void CancelAll();

        /// <summary>
        /// 現時点で処理中・処理待ちの発言の処理がすべて終わるまで待つ。
        /// </summary>
        Task WhenIdleAsync();
    }
}
