using DiscordLLMChatBot.Helpers;

namespace DiscordLLMChatBotTests.Helpers
{
    public class UiThreadTests
    {
        [Fact]
        public void Run_WithoutApplication_RunsImmediately()
        {
            // テスト中はアプリ（Application.Current）がないため、その場で実行される
            int threadId = -1;

            UiThread.Run(() => threadId = Environment.CurrentManagedThreadId);

            Assert.Equal(Environment.CurrentManagedThreadId, threadId);
        }
    }
}
