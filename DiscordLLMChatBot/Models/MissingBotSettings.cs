namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// ボットの起動に必要で、未設定の項目（仕様 3.2・3.3）。複数を組み合わせて表す。
    /// </summary>
    [Flags]
    public enum MissingBotSettings
    {
        /// <summary>不足している設定はない（起動できる）。</summary>
        None = 0,

        /// <summary>Discord トークンが未設定、または復号できない。</summary>
        Token = 1,

        /// <summary>使用モデルが未選択。</summary>
        Model = 2,
    }
}
