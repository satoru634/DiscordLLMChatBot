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

        [Fact]
        public void RunAsync_WithoutApplication_RunsImmediatelyAndCompletes()
        {
            int threadId = -1;

            Task task = UiThread.RunAsync(() => threadId = Environment.CurrentManagedThreadId);

            Assert.True(task.IsCompletedSuccessfully);
            Assert.Equal(Environment.CurrentManagedThreadId, threadId);
        }

        [Fact]
        public async Task RunAsync_Null_Throws()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() => UiThread.RunAsync(null!));
        }
    }
}
