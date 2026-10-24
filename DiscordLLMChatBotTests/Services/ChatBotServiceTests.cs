using System.Globalization;
using DiscordBotLib;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBotTests.Fakes;
using OllamaLib;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services
{
    public class ChatBotServiceTests
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private readonly FakeOllamaClient _ollama = new FakeOllamaClient();
        private readonly ConversationHistoryStore _history = new ConversationHistoryStore();
        private readonly FakeBotLogService _log = new FakeBotLogService();

        /// <summary>現在の設定値（テストの途中で変更できる）。</summary>
        private ChatBotSettings _settings = new ChatBotSettings("gemma3:12b", "あなたは親切なアシスタントです。", 20, Japanese);

        private int _settingsReadCount;

        /// <summary>設定値の取得元に渡された発言（プリセットは発言の場所で決まるため。仕様 7.3.2）。</summary>
        private readonly List<DiscordBotLib.Models.IIncomingMessage> _providedMessages = new();

        private ChatBotService CreateService()
        {
            return new ChatBotService(_ollama, _history, _log, message =>
            {
                lock (_providedMessages)
                {
                    _providedMessages.Add(message);
                }

                Interlocked.Increment(ref _settingsReadCount);
                return _settings;
            });
        }

        private static ChatMessage User(string content) => new ChatMessage(ChatRole.User, content);

        private static ChatMessage Bot(string content) => new ChatMessage(ChatRole.Assistant, content);

        /// <summary>テストが固まらないよう、待機に上限を付ける。</summary>
        private static async Task WaitAsync(Task task)
        {
            Task finished = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            Assert.Same(task, finished);
            await task;
        }

        // ── 発言ごとの設定値（仕様 7.3.2 のプリセット） ─────────────────────

        [Fact]
        public async Task SettingsProvider_ReceivesEachMessage()
        {
            ChatBotService service = CreateService();
            FakeIncomingMessage first = new FakeIncomingMessage { ChannelId = 100 };
            FakeIncomingMessage second = new FakeIncomingMessage { ChannelId = 200 };

            service.Enqueue(first);
            service.Enqueue(second);
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(2, _providedMessages.Count);
            Assert.Contains(first, _providedMessages);
            Assert.Contains(second, _providedMessages);
        }

        // ── 生成中の履歴の消去（仕様 7.2.2 の /reset） ─────────────────────

        [Fact]
        public async Task HistoryClearedDuringGeneration_ReplySentButNotAddedToHistory()
        {
            TaskCompletionSource started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _ollama.OnChat = async (_, _, _) =>
            {
                started.SetResult();
                await release.Task;
                return new ChatResult("応答", "gemma3:12b");
            };
            ChatBotService service = CreateService();
            FakeIncomingMessage message = new FakeIncomingMessage { ChannelId = 100 };

            service.Enqueue(message);
            await WaitAsync(started.Task);
            _history.Clear(100);
            release.SetResult();
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(new[] { "応答" }, message.Sent);
            Assert.Empty(_history.GetHistory(100, 20));
        }

        [Fact]
        public async Task OtherChannelClearedDuringGeneration_AddedToHistory()
        {
            TaskCompletionSource started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _ollama.OnChat = async (_, _, _) =>
            {
                started.SetResult();
                await release.Task;
                return new ChatResult("応答", "gemma3:12b");
            };
            ChatBotService service = CreateService();

            service.Enqueue(new FakeIncomingMessage { ChannelId = 100 });
            await WaitAsync(started.Task);
            _history.Clear(101);
            release.SetResult();
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(2, _history.GetHistory(100, 20).Count);
        }

        // ── 正常な流れ ─────────────────────────────────────────────────────

        [Fact]
        public async Task Enqueue_SendsSystemPromptAndUserMessageWithAuthorName()
        {
            ChatBotService service = CreateService();

            service.Enqueue(new FakeIncomingMessage { AuthorDisplayName = "たろう", Content = "こんにちは" });
            await WaitAsync(service.WhenIdleAsync());

            var call = Assert.Single(_ollama.ChatCalls);
            Assert.Equal("gemma3:12b", call.Model);
            Assert.Equal(
                new[] { new ChatMessage(ChatRole.System, "あなたは親切なアシスタントです。"), User("たろう: こんにちは") },
                call.Messages);
        }

        [Fact]
        public async Task Enqueue_RepliesWithResponseAndAddsHistory()
        {
            ChatBotService service = CreateService();
            FakeIncomingMessage message = new FakeIncomingMessage { ChannelId = 100, AuthorDisplayName = "たろう", Content = "こんにちは" };

            service.Enqueue(message);
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(new[] { "応答: たろう: こんにちは" }, message.Sent);
            Assert.Equal(new[] { User("たろう: こんにちは"), Bot("応答: たろう: こんにちは") }, _history.GetHistory(100, 20));
        }

        [Fact]
        public async Task Enqueue_WritesReceivedAndResponseLogs()
        {
            ChatBotService service = CreateService();
            _ollama.OnChat = (_, _, _) => Task.FromResult(new ChatResult("元気です", "gemma3:12b"));

            service.Enqueue(new FakeIncomingMessage { GuildName = "サーバー", ChannelName = "雑談", AuthorDisplayName = "はなこ", Content = "元気？" });
            await WaitAsync(service.WhenIdleAsync());

            Assert.Collection(_log.Entries,
                received =>
                {
                    Assert.Equal(BotLogKind.Received, received.Kind);
                    Assert.Equal("元気？", received.Message);
                    Assert.Equal("サーバー#雑談", received.Location);
                    Assert.Equal("はなこ", received.Author);
                },
                response =>
                {
                    Assert.Equal(BotLogKind.Response, response.Kind);
                    Assert.Equal("元気です", response.Message);
                    Assert.Equal("サーバー#雑談", response.Location);
                    Assert.Equal("gemma3:12b", response.Model);
                });
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Enqueue_EmptySystemPrompt_DoesNotSendSystemMessage(string systemPrompt)
        {
            _settings = _settings with { SystemPrompt = systemPrompt };
            ChatBotService service = CreateService();

            service.Enqueue(new FakeIncomingMessage());
            await WaitAsync(service.WhenIdleAsync());

            Assert.DoesNotContain(_ollama.ChatCalls[0].Messages, m => m.Role == ChatRole.System);
        }

        [Fact]
        public async Task Enqueue_DirectMessage_LogsLocationAsDM()
        {
            ChatBotService service = CreateService();

            service.Enqueue(new FakeIncomingMessage { IsDirectMessage = true, GuildName = null, ChannelName = null });
            await WaitAsync(service.WhenIdleAsync());

            Assert.All(_log.Entries, e => Assert.Equal("DM", e.Location));
        }

        [Fact]
        public async Task Enqueue_TypingIsShownDuringGenerationOnly()
        {
            ChatBotService service = CreateService();
            FakeIncomingMessage message = new FakeIncomingMessage();
            bool typingDuringChat = false;
            _ollama.OnChat = (model, messages, _) =>
            {
                typingDuringChat = message.IsTyping;
                return Task.FromResult(new ChatResult("ok", model));
            };

            service.Enqueue(message);
            await WaitAsync(service.WhenIdleAsync());

            Assert.True(typingDuringChat);
            Assert.Equal(1, message.TypingStartedCount);
            Assert.False(message.IsTyping);
        }

        // ── 会話履歴 ───────────────────────────────────────────────────────

        [Fact]
        public async Task Enqueue_SecondMessage_IncludesPreviousExchangeInRequest()
        {
            ChatBotService service = CreateService();

            service.Enqueue(new FakeIncomingMessage { ChannelId = 100, Content = "1 回目" });
            service.Enqueue(new FakeIncomingMessage { ChannelId = 100, Content = "2 回目" });
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(
                new[]
                {
                    new ChatMessage(ChatRole.System, "あなたは親切なアシスタントです。"),
                    User("たろう: 1 回目"),
                    Bot("応答: たろう: 1 回目"),
                    User("たろう: 2 回目"),
                },
                _ollama.ChatCalls[1].Messages);
        }

        [Fact]
        public async Task Enqueue_HistoryMaxCount_LimitsHistorySent()
        {
            _settings = _settings with { HistoryMaxCount = 2 };
            ChatBotService service = CreateService();

            for (int i = 1; i <= 3; i++)
            {
                service.Enqueue(new FakeIncomingMessage { ChannelId = 100, Content = $"{i} 回目" });
            }

            await WaitAsync(service.WhenIdleAsync());

            // 3 回目の問い合わせには、直近 2 件（2 回目の発言と応答）だけが含まれる
            Assert.Equal(
                new[] { User("たろう: 2 回目"), Bot("応答: たろう: 2 回目"), User("たろう: 3 回目") },
                _ollama.ChatCalls[2].Messages.Where(m => m.Role != ChatRole.System));
        }

        [Fact]
        public async Task Enqueue_DifferentChannels_HaveSeparateHistory()
        {
            ChatBotService service = CreateService();

            service.Enqueue(new FakeIncomingMessage { ChannelId = 100, Content = "A" });
            await WaitAsync(service.WhenIdleAsync());
            service.Enqueue(new FakeIncomingMessage { ChannelId = 200, Content = "B" });
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(new[] { User("たろう: B") }, _ollama.ChatCalls[1].Messages.Where(m => m.Role != ChatRole.System));
        }

        // ── 設定の反映（仕様 2.7） ─────────────────────────────────────────

        [Fact]
        public async Task Enqueue_SettingsChanged_AppliedFromNextMessage()
        {
            ChatBotService service = CreateService();
            TaskCompletionSource firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int calls = 0;
            _ollama.OnChat = async (model, _, _) =>
            {
                if (Interlocked.Increment(ref calls) == 1)
                {
                    firstStarted.SetResult();
                    await releaseFirst.Task;
                }

                return new ChatResult("ok", model);
            };

            service.Enqueue(new FakeIncomingMessage { ChannelId = 100 });
            await WaitAsync(firstStarted.Task);

            // 1 件目の処理中にモデルを変更する
            _settings = _settings with { Model = "qwen3:8b" };
            service.Enqueue(new FakeIncomingMessage { ChannelId = 100 });
            releaseFirst.SetResult();
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(new[] { "gemma3:12b", "qwen3:8b" }, _ollama.ChatCalls.Select(c => c.Model));
            Assert.Equal(2, _settingsReadCount);
        }

        // ── 処理の順序（仕様 2.7） ─────────────────────────────────────────

        [Fact]
        public async Task Enqueue_SameChannel_ProcessedInOrderOneAtATime()
        {
            ChatBotService service = CreateService();
            TaskCompletionSource releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int active = 0;
            int maxActive = 0;
            _ollama.OnChat = async (model, messages, _) =>
            {
                int now = Interlocked.Increment(ref active);
                maxActive = Math.Max(maxActive, now);
                if (messages[^1].Content.EndsWith("1 件目"))
                {
                    await releaseFirst.Task;
                }

                Interlocked.Decrement(ref active);
                return new ChatResult("応答: " + messages[^1].Content, model);
            };
            FakeIncomingMessage first = new FakeIncomingMessage { ChannelId = 100, Content = "1 件目" };
            FakeIncomingMessage second = new FakeIncomingMessage { ChannelId = 100, Content = "2 件目" };

            service.Enqueue(first);
            service.Enqueue(second);
            await Task.Delay(100, TestContext.Current.CancellationToken);

            // 1 件目が終わるまで、2 件目は Ollama に問い合わせない
            Assert.Single(_ollama.ChatCalls);
            Assert.Empty(second.Sent);

            releaseFirst.SetResult();
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(1, maxActive);
            Assert.Equal(new[] { "たろう: 1 件目", "たろう: 2 件目" }, _ollama.ChatCalls.Select(c => c.Messages[^1].Content));
            Assert.Equal(new[] { "応答: たろう: 1 件目" }, first.Sent);
            Assert.Equal(new[] { "応答: たろう: 2 件目" }, second.Sent);
        }

        [Fact]
        public async Task Enqueue_SameChannel_ManyMessages_KeepOrder()
        {
            ChatBotService service = CreateService();
            Random random = new Random(1);
            _ollama.OnChat = async (model, messages, ct) =>
            {
                await Task.Delay(random.Next(0, 5), ct);
                return new ChatResult("ok", model);
            };

            for (int i = 0; i < 20; i++)
            {
                service.Enqueue(new FakeIncomingMessage { ChannelId = 100, Content = $"#{i:D2}" });
            }

            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(
                Enumerable.Range(0, 20).Select(i => $"たろう: #{i:D2}"),
                _ollama.ChatCalls.Select(c => c.Messages[^1].Content));
        }

        [Fact]
        public async Task Enqueue_DifferentChannels_ProcessedInParallel()
        {
            ChatBotService service = CreateService();
            TaskCompletionSource releaseA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _ollama.OnChat = async (model, messages, _) =>
            {
                if (messages[^1].Content.EndsWith("A"))
                {
                    await releaseA.Task;
                }

                return new ChatResult("ok", model);
            };
            FakeIncomingMessage a = new FakeIncomingMessage { ChannelId = 100, Content = "A" };
            FakeIncomingMessage b = new FakeIncomingMessage { ChannelId = 200, Content = "B" };

            service.Enqueue(a);
            service.Enqueue(b);

            // チャンネル A が止まっていても、チャンネル B は先に応答できる
            await WaitAsync(Task.Run(async () =>
            {
                while (b.Sent.Count == 0)
                {
                    await Task.Delay(10);
                }
            }, TestContext.Current.CancellationToken));
            Assert.Empty(a.Sent);

            releaseA.SetResult();
            await WaitAsync(service.WhenIdleAsync());
            Assert.Single(a.Sent);
        }

        // ── エラー（仕様 2.8） ─────────────────────────────────────────────

        public static TheoryData<OllamaErrorKind, string> OllamaErrorReplies => new()
        {
            { OllamaErrorKind.ConnectionFailed, "Ollama に接続できませんでした。" },
            { OllamaErrorKind.Timeout, "応答の生成がタイムアウトしました。" },
            { OllamaErrorKind.ModelNotFound, "応答の生成に失敗しました。" },
            { OllamaErrorKind.ServerError, "応答の生成に失敗しました。" },
            { OllamaErrorKind.InvalidResponse, "応答の生成に失敗しました。" },
            { OllamaErrorKind.EmptyResponse, "応答の生成に失敗しました。" },
        };

        [Theory]
        [MemberData(nameof(OllamaErrorReplies))]
        public async Task Enqueue_OllamaError_RepliesErrorMessageAndDoesNotAddHistory(OllamaErrorKind kind, string expectedReply)
        {
            ChatBotService service = CreateService();
            _ollama.OnChat = (_, _, _) => Task.FromException<ChatResult>(new OllamaException(kind, "詳細なエラー"));
            FakeIncomingMessage message = new FakeIncomingMessage { ChannelId = 100 };

            service.Enqueue(message);
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(new[] { expectedReply }, message.Sent);
            Assert.Empty(_history.GetHistory(100, 20));
            BotLogEntry error = Assert.Single(_log.Entries, e => e.Kind == BotLogKind.Error);
            Assert.Equal("詳細なエラー", error.Message);
            Assert.StartsWith("OllamaLib.OllamaException: 詳細なエラー", error.ErrorDetail);
            Assert.DoesNotContain(_log.Entries, e => e.Kind == BotLogKind.Response);
        }

        [Fact]
        public async Task Enqueue_OllamaError_English_RepliesInEnglish()
        {
            _settings = _settings with { Culture = English };
            ChatBotService service = CreateService();
            _ollama.OnChat = (_, _, _) => Task.FromException<ChatResult>(new OllamaException(OllamaErrorKind.Timeout, "timeout"));
            FakeIncomingMessage message = new FakeIncomingMessage();

            service.Enqueue(message);
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(new[] { "Response generation timed out." }, message.Sent);
        }

        [Fact]
        public async Task Enqueue_UnexpectedException_RepliesGenerationFailed()
        {
            ChatBotService service = CreateService();
            _ollama.OnChat = (_, _, _) => Task.FromException<ChatResult>(new ArgumentException("モデルが指定されていません。"));
            FakeIncomingMessage message = new FakeIncomingMessage();

            service.Enqueue(message);
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(new[] { "応答の生成に失敗しました。" }, message.Sent);
        }

        [Fact]
        public async Task Enqueue_SendFails_LogsErrorsAndDoesNotAddHistory()
        {
            ChatBotService service = CreateService();
            FakeIncomingMessage message = new FakeIncomingMessage
            {
                ChannelId = 100,
                OnSend = (_, _) => Task.FromException(new DiscordBotException("Discord へのメッセージ送信に失敗しました。")),
            };

            service.Enqueue(message);
            await WaitAsync(service.WhenIdleAsync());

            // 応答の送信と、エラーメッセージの送信の両方に失敗し、どちらもログに残る
            Assert.Equal(2, _log.Entries.Count(e => e.Kind == BotLogKind.Error));
            Assert.Empty(_history.GetHistory(100, 20));
        }

        [Fact]
        public async Task Enqueue_ErrorThenNextMessage_StillProcessed()
        {
            ChatBotService service = CreateService();
            int calls = 0;
            _ollama.OnChat = (model, _, _) => Interlocked.Increment(ref calls) == 1
                ? Task.FromException<ChatResult>(new OllamaException(OllamaErrorKind.ServerError, "x"))
                : Task.FromResult(new ChatResult("2 件目の応答", model));
            FakeIncomingMessage second = new FakeIncomingMessage { ChannelId = 100, Content = "2 件目" };

            service.Enqueue(new FakeIncomingMessage { ChannelId = 100, Content = "1 件目" });
            service.Enqueue(second);
            await WaitAsync(service.WhenIdleAsync());

            Assert.Equal(new[] { "2 件目の応答" }, second.Sent);

            // 失敗した 1 件目は履歴に入っていない
            Assert.Equal(new[] { User("たろう: 2 件目") }, _ollama.ChatCalls[1].Messages.Where(m => m.Role != ChatRole.System));
        }

        [Fact]
        public async Task Enqueue_SettingsProviderThrows_LogsErrorAndContinuesWithNextMessage()
        {
            int reads = 0;
            ChatBotService service = new ChatBotService(_ollama, _history, _log, _ =>
                Interlocked.Increment(ref reads) == 1 ? throw new InvalidOperationException("設定を読めません") : _settings);
            FakeIncomingMessage second = new FakeIncomingMessage { ChannelId = 100 };

            service.Enqueue(new FakeIncomingMessage { ChannelId = 100 });
            service.Enqueue(second);
            await WaitAsync(service.WhenIdleAsync());

            Assert.Contains(_log.Entries, e => e.Kind == BotLogKind.Error && e.Message == "設定を読めません");
            Assert.Single(second.Sent);
        }

        [Fact]
        public async Task Enqueue_LogWriteFails_StillReplies()
        {
            _log.ThrowOnWrite = true;
            ChatBotService service = CreateService();
            FakeIncomingMessage message = new FakeIncomingMessage { ChannelId = 100 };

            service.Enqueue(message);
            await WaitAsync(service.WhenIdleAsync());

            Assert.Single(message.Sent);
            Assert.Equal(2, _history.GetHistory(100, 20).Count);
        }

        // ── 中断（仕様 3.2） ─────────────────────────────────────────────────

        [Fact]
        public async Task CancelAll_DuringGeneration_SendsNothingAndDoesNotAddHistory()
        {
            ChatBotService service = CreateService();
            TaskCompletionSource started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _ollama.OnChat = async (model, _, ct) =>
            {
                started.SetResult();
                await Task.Delay(System.Threading.Timeout.Infinite, ct);
                return new ChatResult("届かない", model);
            };
            FakeIncomingMessage inFlight = new FakeIncomingMessage { ChannelId = 100, Content = "処理中" };
            FakeIncomingMessage queued = new FakeIncomingMessage { ChannelId = 100, Content = "待ち" };

            service.Enqueue(inFlight);
            service.Enqueue(queued);
            await WaitAsync(started.Task);

            service.CancelAll();
            await WaitAsync(service.WhenIdleAsync());

            Assert.Empty(inFlight.Sent);
            Assert.Empty(queued.Sent);
            Assert.Single(_ollama.ChatCalls);
            Assert.Empty(_history.GetHistory(100, 20));
            Assert.DoesNotContain(_log.Entries, e => e.Kind == BotLogKind.Error);
            Assert.False(inFlight.IsTyping);
        }

        [Fact]
        public async Task CancelAll_ThenEnqueue_ProcessedNormally()
        {
            ChatBotService service = CreateService();
            service.CancelAll();
            FakeIncomingMessage message = new FakeIncomingMessage();

            service.Enqueue(message);
            await WaitAsync(service.WhenIdleAsync());

            Assert.Single(message.Sent);
        }

        [Fact]
        public async Task WhenIdleAsync_NothingEnqueued_CompletesImmediately()
        {
            await WaitAsync(CreateService().WhenIdleAsync());
        }

        [Fact]
        public void Enqueue_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => CreateService().Enqueue(null!));
        }

        // ── GetErrorReply ──────────────────────────────────────────────────

        [Fact]
        public void GetErrorReply_NonOllamaException_GenerationFailed()
        {
            Assert.Equal("応答の生成に失敗しました。", ChatBotService.GetErrorReply(new DiscordBotException("x"), Japanese));
            Assert.Equal("Failed to generate a response.", ChatBotService.GetErrorReply(new InvalidOperationException(), English));
        }

        [Fact]
        public void GetErrorReply_ConnectionFailed_English()
        {
            Assert.Equal(
                "Could not connect to Ollama.",
                ChatBotService.GetErrorReply(new OllamaException(OllamaErrorKind.ConnectionFailed, "x"), English));
        }
    }
}
