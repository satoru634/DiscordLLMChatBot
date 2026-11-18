using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services.Tools;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="IToolService"/> の実装。DI に登録したツール（組み込み）と、プラグインのツール（<see cref="IPluginService"/>）を、
    /// 権限（<see cref="IPermissionService"/>）で絞り込んで返す。
    /// </summary>
    public sealed class ToolService : IToolService
    {
        private readonly IReadOnlyList<IChatTool> _tools;
        private readonly IPermissionService _permissionService;
        private readonly IPluginService? _pluginService;

        /// <inheritdoc />
        public event EventHandler? ToolsChanged;

        /// <summary>
        /// ツールと権限のサービスを指定して初期化する。名前が重なるツールは、先に登録したもの（組み込みのもの）だけを使う。
        /// </summary>
        /// <param name="tools">組み込みのツール（登録した順）</param>
        /// <param name="permissionService">権限</param>
        /// <param name="pluginService">プラグイン（null の場合は、組み込みのツールだけを使う）</param>
        public ToolService(IEnumerable<IChatTool> tools, IPermissionService permissionService, IPluginService? pluginService = null)
        {
            ArgumentNullException.ThrowIfNull(tools);
            ArgumentNullException.ThrowIfNull(permissionService);

            _tools = Distinct(tools);
            _permissionService = permissionService;
            _pluginService = pluginService;
            if (_pluginService != null)
            {
                _pluginService.PluginsChanged += (_, _) => ToolsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<string> ToolNames
            => Distinct(_tools.Concat(_pluginService?.GetKnownTools() ?? Array.Empty<IChatTool>())).Select(t => t.Name).ToArray();

        /// <inheritdoc />
        public IReadOnlyList<IChatTool> GetAvailableTools(PermissionContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            IEnumerable<IChatTool> tools = _tools.Concat(_pluginService?.GetRunningTools() ?? Array.Empty<IChatTool>());
            return Distinct(tools).Where(t => _permissionService.IsAllowed(FeatureKind.Tool, t.Name, context)).ToArray();
        }

        /// <summary>名前のないツールを除き、名前が重なるツールは先のものだけを残す。</summary>
        private static IReadOnlyList<IChatTool> Distinct(IEnumerable<IChatTool> tools)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            return tools.Where(t => !string.IsNullOrWhiteSpace(t.Name) && names.Add(t.Name)).ToArray();
        }
    }
}
