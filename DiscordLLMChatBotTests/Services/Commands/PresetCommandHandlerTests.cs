using System.Globalization;
using System.IO;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.Services.Commands;
using DiscordLLMChatBotTests.Fakes;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services.Commands
{
    public class PresetCommandHandlerTests : IDisposable
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private const ulong Channel = 100;
        private const ulong Thread = 200;

        private readonly string _tempDir;
        private readonly ConversationHistoryStore _history = new ConversationHistoryStore();
        private readonly PresetService _presets;
        private readonly FakeBotLogService _log = new FakeBotLogService();
        private readonly PromptPreset _standard;
        private readonly PromptPreset _kansai;

        public PresetCommandHandlerTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            Setting<AppConfig> config = new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json"), onLoad: false);
            _presets = new PresetService(config, _history, () => Japanese);
            _standard = _presets.GetDefaultPreset();
            _kansai = _presets.Add("関西弁", "関西弁で話します", "関西弁で答えて");
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        private PresetCommandHandler CreateHandler() => new PresetCommandHandler(_presets, _log);

        private static FakeSlashCommandContext Command(string? name = null, ulong channelId = Channel, ulong? parentChannelId = null)
            => new FakeSlashCommandContext
            {
                CommandName = "preset",
                ChannelId = channelId,
                ParentChannelId = parentChannelId,
                UserDisplayName = "はなこ",
                Options = name == null ? new Dictionary<string, object?>() : new Dictionary<string, object?> { ["name"] = name },
            };

        private Task ExecuteAsync(FakeSlashCommandContext context, CultureInfo? culture = null)
            => CreateHandler().ExecuteAsync(context, culture ?? Japanese, TestContext.Current.CancellationToken);

        private void AddHistory(ulong channelId)
            => _history.AddExchange(channelId, new ChatMessage(ChatRole.User, "u"), new ChatMessage(ChatRole.Assistant, "a"), 20);

        // ── 定義 ───────────────────────────────────────────────────────────

        [Fact]
        public void Definition_HasOptionalAutocompleteNameOption()
        {
            SlashCommandDefinition definition = CreateHandler().GetDefinition(Japanese);

            Assert.Equal("preset", definition.Name);
            Assert.Equal("このチャンネルのプリセット（システムプロンプト）を表示・切り替えます", definition.Description);
            SlashCommandOptionDefinition option = Assert.Single(definition.Options!);
            Assert.Equal(("name", SlashCommandOptionType.String, false, true), (option.Name, option.Type, option.IsRequired, option.IsAutocomplete));
        }

        [Fact]
        public void Definition_IsValidForDiscord()
        {
            DiscordBotLib.Helpers.SlashCommandValidator.ValidateCommand(CreateHandler().GetDefinition(Japanese), Japanese);
            DiscordBotLib.Helpers.SlashCommandValidator.ValidateCommand(CreateHandler().GetDefinition(English), English);
        }

        // ── 表示 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task NoName_Default_ShowsListWithMarks()
        {
            FakeSlashCommandContext context = Command();

            await ExecuteAsync(context);

            Assert.Equal(new[]
            {
                "Respond:ephemeral:このチャンネルのプリセット: 標準（既定）\n選べるプリセット:\n- 標準（既定）（使用中）\n- 関西弁: 関西弁で話します",
            }, context.Calls);
        }

        [Fact]
        public async Task ShowListChoice_ShowsListLikeNoName()
        {
            AddHistory(Channel);
            FakeSlashCommandContext context = Command(CommandChoices.ShowListValue);

            await ExecuteAsync(context);

            Assert.StartsWith("Respond:ephemeral:このチャンネルのプリセット: 標準（既定）\n選べるプリセット:", Assert.Single(context.Calls));
            Assert.Empty(_presets.GetAssignments());
            Assert.Equal(2, _history.GetHistory(Channel, 20).Count);
        }

        [Fact]
        public async Task Autocomplete_EmptyInput_English_ShowListChoiceFirst()
        {
            IReadOnlyList<AutocompleteChoice> choices = await CreateHandler().GetAutocompleteChoicesAsync(
                new FakeAutocompleteContext { OptionName = "name" }, English, TestContext.Current.CancellationToken);

            Assert.Equal("(Show the current preset and the list)", choices[0].Name);
            Assert.Equal(CommandChoices.ShowListValue, choices[0].Value);
        }

        [Fact]
        public async Task NoName_AssignedToChannel()
        {
            _presets.Assign(PresetTarget.Channel(Channel), _kansai.Id, "");
            FakeSlashCommandContext context = Command("  ");

            await ExecuteAsync(context);

            Assert.Equal(
                "Respond:ephemeral:このチャンネルのプリセット: 関西弁（このチャンネルに割り当て）\n選べるプリセット:\n- 標準（既定）\n- 関西弁（使用中）: 関西弁で話します",
                Assert.Single(context.Calls));
        }

        [Fact]
        public async Task NoName_ThreadInheritsParent_English()
        {
            _presets.Assign(PresetTarget.Channel(Channel), _kansai.Id, "");
            FakeSlashCommandContext context = Command(channelId: Thread, parentChannelId: Channel);

            await ExecuteAsync(context, English);

            Assert.StartsWith(
                "Respond:ephemeral:Preset of this channel: 関西弁 (assigned to the parent channel)\nAvailable presets:\n- 標準 (default)\n- 関西弁 (in use): ",
                Assert.Single(context.Calls));
        }

        // ── 切り替え ───────────────────────────────────────────────────────

        [Fact]
        public async Task Name_SwitchesAssignsClearsHistoryAndAnnounces()
        {
            AddHistory(Channel);
            FakeSlashCommandContext context = Command(" 関西弁 ");

            await ExecuteAsync(context);

            Assert.Equal(_kansai.Id, _presets.Resolve(PresetTarget.Channel(Channel)).Id);
            Assert.Equal("テストサーバー#general", _presets.GetAssignments()[Channel].Location);
            Assert.Empty(_history.GetHistory(Channel, 20));
            Assert.Equal(new[]
            {
                "Respond:ephemeral:このチャンネルのプリセットを「関西弁」に切り替えました。会話履歴は消去しました。",
                "Followup:public:このチャンネルのプリセットが「関西弁」に切り替わりました（変更した人: はなこ）。会話履歴は消去されました。",
            }, context.Calls);
            BotLogEntry log = Assert.Single(_log.Entries);
            Assert.Equal(BotLogKind.System, log.Kind);
            Assert.Equal("コマンドでチャンネルのプリセットを「関西弁」に切り替えました（変更した人: はなこ）。", log.Message);
            Assert.Equal("テストサーバー#general", log.Location);
        }

        [Fact]
        public async Task Name_IgnoresCase()
        {
            PromptPreset english = _presets.Add("Polite", null, null);

            await ExecuteAsync(Command("polite"));

            Assert.Equal(english.Id, _presets.Resolve(PresetTarget.Channel(Channel)).Id);
        }

        [Fact]
        public async Task Name_DefaultPreset_UnassignsToFollowDefault()
        {
            _presets.Assign(PresetTarget.Channel(Channel), _kansai.Id, "");
            FakeSlashCommandContext context = Command("標準");

            await ExecuteAsync(context);

            Assert.False(_presets.GetAssignments().ContainsKey(Channel));
            Assert.Equal(_standard.Id, _presets.Resolve(PresetTarget.Channel(Channel)).Id);
            Assert.Equal("Respond:ephemeral:このチャンネルのプリセットを「標準」に切り替えました。会話履歴は消去しました。", context.Calls[0]);
        }

        [Fact]
        public async Task Name_DefaultPresetInThreadWithAssignedParent_AssignsDefault()
        {
            _presets.Assign(PresetTarget.Channel(Channel), _kansai.Id, "");
            PresetTarget thread = new PresetTarget(false, Thread, Channel);

            await ExecuteAsync(Command("標準", Thread, Channel));

            Assert.Equal(_standard.Id, _presets.GetAssignments()[Thread].PresetId);
            Assert.Equal(_standard.Id, _presets.Resolve(thread).Id);
            Assert.Equal(_kansai.Id, _presets.Resolve(PresetTarget.Channel(Channel)).Id);
        }

        [Fact]
        public async Task Name_InThread_AssignsToThreadOnly()
        {
            await ExecuteAsync(Command("関西弁", Thread, Channel));

            Assert.Equal(_kansai.Id, _presets.GetAssignments()[Thread].PresetId);
            Assert.False(_presets.GetAssignments().ContainsKey(Channel));
        }

        [Fact]
        public async Task Name_NotFound_DoesNotChange()
        {
            AddHistory(Channel);
            FakeSlashCommandContext context = Command("存在しない");

            await ExecuteAsync(context);

            Assert.Equal(new[] { "Respond:ephemeral:プリセット「存在しない」が見つかりません。" }, context.Calls);
            Assert.Empty(_presets.GetAssignments());
            Assert.Equal(2, _history.GetHistory(Channel, 20).Count);
            Assert.Empty(_log.Entries);
        }

        [Fact]
        public async Task Name_AlreadyInUse_DoesNotClearHistory()
        {
            _presets.Assign(PresetTarget.Channel(Channel), _kansai.Id, "");
            AddHistory(Channel);
            FakeSlashCommandContext context = Command("関西弁");

            await ExecuteAsync(context);

            Assert.Equal(new[] { "Respond:ephemeral:このチャンネルでは、すでにプリセット「関西弁」を使っています。" }, context.Calls);
            Assert.Equal(2, _history.GetHistory(Channel, 20).Count);
        }

        [Fact]
        public async Task Name_DefaultWhileUsingDefault_AlreadyInUse()
        {
            FakeSlashCommandContext context = Command("標準");

            await ExecuteAsync(context, English);

            Assert.Equal(new[] { "Respond:ephemeral:This channel is already using the preset \"標準\"." }, context.Calls);
        }

        [Fact]
        public async Task LogWriteFails_StillResponds()
        {
            _log.ThrowOnWrite = true;
            FakeSlashCommandContext context = Command("関西弁");

            await ExecuteAsync(context);

            Assert.Equal(2, context.Calls.Count);
        }

        // ── オートコンプリート ─────────────────────────────────────────────

        [Fact]
        public async Task Autocomplete_FiltersIgnoringCaseInCreatedOrderWithDescription()
        {
            _presets.Add("Polite", null, null);
            _presets.Add("polite2", "丁寧", null);

            IReadOnlyList<AutocompleteChoice> choices = await CreateHandler().GetAutocompleteChoicesAsync(
                new FakeAutocompleteContext { CommandName = "preset", OptionName = "name", CurrentValue = "POL" },
                Japanese, TestContext.Current.CancellationToken);

            Assert.Equal(new[] { "Polite", "polite2 - 丁寧" }, choices.Select(c => c.Name));
            Assert.Equal(new[] { "Polite", "polite2" }, choices.Select(c => c.Value));
        }

        [Fact]
        public async Task Autocomplete_EmptyInput_AllPresets_Max25()
        {
            for (int i = 0; i < 30; i++)
            {
                _presets.Add($"p{i:00}", null, null);
            }

            IReadOnlyList<AutocompleteChoice> choices = await CreateHandler().GetAutocompleteChoicesAsync(
                new FakeAutocompleteContext { OptionName = "name" }, Japanese, TestContext.Current.CancellationToken);

            // 先頭は「一覧を表示する」選択肢、残りの 24 件がプリセット（合わせて 25 件まで）
            Assert.Equal(25, choices.Count);
            Assert.Equal(new AutocompleteChoice("（使用中のプリセットと一覧を表示）", CommandChoices.ShowListValue), choices[0]);
            Assert.Equal(new[] { "標準", "関西弁 - 関西弁で話します", "p00" }, choices.Skip(1).Take(3).Select(c => c.Name));
            Assert.Equal("p21", choices[^1].Name);
        }

        [Fact]
        public async Task Autocomplete_OtherOption_Empty()
        {
            Assert.Empty(await CreateHandler().GetAutocompleteChoicesAsync(
                new FakeAutocompleteContext { OptionName = "other" }, Japanese, TestContext.Current.CancellationToken));
        }

        [Fact]
        public void Constructor_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new PresetCommandHandler(null!, _log));
            Assert.Throws<ArgumentNullException>(() => new PresetCommandHandler(_presets, null!));
        }
    }
}
