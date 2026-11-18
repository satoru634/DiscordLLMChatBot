using System.Globalization;
using System.Text.Json;
using McpHostLib;
using McpHostLib.Models;
using McpHostLib.Services;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のプラグインの管理。起動・停止の指示を記録し、状態の変化を発生させられる。
    /// ツールの実行・プロンプトの取得は、差し替えた処理（なければ既定の結果）を返す。
    /// </summary>
    public sealed class FakePluginHost : IPluginHost
    {
        private readonly object _lock = new object();
        private readonly Dictionary<string, PluginStatus> _statuses = new Dictionary<string, PluginStatus>();

        public CultureInfo? Culture { get; set; }

        public event EventHandler<PluginStateChangedEventArgs>? StateChanged;

        /// <summary>StartAsync に渡されたプラグインの記録（呼び出しごと）。</summary>
        public List<IReadOnlyList<PluginStartInfo>> Starts { get; } = new List<IReadOnlyList<PluginStartInfo>>();

        /// <summary>StartAsync・StopAsync の呼び出しの順（"Start" / "Stop"）。</summary>
        public List<string> Calls { get; } = new List<string>();

        /// <summary>StartAsync が返すタスク（null の場合は完了したタスク）。最初の起動を待つ間を再現する。</summary>
        public Task? StartResult { get; set; }

        /// <summary>設定すると、StartAsync がこの例外を投げる。</summary>
        public Exception? StartException { get; set; }

        /// <summary>ツールの実行（プラグインの id・ツール名・引数・トークン → 結果）。null の場合は「ok」を返す。</summary>
        public Func<string, string, JsonElement, CancellationToken, Task<PluginToolResult>>? OnCallTool { get; set; }

        /// <summary>プロンプトの取得（プラグインの id・プロンプト名・トークン → 本文）。null の場合は「本文: 名前」を返す。</summary>
        public Func<string, string, CancellationToken, Task<string>>? OnGetPrompt { get; set; }

        /// <summary>CallToolAsync の呼び出しの記録（プラグインの id・ツール名・引数の JSON）。</summary>
        public List<(string PluginId, string ToolName, string Arguments)> ToolCalls { get; } = new();

        public IReadOnlyList<PluginStatus> GetPlugins()
        {
            lock (_lock)
            {
                return _statuses.Values.ToArray();
            }
        }

        public Task StartAsync(IEnumerable<PluginStartInfo> plugins, CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                Calls.Add("Start");
                Starts.Add(plugins.ToArray());
            }

            if (StartException != null)
            {
                throw StartException;
            }

            return StartResult ?? Task.CompletedTask;
        }

        public Task StopAsync()
        {
            lock (_lock)
            {
                Calls.Add("Stop");
            }

            return Task.CompletedTask;
        }

        public async Task<PluginToolResult> CallToolAsync(string pluginId, string toolName, JsonElement arguments, CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                ToolCalls.Add((pluginId, toolName, arguments.ValueKind == JsonValueKind.Undefined ? string.Empty : arguments.GetRawText()));
            }

            return OnCallTool == null
                ? new PluginToolResult("ok", false)
                : await OnCallTool(pluginId, toolName, arguments, cancellationToken);
        }

        public async Task<string> GetPromptTextAsync(string pluginId, string promptName, CancellationToken cancellationToken = default)
            => OnGetPrompt == null ? "本文: " + promptName : await OnGetPrompt(pluginId, promptName, cancellationToken);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        /// <summary>
        /// プラグインが起動したことにする（状態を Running にして、Started を発生させる）。
        /// </summary>
        public void RaiseStarted(string id, string name, IReadOnlyList<PluginTool>? tools = null, IReadOnlyList<PluginPrompt>? prompts = null)
        {
            lock (_lock)
            {
                _statuses[id] = new PluginStatus(
                    id, name, PluginState.Running, tools ?? Array.Empty<PluginTool>(), prompts ?? Array.Empty<PluginPrompt>(), 0);
            }

            StateChanged?.Invoke(this, new PluginStateChangedEventArgs(id, name, PluginEventKind.Started, PluginState.Running, $"started {name}", null));
        }

        /// <summary>
        /// 状態の変化を発生させる（Started 以外。状態の一覧のツール・プロンプトは空にする）。
        /// </summary>
        public void Raise(string id, string name, PluginEventKind kind, PluginState state, string? detail = null)
        {
            lock (_lock)
            {
                _statuses[id] = new PluginStatus(id, name, state, Array.Empty<PluginTool>(), Array.Empty<PluginPrompt>(), 0);
            }

            StateChanged?.Invoke(this, new PluginStateChangedEventArgs(id, name, kind, state, $"{kind} {name}", detail));
        }

        /// <summary>プラグインが動いていない場合の例外（実際の PluginHost と同じ種類）。</summary>
        public static McpHostException NotRunning(string id) => new McpHostException(McpHostErrorKind.NotRunning, $"not running: {id}");
    }
}
