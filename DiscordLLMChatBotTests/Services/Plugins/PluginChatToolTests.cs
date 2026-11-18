using System.Globalization;
using System.Text.Json;
using DiscordLLMChatBot.Services.Plugins;
using DiscordLLMChatBotTests.Fakes;
using McpHostLib;
using McpHostLib.Models;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services.Plugins
{
    public class PluginChatToolTests
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private readonly FakePluginHost _host = new FakePluginHost();

        private static JsonElement Json(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }

        private PluginChatTool CreateTool(string pluginId = "example.weather-jp", string toolName = "get_weather")
            => new PluginChatTool(_host, pluginId, new PluginTool(toolName, "天気を返します", Json("""{"type":"object","properties":{"city":{"type":"string"}}}""")));

        [Theory]
        [InlineData("example.weather", "get_weather", "example_weather__get_weather")]
        [InlineData("a-b.c", "x.y-z", "a_b_c__x.y-z")]
        [InlineData("plain", "tool", "plain__tool")]
        public void GetToolName_NormalizesOnlyPluginId(string pluginId, string toolName, string expected)
        {
            Assert.Equal(expected, PluginChatTool.GetToolName(pluginId, toolName));
        }

        [Fact]
        public void Name_And_Definition_UseToolInformation()
        {
            PluginChatTool tool = CreateTool();

            Assert.Equal("example_weather_jp__get_weather", tool.Name);
            Assert.Equal("example.weather-jp", tool.PluginId);
            Assert.Equal("get_weather", tool.ToolName);
            ToolDefinition definition = tool.GetDefinition(English);
            Assert.Equal("example_weather_jp__get_weather", definition.Name);
            Assert.Equal("天気を返します", definition.Description);
            Assert.Equal("string", definition.Parameters.GetProperty("properties").GetProperty("city").GetProperty("type").GetString());
        }

        [Fact]
        public async Task ExecuteAsync_CallsPluginToolWithOriginalName()
        {
            _host.OnCallTool = (_, _, args, _) => Task.FromResult(new PluginToolResult("晴れ: " + args.GetProperty("city").GetString(), false));

            string result = await CreateTool().ExecuteAsync(Json("""{"city":"東京"}"""), Japanese, CancellationToken.None);

            Assert.Equal("晴れ: 東京", result);
            (string pluginId, string toolName, string arguments) = Assert.Single(_host.ToolCalls);
            Assert.Equal("example.weather-jp", pluginId);
            Assert.Equal("get_weather", toolName);
            Assert.Equal("""{"city":"東京"}""", arguments);
        }

        [Fact]
        public async Task ExecuteAsync_IsError_ThrowsWithResultText()
        {
            _host.OnCallTool = (_, _, _, _) => Task.FromResult(new PluginToolResult("都市が見つかりません", true));

            PluginToolFailedException ex = await Assert.ThrowsAsync<PluginToolFailedException>(
                () => CreateTool().ExecuteAsync(Json("{}"), Japanese, CancellationToken.None));

            Assert.Equal("都市が見つかりません", ex.Message);
            Assert.Equal("都市が見つかりません", ex.ResultText);
        }

        [Fact]
        public async Task ExecuteAsync_IsErrorWithoutText_UsesLocalizedMessage()
        {
            _host.OnCallTool = (_, _, _, _) => Task.FromResult(new PluginToolResult("", true));

            PluginToolFailedException ja = await Assert.ThrowsAsync<PluginToolFailedException>(
                () => CreateTool().ExecuteAsync(Json("{}"), Japanese, CancellationToken.None));
            PluginToolFailedException en = await Assert.ThrowsAsync<PluginToolFailedException>(
                () => CreateTool().ExecuteAsync(Json("{}"), English, CancellationToken.None));

            Assert.Contains("本文はありませんでした", ja.Message);
            Assert.Contains("without any text", en.Message);
        }

        [Fact]
        public async Task ExecuteAsync_HostError_Propagates()
        {
            _host.OnCallTool = (id, _, _, _) => throw FakePluginHost.NotRunning(id);

            McpHostException ex = await Assert.ThrowsAsync<McpHostException>(
                () => CreateTool().ExecuteAsync(Json("{}"), Japanese, CancellationToken.None));
            Assert.Equal(McpHostErrorKind.NotRunning, ex.Kind);
        }
    }
}
