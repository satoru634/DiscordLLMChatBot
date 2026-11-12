using System.ComponentModel;
using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBotTests.Models
{
    public class ModelListItemTests
    {
        [Fact]
        public void Constructor_SetsNameAndUnknownSupport()
        {
            ModelListItem item = new ModelListItem("gemma4:12b");

            Assert.Equal("gemma4:12b", item.Name);
            Assert.Null(item.SupportsTools);
            Assert.False(item.IsToolSupported);
            Assert.Equal("gemma4:12b", item.ToString());
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, false)]
        [InlineData(null, false)]
        public void IsToolSupported_OnlyWhenConfirmed(bool? supportsTools, bool expected)
        {
            Assert.Equal(expected, new ModelListItem("m", supportsTools).IsToolSupported);
        }

        [Fact]
        public void SupportsTools_Changed_NotifiesIsToolSupported()
        {
            ModelListItem item = new ModelListItem("m");
            List<string?> changed = new List<string?>();
            ((INotifyPropertyChanged)item).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            item.SupportsTools = true;

            Assert.Equal(new[] { nameof(ModelListItem.SupportsTools), nameof(ModelListItem.IsToolSupported) }, changed);
            Assert.True(item.IsToolSupported);
        }

        [Fact]
        public void Constructor_NullName_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ModelListItem(null!));
        }
    }
}
