using OllamaLib.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// チャンネル（DM は DM チャンネル）単位の会話履歴をメモリ上に保持する（仕様 2.3）。
    /// 複数のスレッドから同時に呼んでもよい。
    /// </summary>
    public interface IConversationHistoryStore
    {
        /// <summary>
        /// 指定したチャンネルの会話履歴のうち、直近 <paramref name="maxCount"/> 件を古い順に返す。
        /// 返したリストは呼び出し時点のコピーで、その後の追加・削除の影響を受けない。
        /// </summary>
        /// <param name="channelId">チャンネル ID</param>
        /// <param name="maxCount">取得する最大件数（<see cref="ConversationHistoryStore.MinMaxCount"/>〜<see cref="ConversationHistoryStore.MaxMaxCount"/>）</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxCount"/> が範囲外の場合</exception>
        IReadOnlyList<ChatMessage> GetHistory(ulong channelId, int maxCount);

        /// <summary>
        /// ユーザーの発言とボットの応答の組を、会話履歴の末尾に追加する。
        /// 追加後、保持件数が <paramref name="maxCount"/> を超えた分は古いものから捨てる。
        /// 応答の生成に成功したときだけ呼ぶこと（失敗した発言は履歴に入れない）。
        /// </summary>
        /// <param name="channelId">チャンネル ID</param>
        /// <param name="userMessage">ユーザーの発言（役割は <see cref="ChatRole.User"/>）</param>
        /// <param name="assistantMessage">ボットの応答（役割は <see cref="ChatRole.Assistant"/>）</param>
        /// <param name="maxCount">保持する最大件数（発言と応答をそれぞれ 1 件と数える）</param>
        /// <exception cref="ArgumentException">役割が正しくない場合</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxCount"/> が範囲外の場合</exception>
        void AddExchange(ulong channelId, ChatMessage userMessage, ChatMessage assistantMessage, int maxCount);

        /// <summary>
        /// 指定したチャンネルの会話履歴を消去する。
        /// </summary>
        void Clear(ulong channelId);

        /// <summary>
        /// すべてのチャンネルの会話履歴を消去する。
        /// </summary>
        void ClearAll();
    }
}
