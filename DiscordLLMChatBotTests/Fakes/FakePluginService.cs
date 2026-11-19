using System.Globalization;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.Services.Commands;
using DiscordLLMChatBot.Services.Tools;
using McpHostLib.Models;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のプラグイン。返すツール・コマンド・プリセットを自由に変えられ、起動・停止・言語の変更の呼び出しを記録する。
    /// </summary>
    public sealed class FakePluginService : IPluginService
    {
        private readonly List<string> _calls;

        /// <param name="calls">呼び出しの記録先（"PluginStart"・"PluginStop"）</param>
        public FakePluginService(List<string>? calls = null)
        {
            _calls = calls ?? new List<string>();
        }

        public event EventHandler? PluginsChanged;

        /// <summary>一度でも起動したプラグインのツール（GetKnownTools が返すもの）。</summary>
        public List<IChatTool> KnownTools { get; } = new();

        /// <summary>動いているプラグインのツール（GetRunningTools が返すもの）。</summary>
        public List<IChatTool> RunningTools { get; } = new();

        /// <summary>一度でも起動したプラグインのコマンド（GetKnownCommands が返すもの）。</summary>
        public List<ISlashCommandHandler> KnownCommands { get; } = new();

        /// <summary>登録するコマンド（GetActiveCommands が返すもの）。</summary>
        public List<ISlashCommandHandler> ActiveCommands { get; } = new();

        /// <summary>プラグインのプリセット（GetPresets が返すもの）。</summary>
        public List<PromptPreset> Presets { get; } = new();

        /// <summary>UpdateCulture に渡された言語の記録。</summary>
        public List<CultureInfo> Cultures { get; } = new();

        /// <summary>StartAsync が返すタスク（null の場合は完了したタスク）。</summary>
        public Task? StartResult { get; set; }

        public IReadOnlyList<IChatTool> GetKnownTools() => KnownTools.ToArray();

        public IReadOnlyList<IChatTool> GetRunningTools() => RunningTools.ToArray();

        public IReadOnlyList<ISlashCommandHandler> GetKnownCommands() => KnownCommands.ToArray();

        public IReadOnlyList<ISlashCommandHandler> GetActiveCommands() => ActiveCommands.ToArray();

        public IReadOnlyList<PromptPreset> GetPresets() => Presets.Select(p => p.Clone()).ToArray();

        public Task StartAsync()
        {
            lock (_calls)
            {
                _calls.Add("PluginStart");
            }

            return StartResult ?? Task.CompletedTask;
        }

        public Task StopAsync()
        {
            lock (_calls)
            {
                _calls.Add("PluginStop");
            }

            return Task.CompletedTask;
        }

        public void UpdateCulture(CultureInfo culture) => Cultures.Add(culture);

        // ── 「プラグイン」画面 ─────────────────────────────────────────

        public bool IsActive { get; set; }

        /// <summary>LoadManifests が返す読み込みの結果。</summary>
        public PluginDiscoveryResult Discovery { get; set; } = new PluginDiscoveryResult(Array.Empty<PluginManifest>(), Array.Empty<PluginLoadError>());

        /// <summary>GetState が返す動作の状態（プラグインの id ごと）。</summary>
        public Dictionary<string, PluginState> States { get; } = new();

        /// <summary>プラグインの設定（プラグインの id ごと。secret は「enc:」を付けて保存する）。</summary>
        public Dictionary<string, PluginConfig> Configs { get; } = new();

        /// <summary>ApplyChangesAsync の処理（null の場合はすぐに終わる）。</summary>
        public Func<Task>? OnApply { get; set; }

        /// <summary>ApplyChangesAsync を呼んだ回数。</summary>
        public int ApplyCount { get; private set; }

        /// <summary>LoadManifests を呼んだ回数。</summary>
        public int LoadCount { get; private set; }

        public PluginDiscoveryResult LoadManifests()
        {
            LoadCount++;
            return Discovery;
        }

        public PluginState? GetState(string pluginId) => States.TryGetValue(pluginId, out PluginState state) ? state : null;

        public PluginConfig? GetConfig(string pluginId) => Configs.TryGetValue(pluginId, out PluginConfig? config) ? config.Clone() : null;

        public void Enable(PluginManifest manifest)
        {
            PluginConfig config = Config(manifest.Id);
            config.IsEnabled = true;
            config.ApprovedVersion = manifest.Version;
            config.ApprovedCommand = manifest.Command;
            config.ApprovedArgs = manifest.Args.ToList();
        }

        public void Disable(string pluginId) => Config(pluginId).IsEnabled = false;

        public void SetValue(string pluginId, string key, string? value)
        {
            if (value == null)
            {
                Config(pluginId).Values.Remove(key);
            }
            else
            {
                Config(pluginId).Values[key] = value;
            }
        }

        public void SetSecret(string pluginId, string key, string? plainText)
            => SetValue(pluginId, key, string.IsNullOrEmpty(plainText) ? null : "enc:" + plainText);

        public PluginSecretState GetSecretState(string pluginId, string key)
        {
            string? saved = GetConfig(pluginId)?.Values.GetValueOrDefault(key);
            return string.IsNullOrEmpty(saved) ? PluginSecretState.NotSet
                : saved.StartsWith("enc:", StringComparison.Ordinal) ? PluginSecretState.Set
                : PluginSecretState.Undecryptable;
        }

        public Task ApplyChangesAsync()
        {
            lock (_calls)
            {
                _calls.Add("PluginApply");
            }

            ApplyCount++;
            return OnApply?.Invoke() ?? Task.CompletedTask;
        }

        private PluginConfig Config(string pluginId)
        {
            if (!Configs.TryGetValue(pluginId, out PluginConfig? config))
            {
                config = new PluginConfig();
                Configs[pluginId] = config;
            }

            return config;
        }

        /// <summary>PluginsChanged を発生させる。</summary>
        public void RaiseChanged() => PluginsChanged?.Invoke(this, EventArgs.Empty);

        /// <summary>プラグインのプリセットを作る。</summary>
        public static PromptPreset Preset(string pluginId, string pluginName, string promptName, string prompt = "plugin prompt", string description = "")
            => new PromptPreset
            {
                Id = PromptPreset.GetPluginPresetId(pluginId, promptName),
                Name = $"{pluginName}: {promptName}",
                Description = description,
                Prompt = prompt,
                PluginId = pluginId,
            };
    }
}
