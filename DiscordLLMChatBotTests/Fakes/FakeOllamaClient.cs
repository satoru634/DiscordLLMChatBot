using System.Globalization;
using OllamaLib.Models;
using OllamaLib.Services;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用の Ollama クライアント。受け取ったリクエストを記録し、指定した処理で応答を返す。
    /// </summary>
    public sealed class FakeOllamaClient : IOllamaClient
    {
        private readonly object _lock = new object();

        /// <summary>ChatAsync の呼び出しの記録（モデル名と、送られたメッセージのコピー）。</summary>
        public List<(string Model, IReadOnlyList<ChatMessage> Messages)> ChatCalls { get; } = new();

        /// <summary>
        /// ChatAsync の処理。既定では、最後のメッセージの本文に「応答:」を付けて返す。
        /// </summary>
        public Func<string, IReadOnlyList<ChatMessage>, CancellationToken, Task<ChatResult>> OnChat { get; set; } =
            (model, messages, _) => Task.FromResult(new ChatResult("応答: " + messages[^1].Content, model));

        public Uri BaseAddress { get; set; } = new Uri("http://localhost:11434/");

        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(300);

        public CultureInfo Culture { get; set; } = CultureInfo.GetCultureInfo("ja");

        /// <summary>ChatAsync で渡されたツールの記録（ChatCalls と同じ順。ツールを渡さなかった呼び出しは null）。</summary>
        public List<IReadOnlyList<ToolDefinition>?> ChatToolCalls { get; } = new();

        public Task<ChatResult> ChatAsync(string model, IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken = default)
        {
            return ChatAsync(model, messages, null, cancellationToken);
        }

        public Task<ChatResult> ChatAsync(
            string model, IReadOnlyList<ChatMessage> messages, IReadOnlyList<ToolDefinition>? tools, CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                ChatCalls.Add((model, messages.ToArray()));
                ChatToolCalls.Add(tools?.ToArray());
            }

            return OnChat(model, messages, cancellationToken);
        }

        /// <summary>GetModelCapabilitiesAsync の処理（既定では、ツールに対応していないモデルとして返す）。</summary>
        public Func<string, CancellationToken, Task<OllamaModelCapabilities>> OnGetModelCapabilities { get; set; } =
            (model, _) => Task.FromResult(new OllamaModelCapabilities(model, new[] { "completion" }));

        /// <summary>GetModelCapabilitiesAsync で問い合わせたモデル名の記録。</summary>
        public List<string> GetModelCapabilitiesCalls { get; } = new();

        public Task<OllamaModelCapabilities> GetModelCapabilitiesAsync(string model, CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                GetModelCapabilitiesCalls.Add(model);
            }

            return OnGetModelCapabilities(model, cancellationToken);
        }

        /// <summary>GetModelsAsync の処理（既定では空の一覧を返す）。</summary>
        public Func<CancellationToken, Task<IReadOnlyList<OllamaModelInfo>>> OnGetModels { get; set; } =
            _ => Task.FromResult<IReadOnlyList<OllamaModelInfo>>(Array.Empty<OllamaModelInfo>());

        /// <summary>GetModelsAsync を呼んだときの BaseAddress の記録。</summary>
        public List<Uri> GetModelsCalls { get; } = new();

        public Task<IReadOnlyList<OllamaModelInfo>> GetModelsAsync(CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                GetModelsCalls.Add(BaseAddress);
            }

            return OnGetModels(cancellationToken);
        }

        public void Dispose()
        {
        }
    }
}
