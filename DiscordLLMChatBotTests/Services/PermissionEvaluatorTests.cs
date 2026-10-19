using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;

namespace DiscordLLMChatBotTests.Services
{
    /// <summary>
    /// 権限の判定（仕様 7.5.2）のテスト。
    /// </summary>
    public class PermissionEvaluatorTests
    {
        private const ulong Guild = 10;
        private const ulong Channel = 100;
        private const ulong OtherChannel = 101;
        private const ulong Thread = 200;
        private const ulong Role = 1;
        private const ulong OtherRole = 2;

        private static PermissionContext InGuild(
            ulong channelId = Channel, ulong? parentChannelId = null, ulong[]? roles = null, bool isAdministrator = false)
            => new PermissionContext(Guild, channelId, parentChannelId, roles ?? Array.Empty<ulong>(), isAdministrator);

        private static PermissionContext InDirectMessage()
            => new PermissionContext(null, 300, null, Array.Empty<ulong>(), false);

        private static FeaturePermission Enabled() => new FeaturePermission { IsEnabled = true };

        // ── 有効・無効 ─────────────────────────────────────────────────────

        [Theory]
        [InlineData(FeatureKind.Command)]
        [InlineData(FeatureKind.Tool)]
        public void Enabled_AllChannels_Everyone_Allowed(FeatureKind kind)
        {
            Assert.True(PermissionEvaluator.IsAllowed(Enabled(), kind, InGuild()));
        }

        [Theory]
        [InlineData(FeatureKind.Command)]
        [InlineData(FeatureKind.Tool)]
        public void Disabled_NotAllowed(FeatureKind kind)
        {
            FeaturePermission permission = new FeaturePermission { IsEnabled = false, AllowInDirectMessage = true };

            Assert.False(PermissionEvaluator.IsAllowed(permission, kind, InGuild(isAdministrator: true)));
            Assert.False(PermissionEvaluator.IsAllowed(permission, kind, InDirectMessage()));
        }

        // ── DM ─────────────────────────────────────────────────────────────

        [Fact]
        public void DirectMessage_Command_NeverAllowed()
        {
            FeaturePermission permission = Enabled();
            permission.AllowInDirectMessage = true;

            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InDirectMessage()));
        }

        [Fact]
        public void DirectMessage_Tool_FollowsAllowInDirectMessage()
        {
            FeaturePermission allowed = Enabled();
            allowed.AllowInDirectMessage = true;
            FeaturePermission notAllowed = Enabled();

            Assert.True(PermissionEvaluator.IsAllowed(allowed, FeatureKind.Tool, InDirectMessage()));
            Assert.False(PermissionEvaluator.IsAllowed(notAllowed, FeatureKind.Tool, InDirectMessage()));
        }

        [Fact]
        public void DirectMessage_Tool_IgnoresChannelAndRoleConditions()
        {
            FeaturePermission permission = new FeaturePermission
            {
                IsEnabled = true,
                AllowInDirectMessage = true,
                AllChannels = false,
                ChannelIds = new List<ulong> { Channel },
                RoleScope = PermissionRoleScope.AdministratorsOnly,
            };

            Assert.True(PermissionEvaluator.IsAllowed(permission, FeatureKind.Tool, InDirectMessage()));
        }

        // ── チャンネル ─────────────────────────────────────────────────────

        [Fact]
        public void SelectedChannels_ListedChannel_Allowed()
        {
            FeaturePermission permission = Enabled();
            permission.AllChannels = false;
            permission.ChannelIds = new List<ulong> { Channel };

            Assert.True(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild(Channel)));
            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild(OtherChannel)));
        }

        [Fact]
        public void SelectedChannels_Thread_FollowsParentChannel()
        {
            FeaturePermission permission = Enabled();
            permission.AllChannels = false;
            permission.ChannelIds = new List<ulong> { Channel };

            Assert.True(PermissionEvaluator.IsAllowed(permission, FeatureKind.Tool, InGuild(Thread, parentChannelId: Channel)));
            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Tool, InGuild(Thread, parentChannelId: OtherChannel)));
        }

        [Fact]
        public void SelectedChannels_ThreadIdItselfListed_NotAllowed()
        {
            // スレッド自身ではなく親チャンネルで判定する
            FeaturePermission permission = Enabled();
            permission.AllChannels = false;
            permission.ChannelIds = new List<ulong> { Thread };

            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Tool, InGuild(Thread, parentChannelId: OtherChannel)));
        }

        [Fact]
        public void SelectedChannels_EmptyList_NotAllowed()
        {
            FeaturePermission permission = Enabled();
            permission.AllChannels = false;

            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild()));
        }

        [Fact]
        public void SelectedChannels_NullList_NotAllowed()
        {
            FeaturePermission permission = Enabled();
            permission.AllChannels = false;
            permission.ChannelIds = null!;

            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild()));
        }

        // ── ロール ─────────────────────────────────────────────────────────

        [Fact]
        public void AdministratorsOnly_OnlyAdministrator()
        {
            FeaturePermission permission = Enabled();
            permission.RoleScope = PermissionRoleScope.AdministratorsOnly;

            Assert.True(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild(isAdministrator: true)));
            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild(roles: new[] { Role })));
        }

        [Fact]
        public void SelectedRoles_AnyListedRole_Allowed()
        {
            FeaturePermission permission = Enabled();
            permission.RoleScope = PermissionRoleScope.SelectedRoles;
            permission.RoleIds = new List<ulong> { Role, 99 };

            Assert.True(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild(roles: new[] { OtherRole, Role })));
            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild(roles: new[] { OtherRole })));
            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild()));
        }

        [Fact]
        public void SelectedRoles_AdministratorWithoutRole_NotAllowed()
        {
            FeaturePermission permission = Enabled();
            permission.RoleScope = PermissionRoleScope.SelectedRoles;
            permission.RoleIds = new List<ulong> { Role };

            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild(isAdministrator: true)));
        }

        [Fact]
        public void SelectedRoles_EmptyList_NotAllowed()
        {
            FeaturePermission permission = Enabled();
            permission.RoleScope = PermissionRoleScope.SelectedRoles;

            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild(roles: new[] { Role }, isAdministrator: true)));
        }

        [Fact]
        public void UnknownRoleScope_NotAllowed()
        {
            FeaturePermission permission = Enabled();
            permission.RoleScope = (PermissionRoleScope)99;

            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Command, InGuild(isAdministrator: true)));
        }

        // ── 組み合わせ ─────────────────────────────────────────────────────

        [Fact]
        public void ChannelAndRole_BothRequired()
        {
            FeaturePermission permission = new FeaturePermission
            {
                IsEnabled = true,
                AllChannels = false,
                ChannelIds = new List<ulong> { Channel },
                RoleScope = PermissionRoleScope.SelectedRoles,
                RoleIds = new List<ulong> { Role },
            };

            Assert.True(PermissionEvaluator.IsAllowed(permission, FeatureKind.Tool, InGuild(Channel, roles: new[] { Role })));
            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Tool, InGuild(OtherChannel, roles: new[] { Role })));
            Assert.False(PermissionEvaluator.IsAllowed(permission, FeatureKind.Tool, InGuild(Channel, roles: new[] { OtherRole })));
        }

        [Fact]
        public void Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => PermissionEvaluator.IsAllowed(null!, FeatureKind.Tool, InGuild()));
            Assert.Throws<ArgumentNullException>(() => PermissionEvaluator.IsAllowed(Enabled(), FeatureKind.Tool, null!));
        }
    }
}
