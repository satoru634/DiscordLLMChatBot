using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// ツール・コマンドを使えるかどうかを判定する（仕様 7.5.2）。
    /// </summary>
    public static class PermissionEvaluator
    {
        /// <summary>
        /// 権限の条件をすべて満たしているかどうかを返す。
        /// </summary>
        /// <param name="permission">ツール・コマンドの権限</param>
        /// <param name="kind">ツールかコマンドか</param>
        /// <param name="context">場所と使う人の情報</param>
        public static bool IsAllowed(FeaturePermission permission, FeatureKind kind, PermissionContext context)
        {
            ArgumentNullException.ThrowIfNull(permission);
            ArgumentNullException.ThrowIfNull(context);

            if (!permission.IsEnabled)
            {
                return false;
            }

            // DM: コマンドは使えない。ツールは「DM で使えるか」だけで決める
            if (context.IsDirectMessage)
            {
                return kind == FeatureKind.Tool && permission.AllowInDirectMessage;
            }

            return IsChannelAllowed(permission, context) && IsRoleAllowed(permission, context);
        }

        private static bool IsChannelAllowed(FeaturePermission permission, PermissionContext context)
        {
            if (permission.AllChannels)
            {
                return true;
            }

            // スレッドは親チャンネルの設定に従う
            return permission.ChannelIds?.Contains(context.EffectiveChannelId) ?? false;
        }

        private static bool IsRoleAllowed(FeaturePermission permission, PermissionContext context)
        {
            return permission.RoleScope switch
            {
                PermissionRoleScope.Everyone => true,
                PermissionRoleScope.AdministratorsOnly => context.IsAdministrator,
                PermissionRoleScope.SelectedRoles => permission.RoleIds is { Count: > 0 } roleIds
                    && context.RoleIds.Any(roleIds.Contains),
                _ => false,
            };
        }
    }
}
