using System.Globalization;
using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBotTests.Models
{
    public class ChatBotSettingsTests
    {
        [Fact]
        public void From_CopiesBotSettingAndCulture()
        {
            BotSettingData bot = new BotSettingData { Model = "gemma3:12b", SystemPrompt = "丁寧に答えて", HistoryMaxCount = 8 };
            CultureInfo english = CultureInfo.GetCultureInfo("en");

            ChatBotSettings settings = ChatBotSettings.From(bot, english);

            Assert.Equal(new ChatBotSettings("gemma3:12b", "丁寧に答えて", 8, english), settings);
        }

        [Fact]
        public void From_IsSnapshot_NotAffectedByLaterChanges()
        {
            BotSettingData bot = new BotSettingData { Model = "gemma3:12b" };
            ChatBotSettings settings = ChatBotSettings.From(bot, CultureInfo.GetCultureInfo("ja"));

            bot.Model = "qwen3:8b";

            Assert.Equal("gemma3:12b", settings.Model);
        }

        [Fact]
        public void From_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ChatBotSettings.From(null!, CultureInfo.GetCultureInfo("ja")));
            Assert.Throws<ArgumentNullException>(() => ChatBotSettings.From(new BotSettingData(), null!));
        }
    }
}
