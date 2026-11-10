using System.Globalization;
using System.Text.Json;
using OllamaLib.Models;

namespace DiscordLLMChatBot.Services.Tools
{
    /// <summary>
    /// LLM が使えるツール 1 つ（仕様 7.4）。組み込みのツール（仕様 7.4.3）は、これを実装して DI に登録する。
    /// </summary>
    public interface IChatTool
    {
        /// <summary>
        /// ツールの名前（LLM に渡す名前。権限の設定もこの名前で行う。仕様 7.5.1）。
        /// </summary>
        string Name { get; }

        /// <summary>
        /// LLM に渡すツールの定義を返す（名前は <see cref="Name"/> と同じにする）。
        /// </summary>
        /// <param name="culture">説明の言語（GUI の表示言語）</param>
        ToolDefinition GetDefinition(CultureInfo culture);

        /// <summary>
        /// ツールを実行し、LLM に返す結果を文字列で返す。
        /// 失敗した場合は例外を投げてよい（呼び出し側が、失敗した旨を結果として LLM に返す。仕様 7.4.1）。
        /// </summary>
        /// <param name="arguments">LLM が指定した引数（JSON のオブジェクト）</param>
        /// <param name="culture">結果の言語（GUI の表示言語）</param>
        /// <param name="cancellationToken">タイムアウト・ボットの停止による中断</param>
        Task<string> ExecuteAsync(JsonElement arguments, CultureInfo culture, CancellationToken cancellationToken);
    }
}
