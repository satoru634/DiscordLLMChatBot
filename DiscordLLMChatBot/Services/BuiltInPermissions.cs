using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// 組み込みのツール・コマンドの名前と、権限の既定値（仕様 7.2.2・7.4.3・7.5.1）。
    /// </summary>
    public static class BuiltInPermissions
    {
        /// <summary>会話履歴を消去するコマンド。</summary>
        public const string ResetCommand = "reset";

        /// <summary>プリセットを表示・切り替えるコマンド。</summary>
        public const string PresetCommand = "preset";

        /// <summary>使用モデルを表示・変更するコマンド。</summary>
        public const string ModelCommand = "model";

        /// <summary>使えるツールの一覧を表示するコマンド。</summary>
        public const string ToolsCommand = "tools";

        /// <summary>組み込みコマンドの名前（登録の順。プラグインのコマンドには使えない。仕様 7.2.3）。</summary>
        public static readonly IReadOnlyList<string> CommandNames = new[] { ResetCommand, PresetCommand, ModelCommand, ToolsCommand };

        /// <summary>現在の日時を返すツール。</summary>
        public const string CurrentTimeTool = "get_current_time";

        /// <summary>
        /// 権限の既定値を返す。組み込みでないもの（プラグインのツール・コマンドなど）は無効にする（仕様 7.5）。
        /// 毎回新しいインスタンスを返す。
        /// </summary>
        /// <param name="kind">ツールかコマンドか</param>
        /// <param name="name">ツール名・コマンド名</param>
        public static FeaturePermission GetDefault(FeatureKind kind, string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            return (kind, name) switch
            {
                (FeatureKind.Command, ResetCommand or PresetCommand or ToolsCommand) => new FeaturePermission { IsEnabled = true },
                (FeatureKind.Command, ModelCommand) => new FeaturePermission { IsEnabled = true, RoleScope = PermissionRoleScope.AdministratorsOnly },
                (FeatureKind.Tool, CurrentTimeTool) => new FeaturePermission { IsEnabled = true, AllowInDirectMessage = true },
                _ => new FeaturePermission { IsEnabled = false },
            };
        }

        /// <summary>組み込みかどうか。</summary>
        public static bool IsBuiltIn(FeatureKind kind, string name) => (kind, name) switch
        {
            (FeatureKind.Command, ResetCommand or PresetCommand or ModelCommand or ToolsCommand) => true,
            (FeatureKind.Tool, CurrentTimeTool) => true,
            _ => false,
        };
    }
}
