using System.Globalization;
using System.IO;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services.Commands;
using DiscordLLMChatBotTests.Fakes;
using OllamaLib;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services.Commands
{
    public class ModelCommandHandlerTests : IDisposable
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private readonly string _tempDir;
        private readonly string _settingPath;
        private readonly Setting<AppConfig> _config;
        private readonly FakeOllamaClient _ollama = new FakeOllamaClient();
        private readonly FakeBotLogService _log = new FakeBotLogService();
        private int _uiThreadRuns;

        public ModelCommandHandlerTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _settingPath = Path.Combine(_tempDir, "setting.json");
            _config = new Setting<AppConfig>(_settingPath, onLoad: false);
            _config.Data.BotSetting.Model = "gemma3:12b";
            SetModels("qwen3:8b", "gemma3:12b", "llama3.2:3b");
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        private ModelCommandHandler CreateHandler()
            => new ModelCommandHandler(_ollama, _config, _log, action =>
            {
                _uiThreadRuns++;
                action();
                return Task.CompletedTask;
            });

        private void SetModels(params string[] names)
            => _ollama.OnGetModels = _ => Task.FromResult<IReadOnlyList<OllamaModelInfo>>(
                names.Select(n => new OllamaModelInfo(n, 0, null)).ToArray());

        private void FailModels()
            => _ollama.OnGetModels = _ => throw new OllamaException(OllamaErrorKind.ConnectionFailed, "接続できません");

        private static FakeSlashCommandContext Command(string? name = null)
            => new FakeSlashCommandContext
            {
                CommandName = "model",
                UserDisplayName = "はなこ",
                Options = name == null ? new Dictionary<string, object?>() : new Dictionary<string, object?> { ["name"] = name },
            };

        private Task ExecuteAsync(FakeSlashCommandContext context, CultureInfo? culture = null)
            => CreateHandler().ExecuteAsync(context, culture ?? Japanese, TestContext.Current.CancellationToken);

        // ── 定義 ───────────────────────────────────────────────────────────

        [Fact]
        public void Definition_HasOptionalAutocompleteNameOption()
        {
            SlashCommandDefinition definition = CreateHandler().GetDefinition(Japanese);

            Assert.Equal("model", definition.Name);
            Assert.Equal("使用モデルを表示・変更します", definition.Description);
            SlashCommandOptionDefinition option = Assert.Single(definition.Options!);
            Assert.Equal("name", option.Name);
            Assert.Equal(SlashCommandOptionType.String, option.Type);
            Assert.False(option.IsRequired);
            Assert.True(option.IsAutocomplete);
        }

        [Fact]
        public void Definition_English()
        {
            Assert.Equal("Shows or changes the model in use", CreateHandler().GetDefinition(English).Description);
        }

        [Fact]
        public void Definition_IsValidForDiscord()
        {
            // 説明の長さなど、Discord の制限を満たしていること
            DiscordBotLib.Helpers.SlashCommandValidator.ValidateCommand(CreateHandler().GetDefinition(Japanese), Japanese);
            DiscordBotLib.Helpers.SlashCommandValidator.ValidateCommand(CreateHandler().GetDefinition(English), English);
        }

        // ── 一覧の表示 ─────────────────────────────────────────────────────

        [Fact]
        public async Task NoName_ShowsCurrentAndSortedList()
        {
            FakeSlashCommandContext context = Command();

            await ExecuteAsync(context);

            Assert.Equal(new[]
            {
                "Defer:ephemeral",
                "Respond:ephemeral:使用中のモデル: gemma3:12b\n選べるモデル:\n- gemma3:12b\n- llama3.2:3b\n- qwen3:8b",
            }, context.Calls);
        }

        [Fact]
        public async Task ShowListChoice_ShowsListLikeNoName()
        {
            FakeSlashCommandContext context = Command(CommandChoices.ShowListValue);

            await ExecuteAsync(context);

            Assert.StartsWith("Respond:ephemeral:使用中のモデル: gemma3:12b\n選べるモデル:", context.Calls[1]);
            Assert.Equal("gemma3:12b", _config.Data.BotSetting.Model);
        }

        [Fact]
        public async Task Autocomplete_EmptyInput_English_ShowListChoiceFirst()
        {
            IReadOnlyList<AutocompleteChoice> choices = await CreateHandler().GetAutocompleteChoicesAsync(
                new FakeAutocompleteContext { OptionName = "name", CurrentValue = "  " }, English, TestContext.Current.CancellationToken);

            Assert.Equal("(Show the current model and the list)", choices[0].Name);
            Assert.Equal(new[] { "gemma3:12b", "llama3.2:3b", "qwen3:8b" }, choices.Skip(1).Select(c => c.Name));
        }

        [Fact]
        public async Task NoName_EmptyString_ShowsList()
        {
            FakeSlashCommandContext context = Command("  ");

            await ExecuteAsync(context);

            Assert.StartsWith("Respond:ephemeral:使用中のモデル: gemma3:12b\n選べるモデル:", context.Calls[1]);
        }

        [Fact]
        public async Task NoName_ModelNotSet()
        {
            _config.Data.BotSetting.Model = string.Empty;
            FakeSlashCommandContext context = Command();

            await ExecuteAsync(context, English);

            Assert.StartsWith("Respond:ephemeral:Current model: (not set)\nAvailable models:", context.Calls[1]);
        }

        [Fact]
        public async Task NoName_NoModels()
        {
            SetModels();
            FakeSlashCommandContext context = Command();

            await ExecuteAsync(context);

            Assert.Equal("Respond:ephemeral:使用中のモデル: gemma3:12b\n選べるモデルがありません。", context.Calls[1]);
        }

        [Fact]
        public async Task NoName_ListFailed_ShowsCurrentAndLogsError()
        {
            FailModels();
            FakeSlashCommandContext context = Command();

            await ExecuteAsync(context);

            Assert.Equal("Respond:ephemeral:使用中のモデル: gemma3:12b\nモデルの一覧を取得できませんでした。", context.Calls[1]);
            BotLogEntry error = Assert.Single(_log.Entries);
            Assert.Equal(BotLogKind.Error, error.Kind);
            Assert.Equal("接続できません", error.Message);
            Assert.Equal("テストサーバー#general", error.Location);
            Assert.Contains("OllamaException", error.ErrorDetail);
        }

        // ── 変更 ───────────────────────────────────────────────────────────

        [Fact]
        public async Task Name_Valid_ChangesSavesAndAnnounces()
        {
            FakeSlashCommandContext context = Command("qwen3:8b");

            await ExecuteAsync(context);

            Assert.Equal("qwen3:8b", _config.Data.BotSetting.Model);
            Assert.Equal(1, _uiThreadRuns);
            Assert.Equal("qwen3:8b", new Setting<AppConfig>(_settingPath).Data.BotSetting.Model);
            Assert.Equal(new[]
            {
                "Defer:ephemeral",
                "Respond:ephemeral:使用モデルを「qwen3:8b」に変更しました。",
                "Followup:public:使用モデルが「qwen3:8b」に変更されました（変更した人: はなこ）。",
            }, context.Calls);
            BotLogEntry log = Assert.Single(_log.Entries);
            Assert.Equal(BotLogKind.System, log.Kind);
            Assert.Equal("コマンドで使用モデルを「qwen3:8b」に変更しました（変更した人: はなこ）。", log.Message);
            Assert.Equal("テストサーバー#general", log.Location);
        }

        [Fact]
        public async Task Name_Valid_English()
        {
            FakeSlashCommandContext context = Command("qwen3:8b");

            await ExecuteAsync(context, English);

            Assert.Equal("Respond:ephemeral:Changed the model to \"qwen3:8b\".", context.Calls[1]);
            Assert.Equal("Followup:public:The model has been changed to \"qwen3:8b\" (changed by はなこ).", context.Calls[2]);
        }

        [Fact]
        public async Task Name_IsTrimmed()
        {
            await ExecuteAsync(Command("  qwen3:8b "));

            Assert.Equal("qwen3:8b", _config.Data.BotSetting.Model);
        }

        [Fact]
        public async Task Name_NotFound_DoesNotChange()
        {
            FakeSlashCommandContext context = Command("Qwen3:8b");

            await ExecuteAsync(context);

            Assert.Equal("gemma3:12b", _config.Data.BotSetting.Model);
            Assert.Equal(0, _uiThreadRuns);
            Assert.Equal(new[] { "Defer:ephemeral", "Respond:ephemeral:モデル「Qwen3:8b」が見つかりません。" }, context.Calls);
            Assert.Empty(_log.Entries);
        }

        [Fact]
        public async Task Name_AlreadyInUse_DoesNotChange()
        {
            FakeSlashCommandContext context = Command("gemma3:12b");

            await ExecuteAsync(context);

            Assert.Equal(0, _uiThreadRuns);
            Assert.Equal(new[] { "Defer:ephemeral", "Respond:ephemeral:すでにモデル「gemma3:12b」を使用しています。" }, context.Calls);
        }

        [Fact]
        public async Task Name_ListFailed_DoesNotChange()
        {
            FailModels();
            FakeSlashCommandContext context = Command("qwen3:8b");

            await ExecuteAsync(context);

            Assert.Equal("gemma3:12b", _config.Data.BotSetting.Model);
            Assert.Equal(new[] { "Defer:ephemeral", "Respond:ephemeral:モデルの一覧を取得できませんでした。" }, context.Calls);
        }

        [Fact]
        public async Task Cancelled_Throws()
        {
            using CancellationTokenSource cts = new CancellationTokenSource();
            _ollama.OnGetModels = token =>
            {
                cts.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.FromResult<IReadOnlyList<OllamaModelInfo>>(Array.Empty<OllamaModelInfo>());
            };

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => CreateHandler().ExecuteAsync(Command("qwen3:8b"), Japanese, cts.Token));

            Assert.Empty(_log.Entries);
            Assert.Equal("gemma3:12b", _config.Data.BotSetting.Model);
        }

        // ── オートコンプリート ─────────────────────────────────────────────

        [Fact]
        public async Task Autocomplete_FiltersIgnoringCaseAndSorts()
        {
            SetModels("qwen3:8b", "Gemma3:4b", "gemma3:12b", "llama3.2:3b");

            IReadOnlyList<AutocompleteChoice> choices = await CreateHandler().GetAutocompleteChoicesAsync(
                new FakeAutocompleteContext { CommandName = "model", OptionName = "name", CurrentValue = "GEMMA" },
                Japanese, TestContext.Current.CancellationToken);

            Assert.Equal(new[] { "Gemma3:4b", "gemma3:12b" }, choices.Select(c => c.Name));
            Assert.Equal(choices.Select(c => c.Name), choices.Select(c => c.Value));
        }

        [Fact]
        public async Task Autocomplete_EmptyInput_AllModels_Max25()
        {
            SetModels(Enumerable.Range(0, 30).Select(i => $"model{i:00}").ToArray());

            IReadOnlyList<AutocompleteChoice> choices = await CreateHandler().GetAutocompleteChoicesAsync(
                new FakeAutocompleteContext { OptionName = "name", CurrentValue = "" }, Japanese, TestContext.Current.CancellationToken);

            // 先頭は「一覧を表示する」選択肢、残りの 24 件がモデル（合わせて 25 件まで）
            Assert.Equal(25, choices.Count);
            Assert.Equal(new AutocompleteChoice("（使用中のモデルと一覧を表示）", CommandChoices.ShowListValue), choices[0]);
            Assert.Equal("model00", choices[1].Name);
            Assert.Equal("model23", choices[^1].Name);
        }

        [Fact]
        public async Task Autocomplete_OtherOption_Empty()
        {
            IReadOnlyList<AutocompleteChoice> choices = await CreateHandler().GetAutocompleteChoicesAsync(
                new FakeAutocompleteContext { OptionName = "other" }, Japanese, TestContext.Current.CancellationToken);

            Assert.Empty(choices);
        }
    }
}
