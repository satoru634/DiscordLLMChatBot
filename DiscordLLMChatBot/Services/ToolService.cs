using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services.Tools;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="IToolService"/> の実装。DI に登録したツールを、権限（<see cref="IPermissionService"/>）で絞り込んで返す。
    /// </summary>
    public sealed class ToolService : IToolService
    {
        private readonly IReadOnlyList<IChatTool> _tools;
        private readonly IPermissionService _permissionService;

        /// <summary>
        /// ツールと権限のサービスを指定して初期化する。名前が重なるツールは、先に登録したものだけを使う。
        /// </summary>
        /// <param name="tools">ツール（登録した順）</param>
        /// <param name="permissionService">権限</param>
        public ToolService(IEnumerable<IChatTool> tools, IPermissionService permissionService)
        {
            ArgumentNullException.ThrowIfNull(tools);
            ArgumentNullException.ThrowIfNull(permissionService);

            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            _tools = tools.Where(t => !string.IsNullOrWhiteSpace(t.Name) && names.Add(t.Name)).ToArray();
            _permissionService = permissionService;
            ToolNames = _tools.Select(t => t.Name).ToArray();
        }

        /// <inheritdoc />
        public IReadOnlyList<string> ToolNames { get; }

        /// <inheritdoc />
        public IReadOnlyList<IChatTool> GetAvailableTools(PermissionContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return _tools.Where(t => _permissionService.IsAllowed(FeatureKind.Tool, t.Name, context)).ToArray();
        }
    }
}
