namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// ログの種別（仕様 4.1）。
    /// </summary>
    public enum BotLogKind
    {
        /// <summary>応答対象の発言を受け取った。</summary>
        Received,

        /// <summary>応答を送信した。</summary>
        Response,

        /// <summary>応答の生成・送信、ボットのログインなどに失敗した。</summary>
        Error,

        /// <summary>ボットの起動・停止・接続・切断、ログの削除など。</summary>
        System,

        /// <summary>ツールを実行した（仕様 7.7）。</summary>
        Tool,
    }
}
