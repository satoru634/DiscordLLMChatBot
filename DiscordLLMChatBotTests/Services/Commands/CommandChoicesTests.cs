using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services.Commands;

namespace DiscordLLMChatBotTests.Services.Commands
{
    public class CommandChoicesTests
    {
        [Fact]
        public void ShowListValue_CannotBePresetNameAndFitsDiscordLimit()
        {
            // プリセット名（50 文字以内）と重ならず、Discord の候補の値の上限（100 文字）に収まる
            Assert.InRange(CommandChoices.ShowListValue.Length, PromptPreset.MaxNameLength + 1, 100);
            Assert.Equal(CommandChoices.ShowListValue, CommandChoices.ShowListValue.Trim());
        }

        [Theory]
        [InlineData("関西弁", "関西弁")]
        [InlineData("  関西弁 ", "関西弁")]
        [InlineData("", null)]
        [InlineData("   ", null)]
        [InlineData(CommandChoices.ShowListValue, null)]
        public void GetName(string value, string? expected)
        {
            Assert.Equal(expected, CommandChoices.GetName(new Dictionary<string, object?> { ["name"] = value }, "name"));
        }

        [Fact]
        public void GetName_MissingOrNotString_Null()
        {
            Assert.Null(CommandChoices.GetName(new Dictionary<string, object?>(), "name"));
            Assert.Null(CommandChoices.GetName(new Dictionary<string, object?> { ["name"] = 1L }, "name"));
            Assert.Null(CommandChoices.GetName(new Dictionary<string, object?> { ["name"] = null }, "name"));
        }
    }
}
