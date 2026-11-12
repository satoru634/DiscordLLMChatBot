using System.Globalization;
using System.Text.Json;
using DiscordLLMChatBot.Services.Tools;
using DiscordLLMChatBotTests.Fakes;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services.Tools
{
    public class CurrentTimeToolTests
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 11, 11, 10, 23, 45, TimeSpan.FromHours(9));

        private static JsonElement NoArguments => JsonDocument.Parse("{}").RootElement;

        [Fact]
        public void Definition_NameAndLocalizedDescriptionWithoutParameters()
        {
            CurrentTimeTool tool = new CurrentTimeTool();

            Assert.Equal("get_current_time", tool.Name);
            ToolDefinition ja = tool.GetDefinition(Japanese);
            Assert.Equal("get_current_time", ja.Name);
            Assert.Equal("現在の日時（ボットを動かしている PC のローカル時刻）とタイムゾーンを返します。今日の日付・曜日や、現在の時刻が必要なときに使います。", ja.Description);
            Assert.Equal(JsonValueKind.Undefined, ja.Parameters.ValueKind);
            Assert.StartsWith("Returns the current date and time", tool.GetDefinition(English).Description);
        }

        [Fact]
        public async Task Execute_ReturnsLocalTimeAndTimeZone_Japanese()
        {
            CurrentTimeTool tool = new CurrentTimeTool(new FakeTimeProvider(Now));

            string result = await tool.ExecuteAsync(NoArguments, Japanese, Ct);

            string local = Now.ToString("D", Japanese) + " " + Now.ToString("T", Japanese);
            Assert.Equal(
                $"現在の日時: 2026-11-11T10:23:45+09:00（{local}）\nタイムゾーン: Test JST（UTC+09:00）",
                result);
            // 曜日を含む（LLM が曜日を答えられるようにするため）
            Assert.Contains("水曜日", result);
        }

        [Fact]
        public async Task Execute_English()
        {
            CurrentTimeTool tool = new CurrentTimeTool(new FakeTimeProvider(Now));

            string result = await tool.ExecuteAsync(NoArguments, English, Ct);

            string local = Now.ToString("D", English) + " " + Now.ToString("T", English);
            Assert.Equal($"Current date and time: 2026-11-11T10:23:45+09:00 ({local})\nTime zone: Test JST (UTC+09:00)", result);
            Assert.Contains("Wednesday", result);
        }

        [Fact]
        public async Task Execute_ConvertsToLocalTimeZone()
        {
            // UTC で 2026-11-11 01:30 は、UTC-5 のタイムゾーンでは前日の 20:30
            TimeZoneInfo est = TimeZoneInfo.CreateCustomTimeZone("Test EST", TimeSpan.FromHours(-5), "Test EST", "Test EST");
            FakeTimeProvider time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 11, 1, 30, 0, TimeSpan.Zero), est);

            string result = await new CurrentTimeTool(time).ExecuteAsync(NoArguments, Japanese, Ct);

            Assert.StartsWith("現在の日時: 2026-11-10T20:30:00-05:00（", result);
            Assert.EndsWith("タイムゾーン: Test EST（UTC-05:00）", result);
        }

        [Fact]
        public async Task Execute_IgnoresArguments()
        {
            CurrentTimeTool tool = new CurrentTimeTool(new FakeTimeProvider(Now));

            string withArguments = await tool.ExecuteAsync(JsonDocument.Parse("""{"timezone":"UTC"}""").RootElement, Japanese, Ct);

            Assert.Equal(await tool.ExecuteAsync(NoArguments, Japanese, Ct), withArguments);
        }

        [Fact]
        public void Format_HalfHourOffset()
        {
            TimeZoneInfo ist = TimeZoneInfo.CreateCustomTimeZone("Test IST", new TimeSpan(5, 30, 0), "Test IST", "Test IST");
            DateTimeOffset now = new DateTimeOffset(2026, 11, 11, 6, 53, 45, new TimeSpan(5, 30, 0));

            Assert.EndsWith("タイムゾーン: Test IST（UTC+05:30）", CurrentTimeTool.Format(now, ist, Japanese));
        }
    }
}
