namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// モデルがツールに対応しているかどうかの確認と、その結果の一時的な記憶（仕様 7.4.1・7.4.2）。
    /// 応答の処理（スレッドプール）から同時に呼んでよい。
    /// </summary>
    public interface IModelCapabilityCache
    {
        /// <summary>
        /// モデルがツールに対応しているかどうかを返す。確認できなかった場合は false を返す（例外は投げない）。
        /// ただし、<paramref name="cancellationToken"/> による中断は <see cref="OperationCanceledException"/> のまま投げる。
        /// </summary>
        /// <param name="model">モデル名</param>
        /// <param name="cancellationToken">ボットの停止による中断</param>
        Task<bool> SupportsToolsAsync(string model, CancellationToken cancellationToken);
    }
}
