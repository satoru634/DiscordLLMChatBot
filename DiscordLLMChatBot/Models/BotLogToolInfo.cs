namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// ツールの呼び出し元（仕様 7.7）。
    /// </summary>
    public enum ToolCaller
    {
        /// <summary>LLM からの呼び出し。</summary>
        Llm,

        /// <summary>スラッシュコマンドからの実行（プラグインのコマンド。仕様 7.2.3）。</summary>
        Command,
    }

    /// <summary>
    /// 種別「ツール」のログに付ける、ツールの実行の情報（仕様 7.7）。
    /// </summary>
    /// <param name="Name">実行したツールの名前</param>
    /// <param name="Caller">呼び出し元</param>
    /// <param name="Arguments">引数の JSON（長い場合は切り詰めたもの）</param>
    /// <param name="Succeeded">成功したかどうか（タイムアウトは失敗）</param>
    /// <param name="DurationMs">所要時間（ミリ秒）</param>
    public sealed record BotLogToolInfo(
        string Name,
        ToolCaller Caller,
        string Arguments,
        bool Succeeded,
        long DurationMs);
}
