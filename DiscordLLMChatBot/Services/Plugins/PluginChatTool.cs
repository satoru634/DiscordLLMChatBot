using System.Globalization;
using System.Text.Json;
using DiscordLLMChatBot.Resources;
using DiscordLLMChatBot.Services.Tools;
using McpHostLib.Models;
using McpHostLib.Services;
using OllamaLib.Models;

namespace DiscordLLMChatBot.Services.Plugins
{
    /// <summary>
    /// プラグインのツール 1 つを、LLM が使えるツール（<see cref="IChatTool"/>）として扱う（仕様 7.4・7.6.4）。
    /// </summary>
    public sealed class PluginChatTool : IChatTool
    {
        private readonly IPluginHost _host;
        private readonly PluginTool _tool;

        /// <param name="host">プラグインの管理</param>
        /// <param name="pluginId">プラグインの id</param>
        /// <param name="tool">プラグインが公開したツール</param>
        public PluginChatTool(IPluginHost host, string pluginId, PluginTool tool)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            PluginId = pluginId ?? throw new ArgumentNullException(nameof(pluginId));
            _tool = tool ?? throw new ArgumentNullException(nameof(tool));
            Name = GetToolName(pluginId, tool.Name);
        }

        /// <summary>LLM に渡す名前（<c>&lt;プラグインの id&gt;__&lt;ツール名&gt;</c>。仕様 7.6.4）。</summary>
        public string Name { get; }

        /// <summary>プラグインの id。</summary>
        public string PluginId { get; }

        /// <summary>プラグインの中でのツールの名前。</summary>
        public string ToolName => _tool.Name;

        /// <summary>プラグインが公開したツール（説明・引数の型）。</summary>
        public PluginTool Tool => _tool;

        /// <summary>
        /// LLM に渡すツールの名前を作る。プラグインの id の <c>.</c> と <c>-</c> を <c>_</c> に置き換え、<c>__</c> でツール名とつなぐ（仕様 7.6.4）。
        /// </summary>
        /// <param name="pluginId">プラグインの id</param>
        /// <param name="toolName">プラグインの中でのツールの名前（そのまま使う）</param>
        public static string GetToolName(string pluginId, string toolName)
        {
            ArgumentNullException.ThrowIfNull(pluginId);
            ArgumentNullException.ThrowIfNull(toolName);
            return pluginId.Replace('.', '_').Replace('-', '_') + "__" + toolName;
        }

        /// <inheritdoc />
        public ToolDefinition GetDefinition(CultureInfo culture)
            => new ToolDefinition(Name, _tool.Description, _tool.InputSchema);

        /// <inheritdoc />
        /// <exception cref="PluginToolFailedException">ツールが失敗を返した（<c>isError</c>）場合</exception>
        public async Task<string> ExecuteAsync(JsonElement arguments, CultureInfo culture, CancellationToken cancellationToken)
        {
            PluginToolResult result = await _host.CallToolAsync(PluginId, _tool.Name, arguments, cancellationToken);
            if (result.IsError)
            {
                // 失敗の旨と本文を LLM に返す（仕様 7.4.1・7.6.5）
                throw new PluginToolFailedException(result.Text, culture);
            }

            return result.Text;
        }
    }

    /// <summary>
    /// プラグインのツールが失敗を返した（MCP の <c>isError</c>）ことを表す例外。メッセージはツールが返した本文（仕様 7.6.5）。
    /// </summary>
    public sealed class PluginToolFailedException : Exception
    {
        /// <param name="text">ツールが返した本文</param>
        /// <param name="culture">本文が空の場合に代わりに使う文言の言語</param>
        public PluginToolFailedException(string? text, CultureInfo culture)
            : base(string.IsNullOrWhiteSpace(text) ? Strings.Get("Plugin_ToolReturnedErrorWithoutText", culture) : text)
        {
            ResultText = text ?? string.Empty;
        }

        /// <summary>ツールが返した本文（空のこともある）。</summary>
        public string ResultText { get; }
    }
}
