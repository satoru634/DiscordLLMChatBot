using System.IO;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.Services.Tools;
using DiscordLLMChatBotTests.Fakes;

namespace DiscordLLMChatBotTests.Services
{
    public class ToolServiceTests : IDisposable
    {
        private static readonly PermissionContext Member = new PermissionContext(10, 100, null, new ulong[] { 1 }, false);
        private static readonly PermissionContext DirectMessage = new PermissionContext(null, 300, null, Array.Empty<ulong>(), false);

        private readonly string _tempDir;
        private readonly PermissionService _permissions;

        public ToolServiceTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _permissions = new PermissionService(new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json"), onLoad: false));
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        [Fact]
        public void ToolNames_InRegistrationOrder_WithoutDuplicatesOrEmptyNames()
        {
            FakeChatTool first = new FakeChatTool("get_current_time");
            ToolService service = new ToolService(
                new[] { first, new FakeChatTool("plugin_tool"), new FakeChatTool("get_current_time"), new FakeChatTool(" ") },
                _permissions);

            Assert.Equal(new[] { "get_current_time", "plugin_tool" }, service.ToolNames);
        }

        [Fact]
        public void GetAvailableTools_UsesDefaultPermissions()
        {
            // 組み込みの get_current_time は既定で有効、それ以外（プラグインなど）は既定で無効（仕様 7.5.1）
            FakeChatTool builtIn = new FakeChatTool(BuiltInPermissions.CurrentTimeTool);
            ToolService service = new ToolService(new[] { builtIn, new FakeChatTool("plugin_tool") }, _permissions);

            Assert.Same(builtIn, Assert.Single(service.GetAvailableTools(Member)));
            Assert.Same(builtIn, Assert.Single(service.GetAvailableTools(DirectMessage)));
        }

        [Fact]
        public void GetAvailableTools_ReflectsPermissionChanges()
        {
            FakeChatTool builtIn = new FakeChatTool(BuiltInPermissions.CurrentTimeTool);
            FakeChatTool plugin = new FakeChatTool("plugin_tool");
            ToolService service = new ToolService(new[] { builtIn, plugin }, _permissions);

            _permissions.SetPermission(FeatureKind.Tool, "plugin_tool", new FeaturePermission { IsEnabled = true });
            _permissions.SetPermission(FeatureKind.Tool, BuiltInPermissions.CurrentTimeTool, new FeaturePermission { IsEnabled = false });

            Assert.Same(plugin, Assert.Single(service.GetAvailableTools(Member)));
            // DM で使えるかどうかの既定は「使えない」（仕様 7.5.1）
            Assert.Empty(service.GetAvailableTools(DirectMessage));
        }

        [Fact]
        public void GetAvailableTools_ChannelRestriction()
        {
            FakeChatTool plugin = new FakeChatTool("plugin_tool");
            ToolService service = new ToolService(new[] { plugin }, _permissions);
            _permissions.SetPermission(FeatureKind.Tool, "plugin_tool", new FeaturePermission
            {
                IsEnabled = true,
                AllChannels = false,
                ChannelIds = new List<ulong> { 200 },
            });

            Assert.Empty(service.GetAvailableTools(Member));
            // スレッドは親チャンネルの設定に従う（仕様 7.5.2）
            Assert.Single(service.GetAvailableTools(new PermissionContext(10, 999, 200, Array.Empty<ulong>(), false)));
        }

        [Fact]
        public void Constructor_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ToolService(null!, _permissions));
            Assert.Throws<ArgumentNullException>(() => new ToolService(Array.Empty<FakeChatTool>(), null!));
        }

        [Fact]
        public void GetAvailableTools_NullContext_Throws()
        {
            ToolService service = new ToolService(Array.Empty<FakeChatTool>(), _permissions);

            Assert.Throws<ArgumentNullException>(() => service.GetAvailableTools(null!));
        }

        // ── プラグインのツール（仕様 7.5.3・7.6.4） ───────────────────────────

        [Fact]
        public void ToolNames_IncludeKnownPluginToolsAfterBuiltIn_WithoutDuplicates()
        {
            FakePluginService plugins = new FakePluginService();
            plugins.KnownTools.Add(new FakeChatTool("p__a"));
            plugins.KnownTools.Add(new FakeChatTool("get_current_time"));
            plugins.KnownTools.Add(new FakeChatTool("p__b"));
            ToolService service = new ToolService(new[] { new FakeChatTool("get_current_time") }, _permissions, plugins);

            Assert.Equal(new[] { "get_current_time", "p__a", "p__b" }, service.ToolNames);

            plugins.KnownTools.Add(new FakeChatTool("q__c"));
            Assert.Equal(new[] { "get_current_time", "p__a", "p__b", "q__c" }, service.ToolNames);
        }

        [Fact]
        public void GetAvailableTools_IncludesOnlyRunningPluginToolsAllowedByPermission()
        {
            FakePluginService plugins = new FakePluginService();
            FakeChatTool running = new FakeChatTool("p__running");
            FakeChatTool disabled = new FakeChatTool("p__disabled");
            plugins.KnownTools.AddRange(new[] { running, disabled, new FakeChatTool("p__stopped") });
            plugins.RunningTools.AddRange(new[] { running, disabled });
            _permissions.SetPermission(FeatureKind.Tool, "p__running", new FeaturePermission { IsEnabled = true });
            _permissions.SetPermission(FeatureKind.Tool, "p__stopped", new FeaturePermission { IsEnabled = true });
            FakeChatTool builtIn = new FakeChatTool("get_current_time");
            ToolService service = new ToolService(new[] { builtIn }, _permissions, plugins);

            Assert.Equal(new IChatTool[] { builtIn, running }, service.GetAvailableTools(Member));
        }

        [Fact]
        public void PluginTools_AreDisabledByDefault()
        {
            FakePluginService plugins = new FakePluginService();
            plugins.RunningTools.Add(new FakeChatTool("p__tool"));
            ToolService service = new ToolService(Array.Empty<IChatTool>(), _permissions, plugins);

            Assert.Empty(service.GetAvailableTools(Member));
        }

        [Fact]
        public void ToolsChanged_IsRaisedWhenPluginsChange()
        {
            FakePluginService plugins = new FakePluginService();
            ToolService service = new ToolService(Array.Empty<IChatTool>(), _permissions, plugins);
            int count = 0;
            service.ToolsChanged += (_, _) => count++;

            plugins.RaiseChanged();

            Assert.Equal(1, count);
        }
    }
}
