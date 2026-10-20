using DiscordLLMChatBot.Services;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のスラッシュコマンドの登録。登録し直しを要求された回数を数える。
    /// </summary>
    public sealed class FakeCommandRegistrationService : ICommandRegistrationService
    {
        /// <summary>RequestSync が呼ばれた回数。</summary>
        public int SyncRequests { get; private set; }

        public void RequestSync() => SyncRequests++;

        public Task WhenIdleAsync() => Task.CompletedTask;
    }
}
