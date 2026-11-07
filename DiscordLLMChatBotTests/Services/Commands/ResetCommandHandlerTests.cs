using System.Globalization;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBot.Services.Commands;
using DiscordLLMChatBotTests.Fakes;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services.Commands
{
    public class ResetCommandHandlerTests
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private readonly ConversationHistoryStore _history = new ConversationHistoryStore();

        private void AddHistory(ulong channelId)
            => _history.AddExchange(channelId, new ChatMessage(ChatRole.User, "u"), new ChatMessage(ChatRole.Assistant, "a"), 20);

        [Fact]
        public void Definition_NameAndLocalizedDescription()
        {
            ResetCommandHandler handler = new ResetCommandHandler(_history);

            Assert.Equal("reset", handler.Name);
            Assert.Equal("reset", handler.GetDefinition(Japanese).Name);
            Assert.Equal("このチャンネルの会話履歴を消去します", handler.GetDefinition(Japanese).Description);
            Assert.Equal("Clears the conversation history of this channel", handler.GetDefinition(English).Description);
            Assert.Empty(handler.GetDefinition(Japanese).Options ?? Array.Empty<DiscordBotLib.Models.SlashCommandOptionDefinition>());
        }

        [Fact]
        public async Task Execute_ClearsOnlyThisChannelAndRespondsEphemeral()
        {
            AddHistory(100);
            AddHistory(101);
            FakeSlashCommandContext context = new FakeSlashCommandContext { CommandName = "reset", ChannelId = 100 };

            await new ResetCommandHandler(_history).ExecuteAsync(context, Japanese, TestContext.Current.CancellationToken);

            Assert.Empty(_history.GetHistory(100, 20));
            Assert.Equal(2, _history.GetHistory(101, 20).Count);
            Assert.Equal(new[] { "Respond:ephemeral:このチャンネルの会話履歴を消去しました。" }, context.Calls);
        }

        [Fact]
        public async Task Execute_English()
        {
            FakeSlashCommandContext context = new FakeSlashCommandContext { CommandName = "reset" };

            await new ResetCommandHandler(_history).ExecuteAsync(context, English, TestContext.Current.CancellationToken);

            Assert.Equal(new[] { "Respond:ephemeral:Cleared the conversation history of this channel." }, context.Calls);
        }

        [Fact]
        public async Task Execute_ChangesHistoryVersion()
        {
            long before = _history.GetVersion(100);

            await new ResetCommandHandler(_history).ExecuteAsync(
                new FakeSlashCommandContext { ChannelId = 100 }, Japanese, TestContext.Current.CancellationToken);

            Assert.NotEqual(before, _history.GetVersion(100));
        }

        [Fact]
        public async Task Autocomplete_ReturnsEmpty()
        {
            IReadOnlyList<DiscordBotLib.Models.AutocompleteChoice> choices = await new ResetCommandHandler(_history)
                .GetAutocompleteChoicesAsync(new FakeAutocompleteContext { CommandName = "reset" }, Japanese, TestContext.Current.CancellationToken);

            Assert.Empty(choices);
        }

        [Fact]
        public void Constructor_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ResetCommandHandler(null!));
        }
    }
}
