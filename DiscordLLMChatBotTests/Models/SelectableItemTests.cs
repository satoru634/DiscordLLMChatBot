using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBotTests.Models
{
    public class SelectableItemTests
    {
        [Fact]
        public void Constructor_SetsValuesWithoutCallingCallback()
        {
            int calls = 0;

            SelectableItem item = new SelectableItem(5, "general", true, true, () => calls++);

            Assert.Equal(5UL, item.Id);
            Assert.Equal("general", item.Name);
            Assert.True(item.IsSelected);
            Assert.True(item.IsUnknown);
            Assert.Equal(0, calls);
        }

        [Fact]
        public void IsSelected_Changed_CallsCallback()
        {
            int calls = 0;
            SelectableItem item = new SelectableItem(5, "general", false, false, () => calls++);

            item.IsSelected = true;
            item.IsSelected = true;
            item.IsSelected = false;

            Assert.Equal(2, calls);
        }

        [Fact]
        public void NullCallback_IsAllowed()
        {
            SelectableItem item = new SelectableItem(5, "general", false, false, null);

            item.IsSelected = true;

            Assert.True(item.IsSelected);
        }

        [Fact]
        public void FeatureListItem_DisplayName()
        {
            Assert.Equal("/reset", new FeatureListItem(FeatureKind.Command, "reset").DisplayName);
            Assert.True(new FeatureListItem(FeatureKind.Command, "reset").IsCommand);
            Assert.Equal("get_current_time", new FeatureListItem(FeatureKind.Tool, "get_current_time").DisplayName);
            Assert.False(new FeatureListItem(FeatureKind.Tool, "get_current_time").IsCommand);
        }
    }
}
