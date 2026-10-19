namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// 権限を設定する対象の種類（仕様 7.5）。
    /// </summary>
    public enum FeatureKind
    {
        /// <summary>スラッシュコマンド。</summary>
        Command,

        /// <summary>LLM が使えるツール。</summary>
        Tool,
    }

    /// <summary>
    /// 使えるロールの範囲（仕様 7.5）。
    /// </summary>
    public enum PermissionRoleScope
    {
        /// <summary>すべての人が使える。</summary>
        Everyone,

        /// <summary>サーバーの管理者（Administrator 権限を持つ人）だけが使える。</summary>
        AdministratorsOnly,

        /// <summary><see cref="FeaturePermission.RoleIds"/> のロールのいずれかを持つ人だけが使える。</summary>
        SelectedRoles,
    }

    /// <summary>
    /// ツール 1 つ、またはコマンド 1 つの権限（仕様 7.5）。
    /// 設定ファイルに JSON で保存するため、値を保持するだけの可変のクラスにしている。
    /// </summary>
    public sealed class FeaturePermission
    {
        /// <summary>有効かどうか。無効のものは、ツールとして LLM に渡さず、コマンドとしても登録しない。</summary>
        public bool IsEnabled { get; set; }

        /// <summary>すべてのチャンネルで使えるかどうか。false の場合は <see cref="ChannelIds"/> のチャンネルだけで使える。</summary>
        public bool AllChannels { get; set; } = true;

        /// <summary>使えるチャンネルの ID（<see cref="AllChannels"/> が false のときに使う。スレッドは親チャンネルで判定する）。</summary>
        public List<ulong> ChannelIds { get; set; } = new List<ulong>();

        /// <summary>使えるロールの範囲。</summary>
        public PermissionRoleScope RoleScope { get; set; } = PermissionRoleScope.Everyone;

        /// <summary>使えるロールの ID（<see cref="RoleScope"/> が <see cref="PermissionRoleScope.SelectedRoles"/> のときに使う）。</summary>
        public List<ulong> RoleIds { get; set; } = new List<ulong>();

        /// <summary>DM で使えるかどうか（ツールのみ。コマンドは DM で使えない）。</summary>
        public bool AllowInDirectMessage { get; set; }

        /// <summary>
        /// 内容を複製する（一覧も別のインスタンスにする）。
        /// </summary>
        public FeaturePermission Clone() => new FeaturePermission
        {
            IsEnabled = IsEnabled,
            AllChannels = AllChannels,
            ChannelIds = new List<ulong>(ChannelIds ?? new List<ulong>()),
            RoleScope = RoleScope,
            RoleIds = new List<ulong>(RoleIds ?? new List<ulong>()),
            AllowInDirectMessage = AllowInDirectMessage,
        };
    }

    /// <summary>
    /// ツールとコマンドの権限の設定（仕様 7.5.1）。<see cref="AppConfig"/> の一部として JSON に永続化される。
    /// 保存していないツール・コマンドには既定値を使う（<see cref="Services.BuiltInPermissions"/>）。
    /// </summary>
    public sealed class PermissionSettingData
    {
        /// <summary>コマンド名ごとの権限。</summary>
        public Dictionary<string, FeaturePermission> Commands { get; set; } = new Dictionary<string, FeaturePermission>(StringComparer.Ordinal);

        /// <summary>ツール名ごとの権限。</summary>
        public Dictionary<string, FeaturePermission> Tools { get; set; } = new Dictionary<string, FeaturePermission>(StringComparer.Ordinal);
    }
}
