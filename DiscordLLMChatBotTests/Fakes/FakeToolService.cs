using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.Services.Tools;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のツールの一覧。権限による絞り込みは行わず、<see cref="Tools"/> をそのまま返す（問い合わせた場所・人を記録する）。
    /// </summary>
    public sealed class FakeToolService : IToolService
    {
        private readonly object _lock = new object();

        /// <summary>使えるツールとして返すツール。</summary>
        public List<IChatTool> Tools { get; } = new();

        /// <summary>GetAvailableTools に渡された場所・人の記録。</summary>
        public List<PermissionContext> Contexts { get; } = new();

        public IReadOnlyList<string> ToolNames => Tools.Select(t => t.Name).ToArray();

        public event EventHandler? ToolsChanged;

        /// <summary>ToolsChanged を発生させる。</summary>
        public void RaiseToolsChanged() => ToolsChanged?.Invoke(this, EventArgs.Empty);

        public IReadOnlyList<IChatTool> GetAvailableTools(PermissionContext context)
        {
            lock (_lock)
            {
                Contexts.Add(context);
                return Tools.ToArray();
            }
        }
    }

    /// <summary>
    /// テスト用のモデルの機能の確認。<see cref="SupportsTools"/> を返し、問い合わせたモデル名を記録する。
    /// </summary>
    public sealed class FakeModelCapabilityCache : IModelCapabilityCache
    {
        private readonly object _lock = new object();

        /// <summary>ツールに対応しているとして返すかどうか。</summary>
        public bool SupportsTools { get; set; } = true;

        /// <summary>モデルごとに結果を変えたい場合の処理（設定すると <see cref="SupportsTools"/> より優先する）。</summary>
        public Func<string, CancellationToken, Task<bool>>? OnSupportsTools { get; set; }

        /// <summary>問い合わせたモデル名の記録。</summary>
        public List<string> Calls { get; } = new();

        public Task<bool> SupportsToolsAsync(string model, CancellationToken cancellationToken)
        {
            lock (_lock)
            {
                Calls.Add(model);
            }

            return OnSupportsTools?.Invoke(model, cancellationToken) ?? Task.FromResult(SupportsTools);
        }
    }
}
