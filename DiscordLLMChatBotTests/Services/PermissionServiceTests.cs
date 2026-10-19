using System.IO;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;

namespace DiscordLLMChatBotTests.Services
{
    public class PermissionServiceTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly string _settingPath;
        private readonly Setting<AppConfig> _config;
        private readonly PermissionService _service;

        private static readonly PermissionContext Member = new PermissionContext(10, 100, null, new ulong[] { 1 }, false);
        private static readonly PermissionContext Administrator = new PermissionContext(10, 100, null, Array.Empty<ulong>(), true);

        public PermissionServiceTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _settingPath = Path.Combine(_tempDir, "setting.json");
            _config = new Setting<AppConfig>(_settingPath, onLoad: false);
            _service = new PermissionService(_config);
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        // ── 既定値 ─────────────────────────────────────────────────────────

        [Fact]
        public void GetPermission_NotStored_ReturnsDefault()
        {
            Assert.Equal(PermissionRoleScope.AdministratorsOnly, _service.GetPermission(FeatureKind.Command, "model").RoleScope);
            Assert.False(_service.GetPermission(FeatureKind.Tool, "plugin_tool").IsEnabled);
            Assert.False(_service.HasCustomPermission(FeatureKind.Command, "model"));
        }

        [Fact]
        public void IsAllowed_NotStored_UsesDefault()
        {
            Assert.True(_service.IsAllowed(FeatureKind.Command, "reset", Member));
            Assert.False(_service.IsAllowed(FeatureKind.Command, "model", Member));
            Assert.True(_service.IsAllowed(FeatureKind.Command, "model", Administrator));
            Assert.False(_service.IsAllowed(FeatureKind.Tool, "plugin_tool", Administrator));
        }

        // ── 保存 ───────────────────────────────────────────────────────────

        [Fact]
        public void SetPermission_OverridesDefaultAndSavesToFile()
        {
            _service.SetPermission(FeatureKind.Command, "model", new FeaturePermission { IsEnabled = true });

            Assert.True(_service.HasCustomPermission(FeatureKind.Command, "model"));
            Assert.True(_service.IsAllowed(FeatureKind.Command, "model", Member));
            Setting<AppConfig> loaded = new Setting<AppConfig>(_settingPath);
            Assert.Equal(PermissionRoleScope.Everyone, loaded.Data.PermissionSetting.Commands["model"].RoleScope);
        }

        [Fact]
        public void SetPermission_ToolAndCommandAreSeparate()
        {
            _service.SetPermission(FeatureKind.Tool, "reset", new FeaturePermission { IsEnabled = true });

            Assert.True(_service.IsAllowed(FeatureKind.Tool, "reset", Member));
            Assert.False(_service.HasCustomPermission(FeatureKind.Command, "reset"));
            Assert.Equal(PermissionRoleScope.AdministratorsOnly, _service.GetPermission(FeatureKind.Command, "model").RoleScope);
        }

        [Fact]
        public void SetPermission_StoresCopy()
        {
            FeaturePermission permission = new FeaturePermission { IsEnabled = true };
            _service.SetPermission(FeatureKind.Tool, "plugin_tool", permission);

            permission.IsEnabled = false;

            Assert.True(_service.IsAllowed(FeatureKind.Tool, "plugin_tool", Member));
        }

        [Fact]
        public void GetPermission_ReturnsCopy()
        {
            _service.SetPermission(FeatureKind.Tool, "plugin_tool", new FeaturePermission { IsEnabled = true });

            _service.GetPermission(FeatureKind.Tool, "plugin_tool").IsEnabled = false;

            Assert.True(_service.IsAllowed(FeatureKind.Tool, "plugin_tool", Member));
        }

        [Fact]
        public void ResetPermission_RestoresDefaultAndSavesToFile()
        {
            _service.SetPermission(FeatureKind.Command, "model", new FeaturePermission { IsEnabled = true });

            _service.ResetPermission(FeatureKind.Command, "model");

            Assert.False(_service.HasCustomPermission(FeatureKind.Command, "model"));
            Assert.False(_service.IsAllowed(FeatureKind.Command, "model", Member));
            Setting<AppConfig> loaded = new Setting<AppConfig>(_settingPath);
            Assert.Empty(loaded.Data.PermissionSetting.Commands);
        }

        // ── 変更の通知 ─────────────────────────────────────────────────────

        [Fact]
        public void PermissionChanged_RaisedOnSetAndReset()
        {
            List<PermissionChangedEventArgs> events = new List<PermissionChangedEventArgs>();
            _service.PermissionChanged += (_, e) => events.Add(e);

            _service.SetPermission(FeatureKind.Tool, "plugin_tool", new FeaturePermission());
            _service.ResetPermission(FeatureKind.Tool, "plugin_tool");

            Assert.Equal(
                new[] { new PermissionChangedEventArgs(FeatureKind.Tool, "plugin_tool"), new PermissionChangedEventArgs(FeatureKind.Tool, "plugin_tool") },
                events);
        }

        [Fact]
        public void ResetPermission_NotStored_DoesNotRaiseOrSave()
        {
            int count = 0;
            _service.PermissionChanged += (_, _) => count++;

            _service.ResetPermission(FeatureKind.Command, "reset");

            Assert.Equal(0, count);
            Assert.False(File.Exists(_settingPath));
        }

        // ── 設定ファイルの内容への耐性 ─────────────────────────────────────

        [Fact]
        public void NullSettingAndNullEntries_FallBackToDefault()
        {
            _config.Data.PermissionSetting = null!;
            Assert.True(_service.IsAllowed(FeatureKind.Command, "reset", Member));

            _config.Data.PermissionSetting = new PermissionSettingData { Commands = null!, Tools = null! };
            Assert.True(_service.IsAllowed(FeatureKind.Tool, "get_current_time", Member));

            _config.Data.PermissionSetting = new PermissionSettingData();
            _config.Data.PermissionSetting.Commands["reset"] = null!;
            Assert.True(_service.IsAllowed(FeatureKind.Command, "reset", Member));
            Assert.False(_service.HasCustomPermission(FeatureKind.Command, "reset"));
        }

        [Fact]
        public void ReloadedConfigData_IsUsed()
        {
            _config.Data = new AppConfig();
            _config.Data.PermissionSetting.Commands["reset"] = new FeaturePermission { IsEnabled = false };

            Assert.False(_service.IsAllowed(FeatureKind.Command, "reset", Member));
        }

        // ── 同時に呼んだ場合 ───────────────────────────────────────────────

        [Fact]
        public async Task ConcurrentReadAndWrite_DoesNotThrow()
        {
            Task writer = Task.Run(() =>
            {
                for (int i = 0; i < 50; i++)
                {
                    _service.SetPermission(FeatureKind.Tool, $"tool{i}", new FeaturePermission { IsEnabled = true });
                }
            }, TestContext.Current.CancellationToken);
            Task reader = Task.Run(() =>
            {
                for (int i = 0; i < 2000; i++)
                {
                    _service.IsAllowed(FeatureKind.Tool, $"tool{i % 50}", Member);
                }
            }, TestContext.Current.CancellationToken);

            await Task.WhenAll(writer, reader);

            Assert.True(_service.IsAllowed(FeatureKind.Tool, "tool49", Member));
        }

        [Fact]
        public void Constructor_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new PermissionService(null!));
        }
    }
}
