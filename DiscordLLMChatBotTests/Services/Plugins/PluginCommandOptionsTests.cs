using System.Text.Json;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Services.Plugins;

namespace DiscordLLMChatBotTests.Services.Plugins
{
    public class PluginCommandOptionsTests
    {
        private static JsonElement Json(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }

        private static IReadOnlyList<SlashCommandOptionDefinition> Convert(string schema)
        {
            Assert.True(PluginCommandOptions.TryConvert(Json(schema), out IReadOnlyList<SlashCommandOptionDefinition> options));
            return options;
        }

        private static void AssertNotConvertible(string schema)
            => Assert.False(PluginCommandOptions.TryConvert(Json(schema), out _));

        // ── 型の変換（仕様 7.2.3） ─────────────────────────────────────────

        [Fact]
        public void TryConvert_BasicTypes_ConvertsEach()
        {
            IReadOnlyList<SlashCommandOptionDefinition> options = Convert("""
                {"type":"object","properties":{
                  "city":{"type":"string","description":"都市"},
                  "days":{"type":"integer"},
                  "ratio":{"type":"number"},
                  "detail":{"type":"boolean"}}}
                """);

            Assert.Equal(new[] { "city", "days", "ratio", "detail" }, options.Select(o => o.Name));
            Assert.Equal(
                new[] { SlashCommandOptionType.String, SlashCommandOptionType.Integer, SlashCommandOptionType.Number, SlashCommandOptionType.Boolean },
                options.Select(o => o.Type));
            Assert.Equal("都市", options[0].Description);
            Assert.All(options, o => Assert.False(o.IsRequired));
            Assert.All(options, o => Assert.Null(o.Choices));
        }

        [Fact]
        public void TryConvert_NoDescription_UsesPropertyName()
        {
            Assert.Equal("days", Convert("""{"properties":{"days":{"type":"integer","description":"  "}}}""")[0].Description);
        }

        [Fact]
        public void TryConvert_LongDescription_TruncatesTo100()
        {
            string description = new string('あ', 150);
            Assert.Equal(new string('あ', 100), Convert("{\"properties\":{\"a\":{\"type\":\"string\",\"description\":\"" + description + "\"}}}")[0].Description);
        }

        [Fact]
        public void TryConvert_NullableTypeArray_UsesNonNullType()
        {
            Assert.Equal(SlashCommandOptionType.String, Convert("""{"properties":{"a":{"type":["string","null"]}}}""")[0].Type);
            Assert.Equal(SlashCommandOptionType.Integer, Convert("""{"properties":{"a":{"type":["null","integer"]}}}""")[0].Type);
        }

        [Fact]
        public void TryConvert_RequiredOptions_ComeFirstKeepingOrder()
        {
            IReadOnlyList<SlashCommandOptionDefinition> options = Convert("""
                {"properties":{"a":{"type":"string"},"b":{"type":"string"},"c":{"type":"string"},"d":{"type":"string"}},
                 "required":["d","b"]}
                """);

            Assert.Equal(new[] { "b", "d", "a", "c" }, options.Select(o => o.Name));
            Assert.Equal(new[] { true, true, false, false }, options.Select(o => o.IsRequired));
        }

        [Fact]
        public void TryConvert_Enums_BecomeChoices()
        {
            IReadOnlyList<SlashCommandOptionDefinition> options = Convert("""
                {"properties":{
                  "unit":{"type":"string","enum":["celsius","fahrenheit"]},
                  "level":{"type":"integer","enum":[1,2,3]},
                  "scale":{"type":"number","enum":[0.5,1.5]},
                  "flag":{"type":"boolean","enum":[true]}}}
                """);

            Assert.Equal(new[] { "celsius", "fahrenheit" }, options[0].Choices!.Select(c => c.Value));
            Assert.Equal(new[] { "celsius", "fahrenheit" }, options[0].Choices!.Select(c => c.Name));
            Assert.Equal(new[] { "1", "2", "3" }, options[1].Choices!.Select(c => c.Value));
            Assert.Equal(new[] { "0.5", "1.5" }, options[2].Choices!.Select(c => c.Value));
            Assert.Null(options[3].Choices);
        }

        [Fact]
        public void TryConvert_NoProperties_ReturnsNoOptions()
        {
            Assert.Empty(Convert("""{"type":"object"}"""));
            Assert.Empty(Convert("""{"type":"object","properties":{}}"""));
            Assert.Empty(Convert("null"));
            Assert.True(PluginCommandOptions.TryConvert(default, out IReadOnlyList<SlashCommandOptionDefinition> options));
            Assert.Empty(options);
        }

        [Theory]
        [InlineData("""{"properties":{"a":{"type":"object"}}}""")]
        [InlineData("""{"properties":{"a":{"type":"array","items":{"type":"string"}}}}""")]
        [InlineData("""{"properties":{"a":{"description":"型なし"}}}""")]
        [InlineData("""{"properties":{"a":{"type":["string","integer"]}}}""")]
        [InlineData("""{"properties":{"City":{"type":"string"}}}""")]
        [InlineData("""{"properties":{"a b":{"type":"string"}}}""")]
        [InlineData("""{"properties":{"abcdefghijklmnopqrstuvwxyz0123456":{"type":"string"}}}""")]
        [InlineData("""{"properties":{"a":{"type":"string","enum":[]}}}""")]
        [InlineData("""{"properties":{"a":{"type":"string","enum":[1]}}}""")]
        [InlineData("""{"properties":{"a":{"type":"integer","enum":[1.5]}}}""")]
        [InlineData("""{"properties":{"a":{"type":"string","enum":[""]}}}""")]
        [InlineData("""{"properties":{"a":"string"}}""")]
        [InlineData("""{"properties":[]}""")]
        [InlineData("""[]""")]
        public void TryConvert_Unsupported_ReturnsFalse(string schema)
        {
            AssertNotConvertible(schema);
        }

        [Fact]
        public void TryConvert_TooManyOptionsOrChoices_ReturnsFalse()
        {
            string Properties(int count) => string.Join(",", Enumerable.Range(0, count).Select(i => $"\"p{i}\":{{\"type\":\"string\"}}"));
            Assert.Equal(25, Convert($"{{\"properties\":{{{Properties(25)}}}}}").Count);
            AssertNotConvertible($"{{\"properties\":{{{Properties(26)}}}}}");

            string Values(int count) => string.Join(",", Enumerable.Range(0, count).Select(i => $"\"v{i}\""));
            Assert.Equal(25, Convert($"{{\"properties\":{{\"a\":{{\"type\":\"string\",\"enum\":[{Values(25)}]}}}}}}")[0].Choices!.Count);
            AssertNotConvertible($"{{\"properties\":{{\"a\":{{\"type\":\"string\",\"enum\":[{Values(26)}]}}}}}}");
            AssertNotConvertible("{\"properties\":{\"a\":{\"type\":\"string\",\"enum\":[\"" + new string('x', 101) + "\"]}}}");
        }

        // ── 引数の JSON ─────────────────────────────────────────────────────

        [Fact]
        public void BuildArguments_ConvertsEachValueType()
        {
            JsonElement arguments = PluginCommandOptions.BuildArguments(new Dictionary<string, object?>
            {
                ["city"] = "東京 \"中央\"",
                ["days"] = 3L,
                ["ratio"] = 0.5,
                ["detail"] = true,
                ["skipped"] = null,
            });

            Assert.Equal("東京 \"中央\"", arguments.GetProperty("city").GetString());
            Assert.Equal(3, arguments.GetProperty("days").GetInt64());
            Assert.Equal(0.5, arguments.GetProperty("ratio").GetDouble());
            Assert.True(arguments.GetProperty("detail").GetBoolean());
            Assert.False(arguments.TryGetProperty("skipped", out _));
        }

        [Fact]
        public void BuildArguments_Empty_ReturnsEmptyObject()
        {
            JsonElement arguments = PluginCommandOptions.BuildArguments(new Dictionary<string, object?>());
            Assert.Equal(JsonValueKind.Object, arguments.ValueKind);
            Assert.Empty(arguments.EnumerateObject());
        }

        [Fact]
        public void Truncate_DoesNotSplitSurrogatePair()
        {
            Assert.Equal("abc", PluginCommandOptions.Truncate("abc", 5));
            Assert.Equal("ab", PluginCommandOptions.Truncate("abc", 2));
            Assert.Equal("a", PluginCommandOptions.Truncate("a😀b", 2));
        }
    }
}
