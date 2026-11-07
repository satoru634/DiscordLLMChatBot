using System.Globalization;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Services.Commands;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のスラッシュコマンドの処理。実行・オートコンプリートの処理を差し替えられる。
    /// </summary>
    public sealed class FakeSlashCommandHandler : ISlashCommandHandler
    {
        public FakeSlashCommandHandler(string name)
        {
            Name = name;
        }

        public string Name { get; }

        /// <summary>実行した回数。</summary>
        public int ExecuteCount { get; private set; }

        /// <summary>実行の処理（既定では "done" と応答する）。</summary>
        public Func<ISlashCommandContext, CultureInfo, CancellationToken, Task> OnExecute { get; set; } =
            (context, _, token) => context.RespondAsync("done", ephemeral: true, token);

        /// <summary>オートコンプリートの処理（既定では空の一覧を返す）。</summary>
        public Func<IAutocompleteContext, CancellationToken, Task<IReadOnlyList<AutocompleteChoice>>> OnAutocomplete { get; set; } =
            (_, _) => Task.FromResult<IReadOnlyList<AutocompleteChoice>>(Array.Empty<AutocompleteChoice>());

        public SlashCommandDefinition GetDefinition(CultureInfo culture)
            => new SlashCommandDefinition(Name, $"{Name} ({culture.Name})");

        public Task ExecuteAsync(ISlashCommandContext context, CultureInfo culture, CancellationToken cancellationToken)
        {
            ExecuteCount++;
            return OnExecute(context, culture, cancellationToken);
        }

        /// <summary>オートコンプリートに渡された言語の記録。</summary>
        public List<CultureInfo> AutocompleteCultures { get; } = new List<CultureInfo>();

        public Task<IReadOnlyList<AutocompleteChoice>> GetAutocompleteChoicesAsync(
            IAutocompleteContext context, CultureInfo culture, CancellationToken cancellationToken)
        {
            lock (AutocompleteCultures)
            {
                AutocompleteCultures.Add(culture);
            }
            return OnAutocomplete(context, cancellationToken);
        }
    }
}
