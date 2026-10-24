using System.Globalization;
using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBotTests.Models
{
    public class ChatBotSettingsTests
    {
        [Fact]
        public void From_CopiesBotSettingPromptAndCulture()
        {
            BotSettingData bot = new BotSettingData { Model = "gemma3:12b", HistoryMaxCount = 8 };
            CultureInfo english = CultureInfo.GetCultureInfo("en");

            ChatBotSettings settings = ChatBotSettings.From(bot, "丁寧に答えて", english);

            Assert.Equal(new ChatBotSettings("gemma3:12b", "丁寧に答えて", 8, english), settings);
        }

        [Fact]
        public void From_IgnoresLegacySystemPrompt()
        {
            // 以前の設定項目のシステムプロンプトではなく、渡したプリセットの本文を使う（仕様 7.3.2）
            BotSettingData bot = new BotSettingData { SystemPrompt = "以前の設定" };

            ChatBotSettings settings = ChatBotSettings.From(bot, "プリセット", CultureInfo.GetCultureInfo("ja"));

            Assert.Equal("プリセット", settings.SystemPrompt);
        }

        [Fact]
        public void From_IsSnapshot_NotAffectedByLaterChanges()
        {
            BotSettingData bot = new BotSettingData { Model = "gemma3:12b" };
            ChatBotSettings settings = ChatBotSettings.From(bot, string.Empty, CultureInfo.GetCultureInfo("ja"));

            bot.Model = "qwen3:8b";

            Assert.Equal("gemma3:12b", settings.Model);
        }

        [Fact]
        public void From_Null_Throws()
        {
            CultureInfo japanese = CultureInfo.GetCultureInfo("ja");
            Assert.Throws<ArgumentNullException>(() => ChatBotSettings.From(null!, string.Empty, japanese));
            Assert.Throws<ArgumentNullException>(() => ChatBotSettings.From(new BotSettingData(), null!, japanese));
            Assert.Throws<ArgumentNullException>(() => ChatBotSettings.From(new BotSettingData(), string.Empty, null!));
        }
    }
}
