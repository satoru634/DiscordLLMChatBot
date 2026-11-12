using System.Globalization;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.Services.Commands;
using DiscordLLMChatBotTests.Fakes;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services.Commands
{
    public class ToolsCommandHandlerTests
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private readonly FakeToolService _tools = new FakeToolService();
        private readonly FakeModelCapabilityCache _capabilities = new FakeModelCapabilityCache();
        private string _model = "gemma4:12b";

        private ToolsCommandHandler CreateHandler() => new ToolsCommandHandler(_tools, _capabilities, () => _model);

        [Fact]
        public void Definition_NameAndLocalizedDescription()
        {
            ToolsCommandHandler handler = CreateHandler();

            Assert.Equal("tools", handler.Name);
            Assert.Equal("tools", handler.GetDefinition(Japanese).Name);
            Assert.Equal("このチャンネルで使えるツールの一覧を表示します", handler.GetDefinition(Japanese).Description);
            Assert.Equal("Shows the tools you can use in this channel", handler.GetDefinition(English).Description);
            Assert.Empty(handler.GetDefinition(Japanese).Options ?? Array.Empty<DiscordBotLib.Models.SlashCommandOptionDefinition>());
        }

        [Fact]
        public async Task Execute_ListsAvailableToolsWithDescriptions()
        {
            _tools.Tools.Add(new FakeChatTool("get_current_time") { Description = "現在の日時を返します。" });
            _tools.Tools.Add(new FakeChatTool("get_weather") { Description = "  天気を返します。  " });
            FakeSlashCommandContext context = new FakeSlashCommandContext { CommandName = "tools" };

            await CreateHandler().ExecuteAsync(context, Japanese, Ct);

            Assert.Equal(new[]
            {
                "Defer:ephemeral",
                "Respond:ephemeral:このチャンネルであなたが使えるツール:\n- `get_current_time`: 現在の日時を返します。\n- `get_weather`: 天気を返します。",
            }, context.Calls);
            Assert.Equal(new[] { "gemma4:12b" }, _capabilities.Calls);
        }

        [Fact]
        public async Task Execute_DescriptionInCulture_AndEmptyDescriptionOmitted()
        {
            _tools.Tools.Add(new FakeChatTool("localized")
            {
                OnGetDefinition = culture => new ToolDefinition("localized", culture.Name == "en" ? "English description" : "日本語の説明"),
            });
            _tools.Tools.Add(new FakeChatTool("no_description") { Description = "" });
            FakeSlashCommandContext context = new FakeSlashCommandContext { CommandName = "tools" };

            await CreateHandler().ExecuteAsync(context, English, Ct);

            Assert.Equal(
                "Respond:ephemeral:Tools you can use in this channel:\n- `localized`: English description\n- `no_description`",
                context.Calls[^1]);
        }

        [Fact]
        public async Task Execute_PassesCommandContextForPermission()
        {
            _tools.Tools.Add(new FakeChatTool("t"));
            FakeSlashCommandContext context = new FakeSlashCommandContext
            {
                CommandName = "tools",
                GuildId = 10,
                ChannelId = 300,
                ParentChannelId = 200,
                UserRoleIds = new ulong[] { 7 },
                IsUserAdministrator = true,
            };

            await CreateHandler().ExecuteAsync(context, Japanese, Ct);

            // 発言のときと同じく、スレッドは親チャンネルで判定する（PermissionContext.EffectiveChannelId）
            PermissionContext permission = Assert.Single(_tools.Contexts);
            Assert.Equal(PermissionContext.From(context), permission);
            Assert.Equal(200UL, permission.EffectiveChannelId);
        }

        [Fact]
        public async Task Execute_NoTools_RespondsWithoutCheckingModel()
        {
            FakeSlashCommandContext context = new FakeSlashCommandContext { CommandName = "tools" };

            await CreateHandler().ExecuteAsync(context, Japanese, Ct);

            Assert.Equal(new[] { "Respond:ephemeral:このチャンネルであなたが使えるツールはありません。" }, context.Calls);
            Assert.Empty(_capabilities.Calls);
        }

        [Fact]
        public async Task Execute_NoTools_English()
        {
            FakeSlashCommandContext context = new FakeSlashCommandContext { CommandName = "tools" };

            await CreateHandler().ExecuteAsync(context, English, Ct);

            Assert.Equal(new[] { "Respond:ephemeral:There are no tools you can use in this channel." }, context.Calls);
        }

        [Fact]
        public async Task Execute_ModelUnsupported_AddsNote()
        {
            _tools.Tools.Add(new FakeChatTool("get_current_time") { Description = "現在の日時を返します。" });
            _capabilities.SupportsTools = false;
            _model = "gemma3:12b";
            FakeSlashCommandContext context = new FakeSlashCommandContext { CommandName = "tools" };

            await CreateHandler().ExecuteAsync(context, Japanese, Ct);

            Assert.Equal(
                "Respond:ephemeral:このチャンネルであなたが使えるツール:\n- `get_current_time`: 現在の日時を返します。\n\n"
                + "使用中のモデル「gemma3:12b」はツールに対応していないため、いまはツールを使いません。",
                context.Calls[^1]);
            Assert.Equal(new[] { "gemma3:12b" }, _capabilities.Calls);
        }

        [Fact]
        public async Task Execute_ModelUnsupported_English()
        {
            _tools.Tools.Add(new FakeChatTool("t") { Description = "d" });
            _capabilities.SupportsTools = false;
            FakeSlashCommandContext context = new FakeSlashCommandContext { CommandName = "tools" };

            await CreateHandler().ExecuteAsync(context, English, Ct);

            Assert.EndsWith("\n\nThe current model \"gemma4:12b\" does not support tools, so tools are not used right now.", context.Calls[^1]);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public async Task Execute_ModelNotSet_NoNoteAndNoCheck(string model)
        {
            _tools.Tools.Add(new FakeChatTool("t") { Description = "d" });
            _capabilities.SupportsTools = false;
            _model = model;
            FakeSlashCommandContext context = new FakeSlashCommandContext { CommandName = "tools" };

            await CreateHandler().ExecuteAsync(context, Japanese, Ct);

            Assert.Equal("Respond:ephemeral:このチャンネルであなたが使えるツール:\n- `t`: d", context.Calls[^1]);
            Assert.Empty(_capabilities.Calls);
        }

        [Fact]
        public async Task Autocomplete_NoChoices()
        {
            IReadOnlyList<DiscordBotLib.Models.AutocompleteChoice> choices = await CreateHandler().GetAutocompleteChoicesAsync(
                new FakeAutocompleteContext(), Japanese, Ct);

            Assert.Empty(choices);
        }

        [Fact]
        public void Constructor_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ToolsCommandHandler(null!, _capabilities, () => ""));
            Assert.Throws<ArgumentNullException>(() => new ToolsCommandHandler(_tools, null!, () => ""));
            Assert.Throws<ArgumentNullException>(() => new ToolsCommandHandler(_tools, _capabilities, null!));
        }
    }
}
