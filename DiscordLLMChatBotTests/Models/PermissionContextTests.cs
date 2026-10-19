using DiscordLLMChatBot.Models;
using DiscordLLMChatBotTests.Fakes;

namespace DiscordLLMChatBotTests.Models
{
    public class PermissionContextTests
    {
        [Fact]
        public void From_GuildMessage()
        {
            FakeIncomingMessage message = new FakeIncomingMessage
            {
                GuildId = 10,
                ChannelId = 200,
                ParentChannelId = 100,
                AuthorRoleIds = new ulong[] { 1, 2 },
                IsAuthorAdministrator = true,
            };

            PermissionContext context = PermissionContext.From(message);

            Assert.Equal(10UL, context.GuildId);
            Assert.Equal(200UL, context.ChannelId);
            Assert.Equal(100UL, context.ParentChannelId);
            Assert.Equal(new ulong[] { 1, 2 }, context.RoleIds);
            Assert.True(context.IsAdministrator);
            Assert.False(context.IsDirectMessage);
        }

        [Fact]
        public void From_DirectMessage_IsDirectMessage()
        {
            PermissionContext context = PermissionContext.From(new FakeIncomingMessage { IsDirectMessage = true, ChannelId = 300 });

            Assert.True(context.IsDirectMessage);
            Assert.Null(context.GuildId);
            Assert.Equal(300UL, context.ChannelId);
        }

        [Fact]
        public void From_SlashCommand()
        {
            FakeSlashCommandContext command = new FakeSlashCommandContext
            {
                GuildId = 10,
                ChannelId = 100,
                UserRoleIds = new ulong[] { 5 },
                IsUserAdministrator = false,
            };

            PermissionContext context = PermissionContext.From(command);

            Assert.Equal(10UL, context.GuildId);
            Assert.Equal(100UL, context.ChannelId);
            Assert.Null(context.ParentChannelId);
            Assert.Equal(new ulong[] { 5 }, context.RoleIds);
            Assert.False(context.IsAdministrator);
        }

        [Fact]
        public void From_Autocomplete()
        {
            FakeAutocompleteContext request = new FakeAutocompleteContext
            {
                GuildId = 10,
                ChannelId = 200,
                ParentChannelId = 100,
                UserRoleIds = new ulong[] { 7 },
                IsUserAdministrator = true,
            };

            PermissionContext context = PermissionContext.From(request);

            Assert.Equal(10UL, context.GuildId);
            Assert.Equal(100UL, context.ParentChannelId);
            Assert.Equal(new ulong[] { 7 }, context.RoleIds);
            Assert.True(context.IsAdministrator);
        }

        [Fact]
        public void EffectiveChannelId_Thread_IsParent()
        {
            Assert.Equal(100UL, new PermissionContext(10, 200, 100, Array.Empty<ulong>(), false).EffectiveChannelId);
            Assert.Equal(200UL, new PermissionContext(10, 200, null, Array.Empty<ulong>(), false).EffectiveChannelId);
        }
    }
}
