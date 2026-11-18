using System.Globalization;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services.Plugins;
using DiscordLLMChatBotTests.Fakes;
using McpHostLib.Models;

namespace DiscordLLMChatBotTests.Services.Plugins
{
    public class PluginCommandHandlerTests
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private readonly FakePluginHost _host = new FakePluginHost();
        private readonly FakeBotLogService _log = new FakeBotLogService();

        private static readonly SlashCommandOptionDefinition[] Options =
        {
            new SlashCommandOptionDefinition("city", "都市", SlashCommandOptionType.String, IsRequired: true),
        };

        private PluginCommandHandler CreateHandler(TimeSpan? timeout = null, int? maxLength = null)
            => new PluginCommandHandler(_host, "example.weather", "weather", "天気を調べます", "get_weather", Options, _log, timeout, maxLength);

        private static FakeSlashCommandContext Command(IReadOnlyDictionary<string, object?>? options = null)
            => new FakeSlashCommandContext
            {
                CommandName = "weather",
                Options = options ?? new Dictionary<string, object?> { ["city"] = "東京", ["days"] = 2L },
            };

        [Fact]
        public void Definition_UsesManifestDescriptionAndOptions()
        {
            SlashCommandDefinition definition = CreateHandler().GetDefinition(English);

            Assert.Equal("weather", definition.Name);
            Assert.Equal("天気を調べます", definition.Description);
            Assert.Same(Options[0], Assert.Single(definition.Options!));
            Assert.Equal("example_weather__get_weather", CreateHandler().LogToolName);
        }

        [Fact]
        public async Task ExecuteAsync_DefersPublicly_CallsToolWithOptions_AndRespondsWithResult()
        {
            _host.OnCallTool = (_, _, _, _) => Task.FromResult(new PluginToolResult("東京は晴れです。", false));
            FakeSlashCommandContext command = Command();

            await CreateHandler().ExecuteAsync(command, Japanese, CancellationToken.None);

            Assert.Equal(new[] { "Defer:public", "Respond:public:東京は晴れです。" }, command.Calls);
            (string pluginId, string toolName, string arguments) = Assert.Single(_host.ToolCalls);
            Assert.Equal("example.weather", pluginId);
            Assert.Equal("get_weather", toolName);
            Assert.Equal("""{"city":"東京","days":2}""", arguments);
        }

        [Fact]
        public async Task ExecuteAsync_Success_WritesToolLogWithCommandCaller()
        {
            FakeSlashCommandContext command = Command();

            await CreateHandler().ExecuteAsync(command, Japanese, CancellationToken.None);

            BotLogEntry entry = Assert.Single(_log.Entries);
            Assert.Equal(BotLogKind.Tool, entry.Kind);
            Assert.Equal("ツール「example_weather__get_weather」を実行しました。", entry.Message);
            Assert.Equal(command.Location, entry.Location);
            Assert.Equal("たろう", entry.Author);
            Assert.Null(entry.ErrorDetail);
            Assert.NotNull(entry.Tool);
            Assert.Equal("example_weather__get_weather", entry.Tool!.Name);
            Assert.Equal(ToolCaller.Command, entry.Tool.Caller);
            Assert.Equal("""{"city":"東京","days":2}""", entry.Tool.Arguments);
            Assert.True(entry.Tool.Succeeded);
        }

        [Fact]
        public async Task ExecuteAsync_EmptyResult_RespondsWithPlaceholder()
        {
            _host.OnCallTool = (_, _, _, _) => Task.FromResult(new PluginToolResult("  ", false));
            FakeSlashCommandContext ja = Command();
            FakeSlashCommandContext en = Command();

            await CreateHandler().ExecuteAsync(ja, Japanese, CancellationToken.None);
            await CreateHandler().ExecuteAsync(en, English, CancellationToken.None);

            Assert.Equal("Respond:public:（結果は空でした）", ja.Calls[^1]);
            Assert.Equal("Respond:public:(The result was empty.)", en.Calls[^1]);
        }

        [Fact]
        public async Task ExecuteAsync_LongResult_IsTruncated()
        {
            _host.OnCallTool = (_, _, _, _) => Task.FromResult(new PluginToolResult(new string('a', 30), false));
            FakeSlashCommandContext command = Command();

            await CreateHandler(maxLength: 10).ExecuteAsync(command, Japanese, CancellationToken.None);

            Assert.StartsWith("Respond:public:" + new string('a', 10) + "\n", command.Calls[^1]);
            Assert.DoesNotContain(new string('a', 11), command.Calls[^1]);
        }

        [Fact]
        public async Task ExecuteAsync_IsError_RespondsWithResultText_AndLogsFailure()
        {
            _host.OnCallTool = (_, _, _, _) => Task.FromResult(new PluginToolResult("都市が見つかりません", true));
            FakeSlashCommandContext command = Command();

            await CreateHandler().ExecuteAsync(command, Japanese, CancellationToken.None);

            Assert.Equal("Respond:public:実行に失敗しました: 都市が見つかりません", command.Calls[^1]);
            BotLogEntry entry = Assert.Single(_log.Entries);
            Assert.Equal("ツール「example_weather__get_weather」の実行に失敗しました。", entry.Message);
            Assert.Contains("都市が見つかりません", entry.ErrorDetail);
            Assert.False(entry.Tool!.Succeeded);
        }

        [Fact]
        public async Task ExecuteAsync_HostError_RespondsWithGenericMessage_AndLogsDetail()
        {
            _host.OnCallTool = (id, _, _, _) => throw FakePluginHost.NotRunning(id);
            FakeSlashCommandContext command = Command();

            await CreateHandler().ExecuteAsync(command, English, CancellationToken.None);

            Assert.Equal("Respond:public:Failed to run the command.", command.Calls[^1]);
            BotLogEntry entry = Assert.Single(_log.Entries);
            Assert.Equal("The tool \"example_weather__get_weather\" failed.", entry.Message);
            Assert.Contains("not running: example.weather", entry.ErrorDetail);
            Assert.False(entry.Tool!.Succeeded);
        }

        [Fact]
        public async Task ExecuteAsync_Timeout_RespondsWithTimeoutMessage()
        {
            _host.OnCallTool = async (_, _, _, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return new PluginToolResult("never", false);
            };
            FakeSlashCommandContext command = Command();

            await CreateHandler(timeout: TimeSpan.FromMilliseconds(100)).ExecuteAsync(command, Japanese, CancellationToken.None);

            Assert.Equal("Respond:public:実行がタイムアウトしました（0.1 秒）。", command.Calls[^1]);
            BotLogEntry entry = Assert.Single(_log.Entries);
            Assert.Equal("ツール「example_weather__get_weather」の実行がタイムアウトしました（0.1 秒）。", entry.Message);
            Assert.False(entry.Tool!.Succeeded);
        }

        [Fact]
        public async Task ExecuteAsync_ToolIgnoringCancellation_StillTimesOut()
        {
            TaskCompletionSource<PluginToolResult> never = new TaskCompletionSource<PluginToolResult>();
            _host.OnCallTool = (_, _, _, _) => never.Task;
            FakeSlashCommandContext command = Command();

            await CreateHandler(timeout: TimeSpan.FromMilliseconds(100)).ExecuteAsync(command, Japanese, CancellationToken.None);

            Assert.StartsWith("Respond:public:実行がタイムアウトしました", command.Calls[^1]);
        }

        [Fact]
        public async Task ExecuteAsync_BotStopped_ThrowsWithoutRespondingOrLogging()
        {
            using CancellationTokenSource stop = new CancellationTokenSource();
            _host.OnCallTool = async (_, _, _, token) =>
            {
                stop.Cancel();
                await Task.Delay(Timeout.Infinite, token);
                return new PluginToolResult("never", false);
            };
            FakeSlashCommandContext command = Command();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateHandler().ExecuteAsync(command, Japanese, stop.Token));

            Assert.Equal(new[] { "Defer:public" }, command.Calls);
            Assert.Empty(_log.Entries);
        }

        [Fact]
        public async Task GetAutocompleteChoicesAsync_ReturnsNothing()
        {
            Assert.Empty(await CreateHandler().GetAutocompleteChoicesAsync(new FakeAutocompleteContext(), Japanese, CancellationToken.None));
        }
    }
}
