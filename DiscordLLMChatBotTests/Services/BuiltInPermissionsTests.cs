using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;

namespace DiscordLLMChatBotTests.Services
{
    /// <summary>
    /// 組み込みのツール・コマンドの権限の既定値（仕様 7.5.1）のテスト。
    /// </summary>
    public class BuiltInPermissionsTests
    {
        [Theory]
        [InlineData("reset")]
        [InlineData("preset")]
        [InlineData("tools")]
        public void GetDefault_EveryoneCommands(string name)
        {
            FeaturePermission permission = BuiltInPermissions.GetDefault(FeatureKind.Command, name);

            Assert.True(permission.IsEnabled);
            Assert.True(permission.AllChannels);
            Assert.Equal(PermissionRoleScope.Everyone, permission.RoleScope);
        }

        [Fact]
        public void GetDefault_ModelCommand_AdministratorsOnly()
        {
            FeaturePermission permission = BuiltInPermissions.GetDefault(FeatureKind.Command, "model");

            Assert.True(permission.IsEnabled);
            Assert.True(permission.AllChannels);
            Assert.Equal(PermissionRoleScope.AdministratorsOnly, permission.RoleScope);
        }

        [Fact]
        public void GetDefault_CurrentTimeTool_EnabledAndAllowedInDirectMessage()
        {
            FeaturePermission permission = BuiltInPermissions.GetDefault(FeatureKind.Tool, "get_current_time");

            Assert.True(permission.IsEnabled);
            Assert.True(permission.AllChannels);
            Assert.Equal(PermissionRoleScope.Everyone, permission.RoleScope);
            Assert.True(permission.AllowInDirectMessage);
        }

        [Theory]
        [InlineData(FeatureKind.Command, "weather")]
        [InlineData(FeatureKind.Tool, "example_weather__get_weather")]
        [InlineData(FeatureKind.Tool, "reset")]
        [InlineData(FeatureKind.Command, "get_current_time")]
        [InlineData(FeatureKind.Command, "Reset")]
        public void GetDefault_Others_Disabled(FeatureKind kind, string name)
        {
            FeaturePermission permission = BuiltInPermissions.GetDefault(kind, name);

            Assert.False(permission.IsEnabled);
            Assert.True(permission.AllChannels);
            Assert.Equal(PermissionRoleScope.Everyone, permission.RoleScope);
            Assert.False(permission.AllowInDirectMessage);
        }

        [Fact]
        public void GetDefault_ReturnsNewInstanceEachTime()
        {
            FeaturePermission first = BuiltInPermissions.GetDefault(FeatureKind.Command, "reset");
            first.IsEnabled = false;

            Assert.True(BuiltInPermissions.GetDefault(FeatureKind.Command, "reset").IsEnabled);
        }

        [Theory]
        [InlineData(FeatureKind.Command, "reset", true)]
        [InlineData(FeatureKind.Command, "preset", true)]
        [InlineData(FeatureKind.Command, "model", true)]
        [InlineData(FeatureKind.Command, "tools", true)]
        [InlineData(FeatureKind.Tool, "get_current_time", true)]
        [InlineData(FeatureKind.Command, "weather", false)]
        [InlineData(FeatureKind.Tool, "reset", false)]
        public void IsBuiltIn(FeatureKind kind, string name, bool expected)
        {
            Assert.Equal(expected, BuiltInPermissions.IsBuiltIn(kind, name));
        }
    }
}
