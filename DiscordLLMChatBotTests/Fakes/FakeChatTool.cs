using System.Globalization;
using System.Text.Json;
using DiscordLLMChatBot.Services.Tools;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のツール。実行の呼び出し（引数・言語）を記録し、指定した処理で結果を返す。
    /// </summary>
    public sealed class FakeChatTool : IChatTool
    {
        private readonly object _lock = new object();

        public FakeChatTool(string name)
        {
            Name = name;
        }

        public string Name { get; }

        /// <summary>定義の説明（言語ごとに変えたい場合は OnGetDefinition を使う）。</summary>
        public string Description { get; set; } = "テスト用のツール";

        /// <summary>定義を返す処理（既定では、名前と <see cref="Description"/> の定義を返す）。</summary>
        public Func<CultureInfo, ToolDefinition>? OnGetDefinition { get; set; }

        /// <summary>実行の処理（既定では「<see cref="Name"/> の結果」を返す）。</summary>
        public Func<JsonElement, CultureInfo, CancellationToken, Task<string>>? OnExecute { get; set; }

        /// <summary>実行の呼び出しの記録（引数の JSON と言語）。</summary>
        public List<(string Arguments, CultureInfo Culture)> Executions { get; } = new();

        public ToolDefinition GetDefinition(CultureInfo culture)
        {
            return OnGetDefinition?.Invoke(culture) ?? new ToolDefinition(Name, Description);
        }

        public Task<string> ExecuteAsync(JsonElement arguments, CultureInfo culture, CancellationToken cancellationToken)
        {
            lock (_lock)
            {
                Executions.Add((arguments.GetRawText(), culture));
            }

            return OnExecute?.Invoke(arguments, culture, cancellationToken) ?? Task.FromResult(Name + " の結果");
        }
    }
}
