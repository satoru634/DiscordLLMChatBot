using System.Globalization;
using System.IO;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBotTests.Fakes;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services
{
    public class PresetServiceTests : IDisposable
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private const ulong Channel = 100;
        private const ulong OtherChannel = 101;
        private const ulong Thread = 200;

        private readonly string _tempDir;
        private readonly string _settingPath;
        private readonly Setting<AppConfig> _config;
        private readonly ConversationHistoryStore _history = new ConversationHistoryStore();
        private CultureInfo _culture = Japanese;

        public PresetServiceTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _settingPath = Path.Combine(_tempDir, "setting.json");
            _config = new Setting<AppConfig>(_settingPath, onLoad: false);
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        private PresetService CreateService() => new PresetService(_config, _history, () => _culture);

        private Setting<AppConfig> Saved => new Setting<AppConfig>(_settingPath);

        private void AddHistory(ulong channelId)
            => _history.AddExchange(channelId, new ChatMessage(ChatRole.User, "u"), new ChatMessage(ChatRole.Assistant, "a"), 20);

        // ── 移行・既定の状態（仕様 7.3.3） ─────────────────────────────────

        [Fact]
        public void NewSetting_CreatesStandardPresetInJapanese()
        {
            PromptPreset preset = CreateService().GetDefaultPreset();

            Assert.Equal("標準", preset.Name);
            Assert.Equal(string.Empty, preset.Description);
            Assert.Equal(BotSettingData.DefaultSystemPrompt, preset.Prompt);
            Assert.False(string.IsNullOrEmpty(preset.Id));
            Assert.Equal(preset.Id, Saved.Data.PresetSetting.DefaultPresetId);
        }

        [Fact]
        public void NewSetting_EnglishLanguage_CreatesStandardPresetInEnglish()
        {
            _config.Data.Language = "en";

            PromptPreset preset = CreateService().GetDefaultPreset();

            Assert.Equal("Standard", preset.Name);
            Assert.Equal("You are a friendly assistant chatting on a Discord server. Answer concisely and clearly.", preset.Prompt);
        }

        [Fact]
        public void LegacySystemPrompt_MigratedAndRemoved()
        {
            string legacyPath = Path.Combine(_tempDir, "legacy.json");
            File.WriteAllText(legacyPath, """{ "Language": "ja", "BotSetting": { "Model": "gemma3:12b", "SystemPrompt": "関西弁で答えて" } }""");
            Setting<AppConfig> legacy = new Setting<AppConfig>(legacyPath);

            PromptPreset preset = new PresetService(legacy, _history, () => _culture).GetDefaultPreset();

            Assert.Equal("標準", preset.Name);
            Assert.Equal("関西弁で答えて", preset.Prompt);
            Assert.Null(legacy.Data.BotSetting.SystemPrompt);
            string json = File.ReadAllText(legacyPath);
            Assert.DoesNotContain("SystemPrompt", json.Replace("DefaultPresetId", string.Empty));
            Assert.Equal("関西弁で答えて", new Setting<AppConfig>(legacyPath).Data.PresetSetting.Presets.Single().Prompt);
        }

        [Fact]
        public void LegacyEmptySystemPrompt_KeptEmpty()
        {
            _config.Data.BotSetting.SystemPrompt = string.Empty;

            Assert.Equal(string.Empty, CreateService().GetDefaultPreset().Prompt);
        }

        [Fact]
        public void Migration_RunsOnlyOnce()
        {
            PresetService service = CreateService();
            service.GetDefaultPreset();
            _config.Data.BotSetting.SystemPrompt = "あとから設定";

            Assert.Single(service.GetPresets());
            Assert.Equal(BotSettingData.DefaultSystemPrompt, service.GetDefaultPreset().Prompt);
        }

        [Fact]
        public void InvalidDefaultPresetId_FirstPresetBecomesDefault()
        {
            _config.Data.PresetSetting = new PresetSettingData
            {
                Presets = new List<PromptPreset>
                {
                    new PromptPreset { Id = "a", Name = "A" },
                    new PromptPreset { Id = "b", Name = "B" },
                },
                DefaultPresetId = "missing",
            };

            Assert.Equal("a", CreateService().GetDefaultPreset().Id);
            Assert.Equal("a", Saved.Data.PresetSetting.DefaultPresetId);
        }

        [Fact]
        public void BrokenSetting_IsRepaired()
        {
            _config.Data.PresetSetting = null!;
            PresetService service = CreateService();
            Assert.Single(service.GetPresets());

            _config.Data.PresetSetting = new PresetSettingData
            {
                Presets = new List<PromptPreset> { null!, new PromptPreset { Id = "", Name = "ID なし" } },
                ChannelPresets = null!,
            };

            PromptPreset preset = Assert.Single(service.GetPresets());
            Assert.False(string.IsNullOrEmpty(preset.Id));
            Assert.Equal(preset.Id, service.GetDefaultPreset().Id);
            Assert.Empty(service.GetAssignments());
        }

        [Fact]
        public void ReloadedConfigData_IsUsed()
        {
            PresetService service = CreateService();
            service.GetDefaultPreset();

            _config.Data = new AppConfig { Language = "en" };

            Assert.Equal("Standard", service.GetDefaultPreset().Name);
        }

        // ── 取得 ───────────────────────────────────────────────────────────

        [Fact]
        public void GetPresets_ReturnsCopiesInCreatedOrder()
        {
            PresetService service = CreateService();
            service.Add("B", null, "b");
            service.Add("A", null, "a");

            IReadOnlyList<PromptPreset> presets = service.GetPresets();
            presets[1].Name = "変更";

            Assert.Equal(new[] { "標準", "B", "A" }, service.GetPresets().Select(p => p.Name));
        }

        [Fact]
        public void FindByName_TrimmedAndIgnoringCase()
        {
            PresetService service = CreateService();
            PromptPreset added = service.Add("Kansai", null, "関西弁");

            Assert.Equal(added.Id, service.FindByName("  kansai ")?.Id);
            Assert.Null(service.FindByName("kansai2"));
            Assert.Equal(added.Id, service.FindById(added.Id)?.Id);
            Assert.Null(service.FindById("missing"));
        }

        // ── 検証（仕様 7.3.1） ─────────────────────────────────────────────

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void ValidateName_Empty(string? name)
        {
            Assert.Equal("プリセットの名前を入力してください。", CreateService().ValidateName(name));
        }

        [Fact]
        public void ValidateName_Length()
        {
            PresetService service = CreateService();

            Assert.Null(service.ValidateName(new string('あ', 50)));
            Assert.Null(service.ValidateName("  " + new string('あ', 50) + "  "));
            Assert.Equal("プリセットの名前は 50 文字以内にしてください。", service.ValidateName(new string('あ', 51)));
        }

        [Fact]
        public void ValidateName_Duplicate_IgnoringCase_ExceptSelf()
        {
            PresetService service = CreateService();
            PromptPreset added = service.Add("Kansai", null, null);

            Assert.Equal("「KANSAI」という名前のプリセットはすでにあります。", service.ValidateName(" KANSAI "));
            Assert.Null(service.ValidateName("KANSAI", excludeId: added.Id));
        }

        [Fact]
        public void Validate_English()
        {
            _culture = English;
            PresetService service = CreateService();

            Assert.Equal("Enter a name for the preset.", service.ValidateName(""));
            Assert.Equal("The preset description must be 100 characters or fewer.", service.ValidateDescription(new string('a', 101)));
        }

        [Fact]
        public void ValidateDescription_Length()
        {
            PresetService service = CreateService();

            Assert.Null(service.ValidateDescription(null));
            Assert.Null(service.ValidateDescription(new string('あ', 100)));
            Assert.Equal("プリセットの説明は 100 文字以内にしてください。", service.ValidateDescription(new string('あ', 101)));
        }

        // ── 追加・変更・複製 ───────────────────────────────────────────────

        [Fact]
        public void Add_TrimsSavesAndRaisesEvent()
        {
            PresetService service = CreateService();
            int events = 0;
            service.PresetsChanged += (_, _) => events++;

            PromptPreset added = service.Add("  関西弁 ", " 説明 ", "  本文はそのまま  ");

            Assert.Equal(("関西弁", "説明", "  本文はそのまま  "), (added.Name, added.Description, added.Prompt));
            Assert.Equal(1, events);
            Assert.Contains(Saved.Data.PresetSetting.Presets, p => p.Id == added.Id && p.Name == "関西弁");
        }

        [Fact]
        public void Add_NullDescriptionAndPrompt_BecomeEmpty()
        {
            PromptPreset added = CreateService().Add("空", null, null);

            Assert.Equal((string.Empty, string.Empty), (added.Description, added.Prompt));
        }

        [Fact]
        public void Add_Invalid_ThrowsWithMessageAndDoesNotAdd()
        {
            PresetService service = CreateService();

            ArgumentException ex = Assert.Throws<ArgumentException>(() => service.Add("標準", null, null));

            Assert.Equal("「標準」という名前のプリセットはすでにあります。", ex.Message);
            Assert.Single(service.GetPresets());
            Assert.Throws<ArgumentException>(() => service.Add("名前", new string('a', 101), null));
        }

        [Fact]
        public void Update_ChangesValuesAndKeepsId()
        {
            PresetService service = CreateService();
            PromptPreset added = service.Add("関西弁", null, "a");

            PromptPreset updated = service.Update(added.Id, "KANSAI", "説明", "b");

            Assert.Equal(added.Id, updated.Id);
            Assert.Equal(("KANSAI", "説明", "b"), (updated.Name, updated.Description, updated.Prompt));
            Assert.Equal("b", Saved.Data.PresetSetting.Presets.Single(p => p.Id == added.Id).Prompt);
        }

        [Fact]
        public void Update_SameNameDifferentCase_Allowed()
        {
            PresetService service = CreateService();
            PromptPreset added = service.Add("Kansai", null, null);

            Assert.Equal("KANSAI", service.Update(added.Id, "KANSAI", null, null).Name);
        }

        [Fact]
        public void Update_DuplicateOrMissing_Throws()
        {
            PresetService service = CreateService();
            PromptPreset added = service.Add("関西弁", null, null);

            Assert.Throws<ArgumentException>(() => service.Update(added.Id, "標準", null, null));
            Assert.Throws<KeyNotFoundException>(() => service.Update("missing", "名前", null, null));
        }

        [Fact]
        public void Duplicate_NamesCopiesUniquely()
        {
            PresetService service = CreateService();
            PromptPreset source = service.Add("関西弁", "説明", "本文");

            PromptPreset first = service.Duplicate(source.Id);
            PromptPreset second = service.Duplicate(source.Id);

            Assert.Equal("関西弁 のコピー", first.Name);
            Assert.Equal("関西弁 のコピー (2)", second.Name);
            Assert.NotEqual(source.Id, first.Id);
            Assert.Equal(("説明", "本文"), (first.Description, first.Prompt));
        }

        [Fact]
        public void Duplicate_English()
        {
            _culture = English;
            PresetService service = CreateService();

            Assert.Equal("Copy of 標準", service.Duplicate(service.GetDefaultPreset().Id).Name);
        }

        [Fact]
        public void Duplicate_LongName_TruncatedToLimit()
        {
            PresetService service = CreateService();
            PromptPreset source = service.Add(new string('あ', 50), null, null);

            PromptPreset first = service.Duplicate(source.Id);
            PromptPreset second = service.Duplicate(source.Id);

            Assert.True(first.Name.Length <= PromptPreset.MaxNameLength);
            Assert.EndsWith(" のコピー", first.Name);
            Assert.True(second.Name.Length <= PromptPreset.MaxNameLength);
            Assert.EndsWith(" (2)", second.Name);
        }

        [Fact]
        public void Duplicate_Missing_Throws()
        {
            Assert.Throws<KeyNotFoundException>(() => CreateService().Duplicate("missing"));
        }

        // ── 削除・既定 ─────────────────────────────────────────────────────

        [Fact]
        public void Delete_Default_Throws()
        {
            PresetService service = CreateService();

            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => service.Delete(service.GetDefaultPreset().Id));

            Assert.Equal("既定のプリセットは削除できません。", ex.Message);
            Assert.Single(service.GetPresets());
        }

        [Fact]
        public void Delete_RevertsAssignedChannelsToDefaultAndClearsTheirHistory()
        {
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, "関西弁で");
            PromptPreset polite = service.Add("丁寧", null, "丁寧に");
            service.Assign(PresetTarget.Channel(Channel), kansai.Id, "サーバー#a");
            service.Assign(PresetTarget.Channel(OtherChannel), polite.Id, "サーバー#b");
            AddHistory(Channel);
            AddHistory(OtherChannel);

            service.Delete(kansai.Id);

            Assert.Null(service.FindById(kansai.Id));
            Assert.Equal(service.GetDefaultPreset().Id, service.Resolve(PresetTarget.Channel(Channel)).Id);
            Assert.Empty(_history.GetHistory(Channel, 20));
            Assert.Equal(polite.Id, service.Resolve(PresetTarget.Channel(OtherChannel)).Id);
            Assert.Equal(2, _history.GetHistory(OtherChannel, 20).Count);
            Assert.Equal(new[] { OtherChannel }, Saved.Data.PresetSetting.ChannelPresets.Keys);
        }

        [Fact]
        public void Delete_Missing_Throws()
        {
            Assert.Throws<KeyNotFoundException>(() => CreateService().Delete("missing"));
        }

        [Fact]
        public void SetDefault_ChangesDefaultAndClearsHistoryOfChannelsFollowingDefault()
        {
            // 以前のプリセットの会話が残っていると、モデルがその口調を引き継ぐため、既定に従うチャンネル・DM の履歴を消去する（仕様 7.3.2）
            const ulong DirectMessage = 300;
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, "関西弁で");
            PromptPreset polite = service.Add("丁寧", null, "丁寧に");
            service.Assign(PresetTarget.Channel(OtherChannel), polite.Id, "サーバー#b");
            AddHistory(Channel);
            AddHistory(OtherChannel);
            AddHistory(DirectMessage);
            AddHistory(Thread);

            service.SetDefault(kansai.Id);

            Assert.Equal(kansai.Id, service.GetDefaultPreset().Id);
            Assert.Equal(kansai.Id, service.Resolve(PresetTarget.Channel(Channel)).Id);
            Assert.Empty(_history.GetHistory(Channel, 20));
            Assert.Empty(_history.GetHistory(DirectMessage, 20));
            Assert.Empty(_history.GetHistory(Thread, 20));
            Assert.Equal(2, _history.GetHistory(OtherChannel, 20).Count);
            Assert.Equal(kansai.Id, Saved.Data.PresetSetting.DefaultPresetId);
            Assert.Throws<KeyNotFoundException>(() => service.SetDefault("missing"));
        }

        [Fact]
        public void SetDefault_SameAsCurrent_DoesNotClearHistory()
        {
            PresetService service = CreateService();
            AddHistory(Channel);

            service.SetDefault(service.GetDefaultPreset().Id);

            Assert.Equal(2, _history.GetHistory(Channel, 20).Count);
        }

        [Fact]
        public void SetDefault_DanglingAssignment_HistoryCleared()
        {
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, null);
            _config.Data.PresetSetting.ChannelPresets[Channel] = new ChannelPresetAssignment { PresetId = "missing" };
            AddHistory(Channel);

            service.SetDefault(kansai.Id);

            Assert.Empty(_history.GetHistory(Channel, 20));
        }

        // ── 適用（仕様 7.3.2） ─────────────────────────────────────────────

        [Fact]
        public void Resolve_DirectMessage_AlwaysDefault()
        {
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, null);
            service.Assign(PresetTarget.Channel(Channel), kansai.Id, "");

            Assert.Equal(service.GetDefaultPreset().Id, service.Resolve(new PresetTarget(true, Channel, null)).Id);
        }

        [Fact]
        public void Resolve_ThreadUsesOwnThenParentThenDefault()
        {
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, null);
            PromptPreset polite = service.Add("丁寧", null, null);
            PresetTarget thread = new PresetTarget(false, Thread, Channel);

            Assert.Equal(service.GetDefaultPreset().Id, service.Resolve(thread).Id);

            service.Assign(PresetTarget.Channel(Channel), kansai.Id, "");
            Assert.Equal(kansai.Id, service.Resolve(thread).Id);

            service.Assign(thread, polite.Id, "");
            Assert.Equal(polite.Id, service.Resolve(thread).Id);
            Assert.Equal(kansai.Id, service.Resolve(PresetTarget.Channel(Channel)).Id);
        }

        [Fact]
        public void Resolve_DanglingAssignment_Ignored()
        {
            PresetService service = CreateService();
            service.GetDefaultPreset();
            _config.Data.PresetSetting.ChannelPresets[Channel] = new ChannelPresetAssignment { PresetId = "missing" };
            _config.Data.PresetSetting.ChannelPresets[OtherChannel] = null!;

            Assert.Equal(service.GetDefaultPreset().Id, service.Resolve(PresetTarget.Channel(Channel)).Id);
            Assert.Equal(service.GetDefaultPreset().Id, service.Resolve(PresetTarget.Channel(OtherChannel)).Id);
            Assert.Empty(service.GetAssignments());
        }

        // ── 割り当て ───────────────────────────────────────────────────────

        [Fact]
        public void Assign_ChangesPreset_ClearsHistoryAndSavesLocation()
        {
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, null);
            AddHistory(Channel);
            AddHistory(OtherChannel);

            bool changed = service.Assign(PresetTarget.Channel(Channel), kansai.Id, "サーバー#general");

            Assert.True(changed);
            Assert.Empty(_history.GetHistory(Channel, 20));
            Assert.Equal(2, _history.GetHistory(OtherChannel, 20).Count);
            ChannelPresetAssignment assignment = service.GetAssignments()[Channel];
            Assert.Equal((kansai.Id, "サーバー#general"), (assignment.PresetId, assignment.Location));
            Assert.Equal("サーバー#general", Saved.Data.PresetSetting.ChannelPresets[Channel].Location);
        }

        [Fact]
        public void Assign_SamePreset_DoesNotClearHistory()
        {
            PresetService service = CreateService();
            AddHistory(Channel);

            // 割り当てがなくても既定のプリセットを使っているため、既定のプリセットを割り当てても変わらない
            bool changed = service.Assign(PresetTarget.Channel(Channel), service.GetDefaultPreset().Id, "サーバー#general");

            Assert.False(changed);
            Assert.Equal(2, _history.GetHistory(Channel, 20).Count);
            Assert.True(service.GetAssignments().ContainsKey(Channel));
        }

        [Fact]
        public void Assign_ThreadSameAsParent_DoesNotClearHistory()
        {
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, null);
            service.Assign(PresetTarget.Channel(Channel), kansai.Id, "");
            AddHistory(Thread);

            Assert.False(service.Assign(new PresetTarget(false, Thread, Channel), kansai.Id, ""));
            Assert.Equal(2, _history.GetHistory(Thread, 20).Count);
        }

        [Fact]
        public void Assign_ParentChannel_DoesNotClearThreadHistory()
        {
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, null);
            AddHistory(Thread);

            service.Assign(PresetTarget.Channel(Channel), kansai.Id, "");

            Assert.Equal(2, _history.GetHistory(Thread, 20).Count);
        }

        [Fact]
        public void Assign_DirectMessageOrMissing_Throws()
        {
            PresetService service = CreateService();
            string id = service.GetDefaultPreset().Id;

            Assert.Throws<ArgumentException>(() => service.Assign(new PresetTarget(true, Channel, null), id, ""));
            Assert.Throws<KeyNotFoundException>(() => service.Assign(PresetTarget.Channel(Channel), "missing", ""));
        }

        [Fact]
        public void Unassign_RevertsToDefaultAndClearsHistory()
        {
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, null);
            service.Assign(PresetTarget.Channel(Channel), kansai.Id, "");
            AddHistory(Channel);
            int events = 0;
            service.PresetsChanged += (_, _) => events++;

            Assert.True(service.Unassign(PresetTarget.Channel(Channel)));

            Assert.Empty(_history.GetHistory(Channel, 20));
            Assert.Equal(service.GetDefaultPreset().Id, service.Resolve(PresetTarget.Channel(Channel)).Id);
            Assert.Equal(1, events);
            Assert.Empty(Saved.Data.PresetSetting.ChannelPresets);
        }

        [Fact]
        public void Unassign_DefaultPresetAssigned_DoesNotClearHistory()
        {
            PresetService service = CreateService();
            service.Assign(PresetTarget.Channel(Channel), service.GetDefaultPreset().Id, "");
            AddHistory(Channel);

            Assert.False(service.Unassign(PresetTarget.Channel(Channel)));

            Assert.Equal(2, _history.GetHistory(Channel, 20).Count);
            Assert.Empty(service.GetAssignments());
        }

        [Fact]
        public void Unassign_NotAssigned_DoesNothing()
        {
            PresetService service = CreateService();
            int events = 0;
            service.PresetsChanged += (_, _) => events++;

            Assert.False(service.Unassign(PresetTarget.Channel(Channel)));
            Assert.Equal(0, events);
        }

        [Fact]
        public void GetAssignments_ReturnsCopies()
        {
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, null);
            service.Assign(PresetTarget.Channel(Channel), kansai.Id, "サーバー#a");

            service.GetAssignments()[Channel].Location = "変更";

            Assert.Equal("サーバー#a", service.GetAssignments()[Channel].Location);
        }

        // ── 同時に呼んだ場合 ───────────────────────────────────────────────

        [Fact]
        public async Task ConcurrentReadAndWrite_DoesNotThrow()
        {
            PresetService service = CreateService();
            PromptPreset kansai = service.Add("関西弁", null, null);
            Task writer = Task.Run(() =>
            {
                for (int i = 0; i < 30; i++)
                {
                    service.Add($"preset{i}", null, null);
                    service.Assign(PresetTarget.Channel((ulong)i), kansai.Id, "");
                }
            }, TestContext.Current.CancellationToken);
            Task reader = Task.Run(() =>
            {
                for (int i = 0; i < 1000; i++)
                {
                    service.Resolve(new PresetTarget(false, (ulong)(i % 30), null));
                    service.GetPresets();
                }
            }, TestContext.Current.CancellationToken);

            await Task.WhenAll(writer, reader);

            Assert.Equal(32, service.GetPresets().Count);
        }

        [Fact]
        public void Constructor_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new PresetService(null!, _history, () => _culture));
            Assert.Throws<ArgumentNullException>(() => new PresetService(_config, null!, () => _culture));
            Assert.Throws<ArgumentNullException>(() => new PresetService(_config, _history, null!));
        }

        // ── プラグインのプリセット（仕様 7.3.5） ─────────────────────────────

        private readonly FakePluginService _plugins = new FakePluginService();

        private PresetService CreateServiceWithPlugins() => new PresetService(_config, _history, () => _culture, _plugins);

        private PromptPreset AddPluginPreset(string promptName = "pirate", string pluginName = "キャラクター", string prompt = "海賊の口調で話す")
        {
            PromptPreset preset = FakePluginService.Preset("example.chars", pluginName, promptName, prompt, "海賊");
            _plugins.Presets.Add(preset);
            return preset;
        }

        [Fact]
        public void GetPresets_PluginPresetsComeAfterUserPresets_AsReadOnly()
        {
            PresetService service = CreateServiceWithPlugins();
            PromptPreset user = service.Add("ユーザー", null, "本文");
            PromptPreset plugin = AddPluginPreset();

            IReadOnlyList<PromptPreset> presets = service.GetPresets();

            Assert.Equal(new[] { "標準", "ユーザー", "キャラクター: pirate" }, presets.Select(p => p.Name));
            Assert.False(presets[1].IsReadOnly);
            Assert.True(presets[2].IsReadOnly);
            Assert.Equal(plugin.Id, presets[2].Id);
            Assert.Equal("海賊の口調で話す", service.FindById(plugin.Id)!.Prompt);
            Assert.Equal(plugin.Id, service.FindByName(" キャラクター: PIRATE ")!.Id);
            Assert.DoesNotContain(_config.Data.PresetSetting.Presets, p => p.Id == plugin.Id);
            Assert.NotEqual(user.Id, plugin.Id);
        }

        [Fact]
        public void PluginPresets_CollidingOrLongNames_AreExcluded()
        {
            PresetService service = CreateServiceWithPlugins();
            service.Add("キャラクター: pirate", null, "利用者のもの");
            AddPluginPreset("pirate");
            AddPluginPreset("robot");
            _plugins.Presets.Add(FakePluginService.Preset("other", "キャラクター", "ROBOT"));
            _plugins.Presets.Add(FakePluginService.Preset("long", new string('名', 95), "long_name"));

            Assert.Equal(new[] { "標準", "キャラクター: pirate", "キャラクター: robot" }, service.GetPresets().Select(p => p.Name));
            Assert.Equal("利用者のもの", service.FindByName("キャラクター: pirate")!.Prompt);
        }

        [Fact]
        public void ValidateName_RejectsPluginPresetName()
        {
            PresetService service = CreateServiceWithPlugins();
            AddPluginPreset();

            Assert.Equal("「キャラクター: Pirate」という名前のプリセットはすでにあります。", service.ValidateName("キャラクター: Pirate"));
        }

        [Fact]
        public void PluginPresets_CannotBeUpdatedDeletedOrSetAsDefault()
        {
            PresetService service = CreateServiceWithPlugins();
            PromptPreset plugin = AddPluginPreset();

            InvalidOperationException update = Assert.Throws<InvalidOperationException>(() => service.Update(plugin.Id, "名前", null, "本文"));
            Assert.Equal("プラグインのプリセットは変更・削除できず、既定のプリセットにもできません。", update.Message);
            Assert.Throws<InvalidOperationException>(() => service.Delete(plugin.Id));
            Assert.Throws<InvalidOperationException>(() => service.SetDefault(plugin.Id));
            Assert.Throws<KeyNotFoundException>(() => service.Delete("plugin:unknown:x"));
            Assert.Equal("標準", service.GetDefaultPreset().Name);
        }

        [Fact]
        public void Duplicate_PluginPreset_CreatesUserPreset()
        {
            PresetService service = CreateServiceWithPlugins();
            PromptPreset plugin = AddPluginPreset();

            PromptPreset copy = service.Duplicate(plugin.Id);

            Assert.False(copy.IsReadOnly);
            Assert.Equal("キャラクター: pirate のコピー", copy.Name);
            Assert.Equal("海賊の口調で話す", copy.Prompt);
            Assert.Equal("海賊", copy.Description);
            Assert.Contains(_config.Data.PresetSetting.Presets, p => p.Id == copy.Id);
        }

        [Fact]
        public void Assign_PluginPreset_ResolvesWhileAvailable_AndFallsBackToDefault()
        {
            PresetService service = CreateServiceWithPlugins();
            PromptPreset plugin = AddPluginPreset();

            Assert.True(service.Assign(PresetTarget.Channel(Channel), plugin.Id, "サーバー#general"));
            Assert.Equal(plugin.Id, service.Resolve(PresetTarget.Channel(Channel)).Id);
            Assert.Equal(plugin.Id, service.Resolve(new PresetTarget(false, Thread, Channel)).Id);
            Assert.Equal(plugin.Id, Assert.Single(service.GetAssignments()).Value.PresetId);

            // プラグインを無効にした（選択肢から消えた）間は、既定のプリセットを使う。割り当ては残す
            _plugins.Presets.Clear();
            Assert.Equal("標準", service.Resolve(PresetTarget.Channel(Channel)).Name);
            Assert.Empty(service.GetAssignments());
            Assert.True(_config.Data.PresetSetting.ChannelPresets.ContainsKey(Channel));

            // 再び選べるようになったら使う
            AddPluginPreset();
            Assert.Equal(plugin.Id, service.Resolve(PresetTarget.Channel(Channel)).Id);
        }

        [Fact]
        public void PresetsChanged_IsRaisedWhenPluginsChange()
        {
            PresetService service = CreateServiceWithPlugins();
            int count = 0;
            service.PresetsChanged += (_, _) => count++;

            _plugins.RaiseChanged();

            Assert.Equal(1, count);
        }

        [Fact]
        public void PluginPresets_AreNotSavedToSettingFile()
        {
            PresetService service = CreateServiceWithPlugins();
            PromptPreset plugin = AddPluginPreset();
            service.Assign(PresetTarget.Channel(Channel), plugin.Id, "サーバー#general");

            Setting<AppConfig> saved = Saved;

            Assert.Equal(new[] { "標準" }, saved.Data.PresetSetting.Presets.Select(p => p.Name));
            Assert.Equal(plugin.Id, saved.Data.PresetSetting.ChannelPresets[Channel].PresetId);
            Assert.DoesNotContain("PluginId", File.ReadAllText(_settingPath));
        }
    }
}
