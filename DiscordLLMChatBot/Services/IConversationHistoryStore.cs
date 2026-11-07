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
        /// 指定したチャンネルの会話履歴の版を返す。履歴を消去する（<see cref="Clear"/> / <see cref="ClearAll"/>）たびに変わる。
        /// 応答の生成を始める時点で取得し、<see cref="AddExchange"/> に渡すことで、生成中に履歴が消去された場合に追加しないようにする（仕様 7.2.2 の <c>/reset</c>）。
        /// </summary>
        /// <param name="channelId">チャンネル ID</param>
        long GetVersion(ulong channelId);

        /// <summary>
        /// ユーザーの発言とボットの応答の組を、会話履歴の末尾に追加する。
        /// 追加後、保持件数が <paramref name="maxCount"/> を超えた分は古いものから捨てる。
        /// 応答の生成に成功したときだけ呼ぶこと（失敗した発言は履歴に入れない）。
        /// <paramref name="expectedVersion"/> を指定した場合、履歴の版がそれと異なれば（途中で消去されていれば）追加しない。
        /// </summary>
        /// <param name="channelId">チャンネル ID</param>
        /// <param name="userMessage">ユーザーの発言（役割は <see cref="ChatRole.User"/>）</param>
        /// <param name="assistantMessage">ボットの応答（役割は <see cref="ChatRole.Assistant"/>）</param>
        /// <param name="maxCount">保持する最大件数（発言と応答をそれぞれ 1 件と数える）</param>
        /// <param name="expectedVersion">応答の生成を始めた時点の履歴の版（<see cref="GetVersion"/>。null の場合は確認しない）</param>
        /// <returns>追加した場合は true、履歴が消去されていたため追加しなかった場合は false</returns>
        /// <exception cref="ArgumentException">役割が正しくない場合</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxCount"/> が範囲外の場合</exception>
        bool AddExchange(ulong channelId, ChatMessage userMessage, ChatMessage assistantMessage, int maxCount, long? expectedVersion = null);

        /// <summary>
        /// 指定したチャンネルの会話履歴を消去する。
        /// </summary>
        void Clear(ulong channelId);

        /// <summary>
        /// すべてのチャンネルの会話履歴を消去する。
        /// </summary>
        void ClearAll();

        /// <summary>
        /// 指定したチャンネル以外の、すべてのチャンネルの会話履歴を消去する（既定のプリセットを変えたとき。仕様 7.3.2）。
        /// </summary>
        /// <param name="keepChannelIds">履歴を残すチャンネルの ID</param>
        void ClearAllExcept(IReadOnlyCollection<ulong> keepChannelIds);
    }
}
