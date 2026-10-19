using System.IO;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBotTests.Models
{
    public class FeaturePermissionTests : IDisposable
    {
        private readonly string _tempDir;

        public FeaturePermissionTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        [Fact]
        public void Constructor_DefaultValues()
        {
            FeaturePermission permission = new FeaturePermission();

            Assert.False(permission.IsEnabled);
            Assert.True(permission.AllChannels);
            Assert.Empty(permission.ChannelIds);
            Assert.Equal(PermissionRoleScope.Everyone, permission.RoleScope);
            Assert.Empty(permission.RoleIds);
            Assert.False(permission.AllowInDirectMessage);
        }

        [Fact]
        public void Clone_CopiesValuesAndLists()
        {
            FeaturePermission original = new FeaturePermission
            {
                IsEnabled = true,
                AllChannels = false,
                ChannelIds = new List<ulong> { 1, 2 },
                RoleScope = PermissionRoleScope.SelectedRoles,
                RoleIds = new List<ulong> { 3 },
                AllowInDirectMessage = true,
            };

            FeaturePermission clone = original.Clone();
            original.ChannelIds.Add(9);
            original.RoleIds.Clear();

            Assert.True(clone.IsEnabled);
            Assert.False(clone.AllChannels);
            Assert.Equal(new ulong[] { 1, 2 }, clone.ChannelIds);
            Assert.Equal(PermissionRoleScope.SelectedRoles, clone.RoleScope);
            Assert.Equal(new ulong[] { 3 }, clone.RoleIds);
            Assert.True(clone.AllowInDirectMessage);
        }

        [Fact]
        public void Clone_NullLists_BecomeEmpty()
        {
            FeaturePermission original = new FeaturePermission { ChannelIds = null!, RoleIds = null! };

            FeaturePermission clone = original.Clone();

            Assert.Empty(clone.ChannelIds);
            Assert.Empty(clone.RoleIds);
        }

        [Fact]
        public void AppConfig_Constructor_PermissionSetting_IsEmpty()
        {
            AppConfig config = new AppConfig();

            Assert.Empty(config.PermissionSetting.Commands);
            Assert.Empty(config.PermissionSetting.Tools);
        }

        [Fact]
        public void SaveAndLoad_RoundTrip()
        {
            string path = Path.Combine(_tempDir, "setting.json");
            Setting<AppConfig> setting = new Setting<AppConfig>(path, onLoad: false);
            setting.Data.PermissionSetting.Commands["model"] = new FeaturePermission
            {
                IsEnabled = true,
                AllChannels = false,
                ChannelIds = new List<ulong> { 1234567890123456789 },
                RoleScope = PermissionRoleScope.SelectedRoles,
                RoleIds = new List<ulong> { 18446744073709551615 },
            };
            setting.Data.PermissionSetting.Tools["get_current_time"] = new FeaturePermission { IsEnabled = false, AllowInDirectMessage = true };
            setting.Save();

            Setting<AppConfig> loaded = new Setting<AppConfig>(path);

            FeaturePermission model = loaded.Data.PermissionSetting.Commands["model"];
            Assert.True(model.IsEnabled);
            Assert.False(model.AllChannels);
            Assert.Equal(new ulong[] { 1234567890123456789 }, model.ChannelIds);
            Assert.Equal(PermissionRoleScope.SelectedRoles, model.RoleScope);
            Assert.Equal(new ulong[] { 18446744073709551615 }, model.RoleIds);
            FeaturePermission tool = loaded.Data.PermissionSetting.Tools["get_current_time"];
            Assert.False(tool.IsEnabled);
            Assert.True(tool.AllowInDirectMessage);
        }

        [Fact]
        public void Load_OldSettingFileWithoutPermissions_UsesEmptySetting()
        {
            string path = Path.Combine(_tempDir, "old.json");
            File.WriteAllText(path, "{ \"Language\": \"en\" }");

            Setting<AppConfig> loaded = new Setting<AppConfig>(path);

            Assert.Equal("en", loaded.Data.Language);
            Assert.NotNull(loaded.Data.PermissionSetting);
            Assert.Empty(loaded.Data.PermissionSetting.Commands);
        }
    }
}
