using DiscordLLMChatBot.Services;
using DiscordLLMChatBotTests.Fakes;
using OllamaLib;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services
{
    public class ModelCapabilityCacheTests
    {
        private readonly FakeOllamaClient _ollama = new FakeOllamaClient();
        private readonly FakeTimeProvider _time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, 10, 0, 0, TimeSpan.FromHours(9)));

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private ModelCapabilityCache CreateCache() => new ModelCapabilityCache(_ollama, _time);

        private void Returns(params string[] capabilities)
        {
            _ollama.OnGetModelCapabilities = (model, _) => Task.FromResult(new OllamaModelCapabilities(model, capabilities));
        }

        [Fact]
        public async Task SupportsTools_ReturnsCapability()
        {
            Returns("completion", "tools");
            ModelCapabilityCache cache = CreateCache();

            Assert.True(await cache.SupportsToolsAsync("gemma4:12b", Ct));

            Returns("completion");
            Assert.False(await cache.SupportsToolsAsync("gemma3:12b", Ct));
            Assert.Equal(new[] { "gemma4:12b", "gemma3:12b" }, _ollama.GetModelCapabilitiesCalls);
        }

        [Fact]
        public async Task SupportsTools_CachedForDuration()
        {
            Returns("completion", "tools");
            ModelCapabilityCache cache = CreateCache();

            await cache.SupportsToolsAsync("gemma4:12b", Ct);
            _time.Advance(ModelCapabilityCache.CacheDuration - TimeSpan.FromSeconds(1));
            await cache.SupportsToolsAsync("gemma4:12b", Ct);
            Assert.Single(_ollama.GetModelCapabilitiesCalls);

            // 期限を過ぎたら確認し直す
            Returns("completion");
            _time.Advance(TimeSpan.FromSeconds(1));
            Assert.False(await cache.SupportsToolsAsync("gemma4:12b", Ct));
            Assert.Equal(2, _ollama.GetModelCapabilitiesCalls.Count);
        }

        [Fact]
        public async Task SupportsTools_CachedPerBaseAddress()
        {
            Returns("completion", "tools");
            ModelCapabilityCache cache = CreateCache();

            await cache.SupportsToolsAsync("gemma4:12b", Ct);
            _ollama.BaseAddress = new Uri("http://192.168.10.80:11434/");
            Returns("completion");

            // URL を変えたら、前の Ollama の結果は使わない
            Assert.False(await cache.SupportsToolsAsync("gemma4:12b", Ct));
            Assert.Equal(2, _ollama.GetModelCapabilitiesCalls.Count);
        }

        [Fact]
        public async Task SupportsTools_Failure_ReturnsFalseAndIsNotCached()
        {
            _ollama.OnGetModelCapabilities = (_, _) => throw new OllamaException(OllamaErrorKind.ConnectionFailed, "接続できません");
            ModelCapabilityCache cache = CreateCache();

            Assert.False(await cache.SupportsToolsAsync("gemma4:12b", Ct));

            // 確認できなかった結果は覚えないため、次は確認し直す（仕様 7.4.2）
            Returns("tools");
            Assert.True(await cache.SupportsToolsAsync("gemma4:12b", Ct));
            Assert.Equal(2, _ollama.GetModelCapabilitiesCalls.Count);
        }

        [Fact]
        public async Task SupportsTools_EmptyModel_ReturnsFalseWithoutRequest()
        {
            ModelCapabilityCache cache = CreateCache();

            Assert.False(await cache.SupportsToolsAsync(string.Empty, Ct));
            Assert.Empty(_ollama.GetModelCapabilitiesCalls);
        }

        [Fact]
        public async Task SupportsTools_Canceled_Throws()
        {
            using CancellationTokenSource cts = new CancellationTokenSource();
            _ollama.OnGetModelCapabilities = (_, token) =>
            {
                cts.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.FromResult(new OllamaModelCapabilities("m", new[] { "tools" }));
            };
            ModelCapabilityCache cache = CreateCache();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cache.SupportsToolsAsync("gemma4:12b", cts.Token));
        }

        [Fact]
        public void Constructor_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ModelCapabilityCache(null!));
        }
    }
}
