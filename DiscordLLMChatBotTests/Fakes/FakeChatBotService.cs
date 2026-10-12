using DiscordBotLib.Models;
using DiscordLLMChatBot.Services;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用の応答制御サービス。受け付けた発言と、中断・完了待ちの呼び出しを記録する。
    /// </summary>
    public sealed class FakeChatBotService : IChatBotService
    {
        private readonly List<string> _calls;

        /// <summary>受け付けた発言。</summary>
        public List<IIncomingMessage> Enqueued { get; } = new List<IIncomingMessage>();

        /// <param name="calls">呼び出しの記録先（"CancelAll"、"WhenIdle"）</param>
        public FakeChatBotService(List<string> calls)
        {
            _calls = calls;
        }

        public void Enqueue(IIncomingMessage message) => Enqueued.Add(message);

        public void CancelAll() => _calls.Add("CancelAll");

        public Task WhenIdleAsync()
        {
            _calls.Add("WhenIdle");
            return Task.CompletedTask;
        }
    }
}
