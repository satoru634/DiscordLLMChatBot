using DiscordLLMChatBot.Services;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services
{
    public class ConversationHistoryStoreTests
    {
        private const ulong Channel1 = 1001;
        private const ulong Channel2 = 2002;

        private readonly ConversationHistoryStore _store = new ConversationHistoryStore();

        private static ChatMessage User(string content) => new ChatMessage(ChatRole.User, content);

        private static ChatMessage Bot(string content) => new ChatMessage(ChatRole.Assistant, content);

        /// <summary>n 往復分の履歴を追加する（発言 "u1", 応答 "a1", …）。</summary>
        private void AddExchanges(ulong channelId, int count, int maxCount = ConversationHistoryStore.MaxMaxCount)
        {
            for (int i = 1; i <= count; i++)
            {
                _store.AddExchange(channelId, User($"u{i}"), Bot($"a{i}"), maxCount);
            }
        }

        [Fact]
        public void Constants_MatchSpecification()
        {
            Assert.Equal(1, ConversationHistoryStore.MinMaxCount);
            Assert.Equal(100, ConversationHistoryStore.MaxMaxCount);
            Assert.Equal(20, ConversationHistoryStore.DefaultMaxCount);
        }

        [Fact]
        public void GetHistory_UnknownChannel_ReturnsEmpty()
        {
            Assert.Empty(_store.GetHistory(Channel1, 20));
        }

        [Fact]
        public void AddExchange_ThenGetHistory_ReturnsMessagesInOrder()
        {
            AddExchanges(Channel1, 2);

            IReadOnlyList<ChatMessage> history = _store.GetHistory(Channel1, 20);

            Assert.Equal(new[] { User("u1"), Bot("a1"), User("u2"), Bot("a2") }, history);
        }

        [Fact]
        public void AddExchange_ExceedsMaxCount_DiscardsOldest()
        {
            // 既定の 20 件（10 往復）を超えたら古いものから捨てる
            AddExchanges(Channel1, 12, maxCount: 20);

            IReadOnlyList<ChatMessage> history = _store.GetHistory(Channel1, 100);

            Assert.Equal(20, history.Count);
            Assert.Equal(User("u3"), history[0]);
            Assert.Equal(Bot("a12"), history[^1]);
        }

        [Fact]
        public void AddExchange_OddMaxCount_KeepsExactCount()
        {
            AddExchanges(Channel1, 3, maxCount: 3);

            Assert.Equal(new[] { Bot("a2"), User("u3"), Bot("a3") }, _store.GetHistory(Channel1, 100));
        }

        [Fact]
        public void GetHistory_SmallerMaxCount_ReturnsOnlyLatest()
        {
            // 保持件数の設定を減らした直後でも、次の問い合わせには新しい件数分だけを使う（仕様 2.7）
            AddExchanges(Channel1, 5);

            Assert.Equal(new[] { User("u5"), Bot("a5") }, _store.GetHistory(Channel1, 2));
        }

        [Fact]
        public void GetHistory_ReturnsSnapshot()
        {
            AddExchanges(Channel1, 1);
            IReadOnlyList<ChatMessage> snapshot = _store.GetHistory(Channel1, 20);

            AddExchanges(Channel1, 2);

            Assert.Equal(2, snapshot.Count);
        }

        [Fact]
        public void Channels_AreIndependent()
        {
            _store.AddExchange(Channel1, User("ch1"), Bot("ch1-a"), 20);
            _store.AddExchange(Channel2, User("ch2"), Bot("ch2-a"), 20);

            Assert.Equal(new[] { User("ch1"), Bot("ch1-a") }, _store.GetHistory(Channel1, 20));
            Assert.Equal(new[] { User("ch2"), Bot("ch2-a") }, _store.GetHistory(Channel2, 20));
        }

        [Fact]
        public void Clear_RemovesOnlySpecifiedChannel()
        {
            AddExchanges(Channel1, 1);
            AddExchanges(Channel2, 1);

            _store.Clear(Channel1);

            Assert.Empty(_store.GetHistory(Channel1, 20));
            Assert.Equal(2, _store.GetHistory(Channel2, 20).Count);
        }

        [Fact]
        public void Clear_UnknownChannel_DoesNothing()
        {
            _store.Clear(9999);

            Assert.Empty(_store.GetHistory(9999, 20));
        }

        [Fact]
        public void ClearAll_RemovesAllChannels()
        {
            AddExchanges(Channel1, 1);
            AddExchanges(Channel2, 1);

            _store.ClearAll();

            Assert.Empty(_store.GetHistory(Channel1, 20));
            Assert.Empty(_store.GetHistory(Channel2, 20));
        }

        // ── 指定したチャンネル以外の消去（既定のプリセットの変更。仕様 7.3.2） ──

        [Fact]
        public void ClearAllExcept_KeepsOnlySpecifiedChannels()
        {
            const ulong Channel3 = 3003;
            AddExchanges(Channel1, 1);
            AddExchanges(Channel2, 1);
            AddExchanges(Channel3, 1);

            _store.ClearAllExcept(new[] { Channel2 });

            Assert.Empty(_store.GetHistory(Channel1, 20));
            Assert.Equal(2, _store.GetHistory(Channel2, 20).Count);
            Assert.Empty(_store.GetHistory(Channel3, 20));
        }

        [Fact]
        public void ClearAllExcept_ChangesVersionOfClearedChannelsOnly()
        {
            AddExchanges(Channel1, 1);
            AddExchanges(Channel2, 1);
            long version1 = _store.GetVersion(Channel1);
            long version2 = _store.GetVersion(Channel2);

            _store.ClearAllExcept(new[] { Channel2 });

            Assert.NotEqual(version1, _store.GetVersion(Channel1));
            Assert.Equal(version2, _store.GetVersion(Channel2));
        }

        [Fact]
        public void ClearAllExcept_EmptyKeep_ClearsEverything()
        {
            AddExchanges(Channel1, 1);

            _store.ClearAllExcept(Array.Empty<ulong>());

            Assert.Empty(_store.GetHistory(Channel1, 20));
            Assert.Throws<ArgumentNullException>(() => _store.ClearAllExcept(null!));
        }

        // ── 履歴の版（生成中の消去の検出） ─────────────────────────────────

        [Fact]
        public void GetVersion_ChangesOnlyWhenCleared()
        {
            long initial = _store.GetVersion(Channel1);
            AddExchanges(Channel1, 1);
            Assert.Equal(initial, _store.GetVersion(Channel1));

            _store.Clear(Channel1);

            Assert.NotEqual(initial, _store.GetVersion(Channel1));
        }

        [Fact]
        public void GetVersion_ClearOtherChannel_DoesNotChange()
        {
            long initial = _store.GetVersion(Channel1);

            _store.Clear(Channel2);

            Assert.Equal(initial, _store.GetVersion(Channel1));
        }

        [Fact]
        public void GetVersion_ClearAll_ChangesEveryChannel()
        {
            long version1 = _store.GetVersion(Channel1);
            _store.Clear(Channel2);
            long version2 = _store.GetVersion(Channel2);

            _store.ClearAll();

            Assert.NotEqual(version1, _store.GetVersion(Channel1));
            Assert.NotEqual(version2, _store.GetVersion(Channel2));
        }

        [Fact]
        public void GetVersion_ClearTwice_ChangesEachTime()
        {
            _store.Clear(Channel1);
            long afterFirst = _store.GetVersion(Channel1);

            _store.Clear(Channel1);

            Assert.NotEqual(afterFirst, _store.GetVersion(Channel1));
        }

        [Fact]
        public void AddExchange_SameVersion_Adds()
        {
            long version = _store.GetVersion(Channel1);

            Assert.True(_store.AddExchange(Channel1, User("u"), Bot("a"), 20, version));

            Assert.Equal(2, _store.GetHistory(Channel1, 20).Count);
        }

        [Fact]
        public void AddExchange_ClearedSinceVersion_DoesNotAdd()
        {
            AddExchanges(Channel1, 1);
            long version = _store.GetVersion(Channel1);
            _store.Clear(Channel1);

            Assert.False(_store.AddExchange(Channel1, User("u"), Bot("a"), 20, version));

            Assert.Empty(_store.GetHistory(Channel1, 20));
        }

        [Fact]
        public void AddExchange_AllClearedSinceVersion_DoesNotAdd()
        {
            long version = _store.GetVersion(Channel1);
            _store.ClearAll();

            Assert.False(_store.AddExchange(Channel1, User("u"), Bot("a"), 20, version));
        }

        [Fact]
        public void AddExchange_WithoutVersion_AlwaysAdds()
        {
            _store.Clear(Channel1);

            Assert.True(_store.AddExchange(Channel1, User("u"), Bot("a"), 20));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(101)]
        [InlineData(-1)]
        public void GetHistory_MaxCountOutOfRange_Throws(int maxCount)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _store.GetHistory(Channel1, maxCount));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(101)]
        public void AddExchange_MaxCountOutOfRange_ThrowsAndDoesNotAdd(int maxCount)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _store.AddExchange(Channel1, User("u"), Bot("a"), maxCount));
            Assert.Empty(_store.GetHistory(Channel1, 20));
        }

        [Fact]
        public void AddExchange_WrongRoles_ThrowsAndDoesNotAdd()
        {
            Assert.Throws<ArgumentException>(() => _store.AddExchange(Channel1, Bot("a"), Bot("a"), 20));
            Assert.Throws<ArgumentException>(() => _store.AddExchange(Channel1, User("u"), User("u"), 20));
            Assert.Throws<ArgumentException>(() => _store.AddExchange(Channel1, new ChatMessage(ChatRole.System, "s"), Bot("a"), 20));
            Assert.Empty(_store.GetHistory(Channel1, 20));
        }

        [Fact]
        public void AddExchange_NullMessage_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _store.AddExchange(Channel1, null!, Bot("a"), 20));
            Assert.Throws<ArgumentNullException>(() => _store.AddExchange(Channel1, User("u"), null!, 20));
        }

        [Fact]
        public async Task AddExchange_ConcurrentAcrossChannels_KeepsPairsTogether()
        {
            await Task.WhenAll(Enumerable.Range(0, 200).Select(i => Task.Run(() =>
                _store.AddExchange((ulong)(i % 4), User($"u{i}"), Bot($"a{i}"), 100), TestContext.Current.CancellationToken)));

            for (ulong channel = 0; channel < 4; channel++)
            {
                IReadOnlyList<ChatMessage> history = _store.GetHistory(channel, 100);
                Assert.Equal(100, history.Count);

                // 発言と応答の組が崩れていない（偶数番目が発言、次がその応答）
                for (int i = 0; i < history.Count; i += 2)
                {
                    Assert.Equal(ChatRole.User, history[i].Role);
                    Assert.Equal(ChatRole.Assistant, history[i + 1].Role);
                    Assert.Equal(history[i].Content[1..], history[i + 1].Content[1..]);
                }
            }
        }
    }
}
