using System.IO;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBotTests.Fakes;

namespace DiscordLLMChatBotTests.Models
{
    public class PromptPresetTests : IDisposable
    {
        private readonly string _tempDir;

        public PromptPresetTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        [Fact]
        public void Limits_MatchSpecification()
        {
            Assert.Equal(50, PromptPreset.MaxNameLength);
            Assert.Equal(100, PromptPreset.MaxDescriptionLength);
        }

        [Fact]
        public void Clone_CopiesValues()
        {
            PromptPreset original = new PromptPreset { Id = "id", Name = "名前", Description = "説明", Prompt = "本文" };

            PromptPreset clone = original.Clone();
            original.Name = "変更";

            Assert.Equal(("id", "名前", "説明", "本文"), (clone.Id, clone.Name, clone.Description, clone.Prompt));
        }

        [Fact]
        public void Assignment_Clone_CopiesValues()
        {
            ChannelPresetAssignment original = new ChannelPresetAssignment { PresetId = "id", Location = "サーバー#a" };

            ChannelPresetAssignment clone = original.Clone();
            original.Location = "変更";

            Assert.Equal(("id", "サーバー#a"), (clone.PresetId, clone.Location));
        }

        [Fact]
        public void SaveAndLoad_RoundTrip()
        {
            string path = Path.Combine(_tempDir, "setting.json");
            Setting<AppConfig> setting = new Setting<AppConfig>(path, onLoad: false);
            setting.Data.PresetSetting.Presets.Add(new PromptPreset { Id = "p1", Name = "関西弁", Description = "説明", Prompt = "改行\n含む" });
            setting.Data.PresetSetting.DefaultPresetId = "p1";
            setting.Data.PresetSetting.ChannelPresets[18446744073709551615] = new ChannelPresetAssignment { PresetId = "p1", Location = "サーバー#a" };
            setting.Save();

            PresetSettingData loaded = new Setting<AppConfig>(path).Data.PresetSetting;

            PromptPreset preset = Assert.Single(loaded.Presets);
            Assert.Equal(("p1", "関西弁", "説明", "改行\n含む"), (preset.Id, preset.Name, preset.Description, preset.Prompt));
            Assert.Equal("p1", loaded.DefaultPresetId);
            Assert.Equal("サーバー#a", loaded.ChannelPresets[18446744073709551615].Location);
        }

        [Fact]
        public void AppConfig_Constructor_PresetSetting_IsEmpty()
        {
            PresetSettingData data = new AppConfig().PresetSetting;

            Assert.Empty(data.Presets);
            Assert.Equal(string.Empty, data.DefaultPresetId);
            Assert.Empty(data.ChannelPresets);
        }

        [Fact]
        public void Target_FromMessage()
        {
            PresetTarget target = PresetTarget.From(new FakeIncomingMessage { ChannelId = 200, ParentChannelId = 100 });

            Assert.Equal(new PresetTarget(false, 200, 100), target);
            Assert.True(PresetTarget.From(new FakeIncomingMessage { IsDirectMessage = true }).IsDirectMessage);
        }

        [Fact]
        public void Target_FromCommand()
        {
            PresetTarget target = PresetTarget.From(new FakeSlashCommandContext { ChannelId = 200, ParentChannelId = 100 });

            Assert.Equal(new PresetTarget(false, 200, 100), target);
        }

        [Fact]
        public void Target_Channel()
        {
            Assert.Equal(new PresetTarget(false, 100, null), PresetTarget.Channel(100));
        }
    }
}
