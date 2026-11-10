using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services.Tools;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// LLM が使えるツールの一覧と、権限による絞り込み（仕様 7.4・7.5）。
    /// 応答の処理（スレッドプール）から同時に呼んでよい。
    /// </summary>
    public interface IToolService
    {
        /// <summary>本体に組み込まれている（またはプラグインが提供する）ツールの名前（登録した順）。</summary>
        IReadOnlyList<string> ToolNames { get; }

        /// <summary>
        /// 指定した場所・人が使えるツールを返す（登録した順）。権限（仕様 7.5.2）を満たさないツールは含めない。
        /// </summary>
        /// <param name="context">場所と使う人の情報</param>
        IReadOnlyList<IChatTool> GetAvailableTools(PermissionContext context);
    }
}
