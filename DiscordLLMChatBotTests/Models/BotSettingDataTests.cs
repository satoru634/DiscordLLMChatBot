using System.ComponentModel;
using System.IO;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBotTests.Models
{
    public class BotSettingDataTests : IDisposable
    {
        private readonly string _tempDir;

        public BotSettingDataTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        // ── 既定値（仕様 3.4） ─────────────────────────────────────────────

        [Fact]
        public void Constructor_DefaultValues_MatchSpecification()
        {
            BotSettingData data = new BotSettingData();

            Assert.Equal(string.Empty, data.EncryptedDiscordToken);
            Assert.Equal("http://localhost:11434", data.OllamaUrl);
            Assert.Equal(string.Empty, data.Model);
            // 以前の設定項目のシステムプロンプトは、移行用に読み込むだけ（既定は null。仕様 7.3.3）
            Assert.Null(data.SystemPrompt);
            Assert.Equal(20, data.HistoryMaxCount);
            Assert.Equal(30, data.LogRetentionDays);
            Assert.False(data.AutoStart);
            Assert.Empty(data.CommandGuildIds);
            // ツールを呼べる回数（既定 5）・使用したツールの表示（既定 有効）。仕様 3.4・7.4.1
            Assert.Equal(5, data.ToolCallLimit);
            Assert.True(data.ShowUsedTools);
        }

        [Fact]
        public void AppConfig_Constructor_BotSetting_HasDefaults()
        {
            AppConfig config = new AppConfig();

            Assert.NotNull(config.BotSetting);
            Assert.Equal(BotSettingData.DefaultOllamaUrl, config.BotSetting.OllamaUrl);
        }

        // ── 変更通知 ───────────────────────────────────────────────────────

        public static TheoryData<string, Action<BotSettingData>> PropertySetters => new()
        {
            { nameof(BotSettingData.EncryptedDiscordToken), d => d.EncryptedDiscordToken = "AQAAANCMnd8B" },
            { nameof(BotSettingData.OllamaUrl), d => d.OllamaUrl = "http://192.168.0.10:11434" },
            { nameof(BotSettingData.Model), d => d.Model = "gemma3:12b" },
            { nameof(BotSettingData.SystemPrompt), d => d.SystemPrompt = "関西弁で答えてください。" },
            { nameof(BotSettingData.HistoryMaxCount), d => d.HistoryMaxCount = 10 },
            { nameof(BotSettingData.LogRetentionDays), d => d.LogRetentionDays = 7 },
            { nameof(BotSettingData.AutoStart), d => d.AutoStart = true },
            { nameof(BotSettingData.ToolCallLimit), d => d.ToolCallLimit = 10 },
            { nameof(BotSettingData.ShowUsedTools), d => d.ShowUsedTools = false },
            { nameof(BotSettingData.CommandGuildIds), d => d.CommandGuildIds = new List<ulong> { 1 } },
        };

        [Theory]
        [MemberData(nameof(PropertySetters))]
        public void Property_Set_RaisesPropertyChanged(string propertyName, Action<BotSettingData> set)
        {
            BotSettingData data = new BotSettingData();
            List<string?> changed = new List<string?>();
            ((INotifyPropertyChanged)data).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            set(data);

            Assert.Contains(propertyName, changed);
        }

        [Fact]
        public void AppConfig_BotSetting_Set_RaisesPropertyChanged()
        {
            AppConfig config = new AppConfig();
            List<string?> changed = new List<string?>();
            ((INotifyPropertyChanged)config).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            config.BotSetting = new BotSettingData();

            Assert.Contains(nameof(AppConfig.BotSetting), changed);
        }

        // ── 設定ファイルへの保存・読み込み ─────────────────────────────────

        [Fact]
        public void SaveThenLoad_RoundTripsAllBotSettings()
        {
            string path = Path.Combine(_tempDir, "setting.json");
            Setting<AppConfig> setting = new Setting<AppConfig>(path, onLoad: false);
            BotSettingData bot = setting.Data.BotSetting;
            bot.EncryptedDiscordToken = "AQAAANCMnd8BFdERjHoAwE";
            bot.OllamaUrl = "http://192.168.0.10:11434";
            bot.Model = "gemma3:12b";
            bot.SystemPrompt = "改行を含む\nシステムプロンプト";
            bot.HistoryMaxCount = 8;
            bot.LogRetentionDays = 90;
            bot.AutoStart = true;
            bot.CommandGuildIds = new List<ulong> { 1234567890123456789, 18446744073709551615 };
            bot.ToolCallLimit = 12;
            bot.ShowUsedTools = false;

            setting.Save();
            Setting<AppConfig> loaded = new Setting<AppConfig>(path);

            BotSettingData result = loaded.Data.BotSetting;
            Assert.Equal("AQAAANCMnd8BFdERjHoAwE", result.EncryptedDiscordToken);
            Assert.Equal("http://192.168.0.10:11434", result.OllamaUrl);
            Assert.Equal("gemma3:12b", result.Model);
            Assert.Equal("改行を含む\nシステムプロンプト", result.SystemPrompt);
            Assert.Equal(8, result.HistoryMaxCount);
            Assert.Equal(90, result.LogRetentionDays);
            Assert.True(result.AutoStart);
            Assert.Equal(new ulong[] { 1234567890123456789, 18446744073709551615 }, result.CommandGuildIds);
            Assert.Equal(12, result.ToolCallLimit);
            Assert.False(result.ShowUsedTools);
        }

        [Fact]
        public void Save_EmptySystemPrompt_IsPreservedOnLoad()
        {
            // システムプロンプトを空にした場合、読み込み時に既定値へ戻らない（仕様 3.4: 空も可）
            string path = Path.Combine(_tempDir, "setting.json");
            Setting<AppConfig> setting = new Setting<AppConfig>(path, onLoad: false);
            setting.Data.BotSetting.SystemPrompt = string.Empty;

            setting.Save();

            Assert.Equal(string.Empty, new Setting<AppConfig>(path).Data.BotSetting.SystemPrompt);
        }

        [Fact]
        public void Load_OldSettingFileWithoutBotSetting_UsesDefaults()
        {
            // ボット設定を追加する前の設定ファイルを読み込んでも、既定値で動く
            string path = Path.Combine(_tempDir, "old_setting.json");
            File.WriteAllText(path, """
                {
                  "WindowSetting": { "WindowPos": { "X": 10, "Y": 20 }, "WindowSize": { "Width": 800, "Height": 600 }, "State": 0, "Theme": 1, "IsPaneOpen": true },
                  "Language": "en"
                }
                """);

            AppConfig config = new Setting<AppConfig>(path).Data;

            Assert.Equal("en", config.Language);
            Assert.Equal(800, config.WindowSetting.WindowSize.Width);
            Assert.NotNull(config.BotSetting);
            Assert.Equal(BotSettingData.DefaultOllamaUrl, config.BotSetting.OllamaUrl);
            Assert.Equal(20, config.BotSetting.HistoryMaxCount);
            Assert.Equal(30, config.BotSetting.LogRetentionDays);
        }

        [Fact]
        public void Save_NullSystemPrompt_IsNotWritten()
        {
            string path = Path.Combine(_tempDir, "setting.json");
            Setting<AppConfig> setting = new Setting<AppConfig>(path, onLoad: false);

            setting.Save();

            Assert.DoesNotContain("SystemPrompt", File.ReadAllText(path));
        }

        [Fact]
        public void Load_PartialBotSetting_FillsMissingWithDefaults()
        {
            string path = Path.Combine(_tempDir, "partial.json");
            File.WriteAllText(path, """{ "BotSetting": { "Model": "qwen3:8b" } }""");

            BotSettingData bot = new Setting<AppConfig>(path).Data.BotSetting;

            Assert.Equal("qwen3:8b", bot.Model);
            Assert.Equal(BotSettingData.DefaultOllamaUrl, bot.OllamaUrl);
            Assert.Null(bot.SystemPrompt);
            Assert.Equal(20, bot.HistoryMaxCount);
            Assert.Equal(5, bot.ToolCallLimit);
            Assert.True(bot.ShowUsedTools);
        }
    }
}
