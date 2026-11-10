using OllamaLib.Models;
using OllamaLib.Services;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="IModelCapabilityCache"/> の実装。Ollama の URL とモデル名ごとに、確認できた結果を一定時間覚えておく。
    /// </summary>
    public sealed class ModelCapabilityCache : IModelCapabilityCache
    {
        /// <summary>確認できた結果を覚えておく時間（仕様 7.4.1）。</summary>
        public static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

        private readonly IOllamaClient _ollamaClient;
        private readonly TimeProvider _timeProvider;
        private readonly object _lock = new object();

        /// <summary>「Ollama の URL + モデル名」→（ツールに対応しているか、確認した日時）。</summary>
        private readonly Dictionary<string, (bool SupportsTools, DateTimeOffset CheckedAt)> _entries =
            new Dictionary<string, (bool SupportsTools, DateTimeOffset CheckedAt)>(StringComparer.Ordinal);

        /// <summary>
        /// Ollama クライアントと、現在時刻の取得元を指定して初期化する。
        /// </summary>
        /// <param name="ollamaClient">Ollama クライアント（確認のたびに、その時点の URL を使う）</param>
        /// <param name="timeProvider">現在時刻の取得元（省略時は <see cref="TimeProvider.System"/>）</param>
        public ModelCapabilityCache(IOllamaClient ollamaClient, TimeProvider? timeProvider = null)
        {
            ArgumentNullException.ThrowIfNull(ollamaClient);
            _ollamaClient = ollamaClient;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        /// <inheritdoc />
        public async Task<bool> SupportsToolsAsync(string model, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(model))
            {
                return false;
            }

            // URL を変えたときに、別の Ollama の結果を使わないよう、URL もキーに含める
            string key = _ollamaClient.BaseAddress.AbsoluteUri + "\n" + model;
            lock (_lock)
            {
                if (_entries.TryGetValue(key, out var entry) && _timeProvider.GetUtcNow() - entry.CheckedAt < CacheDuration)
                {
                    return entry.SupportsTools;
                }
            }

            OllamaModelCapabilities capabilities;
            try
            {
                capabilities = await _ollamaClient.GetModelCapabilitiesAsync(model, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // 確認できなかった場合は、ツールに対応していないものとして扱う。次の発言で確認し直せるよう、覚えない（仕様 7.4.2）
                return false;
            }

            lock (_lock)
            {
                _entries[key] = (capabilities.SupportsTools, _timeProvider.GetUtcNow());
            }

            return capabilities.SupportsTools;
        }
    }
}
