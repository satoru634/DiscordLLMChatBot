using System.Globalization;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.Services.Commands;
using DiscordLLMChatBot.Services.Tools;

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
