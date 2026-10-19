using DiscordBotLib.Models;

namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// 権限の判定に使う、場所と使う人の情報（仕様 7.5.2）。
    /// </summary>
    /// <param name="GuildId">サーバー ID（DM の場合は null）</param>
    /// <param name="ChannelId">チャンネル ID（スレッドの場合はスレッドの ID）</param>
    /// <param name="ParentChannelId">スレッドの親チャンネルの ID（スレッドでない場合は null）</param>
    /// <param name="RoleIds">使う人が持っているロールの ID（@everyone を除く）</param>
    /// <param name="IsAdministrator">使う人がサーバーの管理者（Administrator 権限を持つ人）かどうか</param>
    public sealed record PermissionContext(
        ulong? GuildId, ulong ChannelId, ulong? ParentChannelId, IReadOnlyList<ulong> RoleIds, bool IsAdministrator)
    {
        /// <summary>DM かどうか。</summary>
        public bool IsDirectMessage => GuildId is null;

        /// <summary>チャンネルの判定に使う ID（スレッドの場合は親チャンネル）。</summary>
        public ulong EffectiveChannelId => ParentChannelId ?? ChannelId;

        /// <summary>受信したメッセージから作る。</summary>
        public static PermissionContext From(IIncomingMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            ulong? guildId = message.IsDirectMessage ? null : message.GuildId;
            return new PermissionContext(guildId, message.ChannelId, message.ParentChannelId, message.AuthorRoleIds, message.IsAuthorAdministrator);
        }

        /// <summary>受信したスラッシュコマンドから作る。</summary>
        public static PermissionContext From(ISlashCommandContext command)
        {
            ArgumentNullException.ThrowIfNull(command);
            return new PermissionContext(command.GuildId, command.ChannelId, command.ParentChannelId, command.UserRoleIds, command.IsUserAdministrator);
        }

        /// <summary>オートコンプリートの問い合わせから作る。</summary>
        public static PermissionContext From(IAutocompleteContext request)
        {
            ArgumentNullException.ThrowIfNull(request);
            return new PermissionContext(request.GuildId, request.ChannelId, request.ParentChannelId, request.UserRoleIds, request.IsUserAdministrator);
        }
    }
}
