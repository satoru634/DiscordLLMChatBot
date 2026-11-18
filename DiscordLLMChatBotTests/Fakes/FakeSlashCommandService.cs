using System.Globalization;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Services;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のスラッシュコマンドの処理。受け付けたコマンド・オートコンプリートと、中断・完了待ちの呼び出しを記録する。
    /// </summary>
    public sealed class FakeSlashCommandService : ISlashCommandService
    {
        private readonly List<string> _calls;

        /// <summary>受け付けたコマンド。</summary>
        public List<ISlashCommandContext> Enqueued { get; } = new List<ISlashCommandContext>();

        /// <summary>受け付けたオートコンプリート。</summary>
        public List<IAutocompleteContext> EnqueuedAutocompletes { get; } = new List<IAutocompleteContext>();

        /// <summary>GetCommandDefinitions が返す定義。</summary>
        public List<SlashCommandDefinition> Definitions { get; } = new List<SlashCommandDefinition>();

        /// <summary>GetCommandDefinitions に渡された言語の記録。</summary>
        public List<CultureInfo> DefinitionCultures { get; } = new List<CultureInfo>();

        /// <param name="calls">呼び出しの記録先（"SlashCancelAll"、"SlashWhenIdle"）</param>
        public FakeSlashCommandService(List<string>? calls = null)
        {
            _calls = calls ?? new List<string>();
        }

        public IReadOnlyList<string> CommandNames => Definitions.Select(d => d.Name).ToArray();

        public event EventHandler? CommandsChanged;

        /// <summary>CommandsChanged を発生させる。</summary>
        public void RaiseCommandsChanged() => CommandsChanged?.Invoke(this, EventArgs.Empty);

        public IReadOnlyList<SlashCommandDefinition> GetCommandDefinitions(CultureInfo culture)
        {
            lock (DefinitionCultures)
            {
                DefinitionCultures.Add(culture);
            }
            return Definitions.ToArray();
        }

        public void Enqueue(ISlashCommandContext command) => Enqueued.Add(command);

        public void EnqueueAutocomplete(IAutocompleteContext request) => EnqueuedAutocompletes.Add(request);

        public void CancelAll() => _calls.Add("SlashCancelAll");

        public Task WhenIdleAsync()
        {
            _calls.Add("SlashWhenIdle");
            return Task.CompletedTask;
        }
    }
}
