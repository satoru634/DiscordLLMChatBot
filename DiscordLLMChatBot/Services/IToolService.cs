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
        /// <summary>
        /// 本体に組み込まれている（またはプラグインが提供する）ツールの名前（組み込み、プラグインの順。それぞれ登録した順）。
        /// プラグインのものは、このアプリを起動してから一度でも起動したプラグインのもの（仕様 7.5.3）。
        /// </summary>
        IReadOnlyList<string> ToolNames { get; }

        /// <summary>
        /// <see cref="ToolNames"/> が変わりうるとき（プラグインが起動したときなど）に発生する。プラグインを動かしているスレッドから発生することがある。
        /// </summary>
        event EventHandler? ToolsChanged;

        /// <summary>
        /// 指定した場所・人が使えるツールを返す（組み込み、プラグインの順）。権限（仕様 7.5.2）を満たさないツールと、
        /// 動いていないプラグインのツールは含めない（仕様 7.6.4）。
        /// </summary>
        /// <param name="context">場所と使う人の情報</param>
        IReadOnlyList<IChatTool> GetAvailableTools(PermissionContext context);
    }
}
