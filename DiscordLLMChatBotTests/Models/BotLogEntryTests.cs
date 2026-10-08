using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBotTests.Models
{
    public class BotLogEntryTests
    {
        [Fact]
        public void Constructor_OptionalPropertiesDefaultToNull()
        {
            DateTimeOffset now = new DateTimeOffset(2026, 10, 8, 12, 0, 0, TimeSpan.FromHours(9));

            BotLogEntry entry = new BotLogEntry(now, BotLogKind.System, "ボットを起動しました。");

            Assert.Equal(now, entry.Timestamp);
            Assert.Equal(BotLogKind.System, entry.Kind);
            Assert.Equal("ボットを起動しました。", entry.Message);
            Assert.Null(entry.Location);
            Assert.Null(entry.Author);
            Assert.Null(entry.Model);
            Assert.Null(entry.ErrorDetail);
        }

        [Fact]
        public void Equality_SameValues_AreEqual()
        {
            DateTimeOffset now = DateTimeOffset.Now;

            Assert.Equal(
                new BotLogEntry(now, BotLogKind.Received, "こんにちは", "サーバー#general", "たろう"),
                new BotLogEntry(now, BotLogKind.Received, "こんにちは", "サーバー#general", "たろう"));
        }
    }
}
