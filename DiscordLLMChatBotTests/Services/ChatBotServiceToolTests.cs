using System.Globalization;
using System.Text.Json;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBotTests.Fakes;
using OllamaLib;
using OllamaLib.Models;

namespace DiscordLLMChatBotTests.Services
{
    /// <summary>
    /// ツールを使った応答の流れ（仕様 7.4.1）のテスト。
    /// </summary>
    public class ChatBotServiceToolTests
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private readonly FakeOllamaClient _ollama = new FakeOllamaClient();
        private readonly ConversationHistoryStore _history = new ConversationHistoryStore();
        private readonly FakeBotLogService _log = new FakeBotLogService();
        private readonly FakeToolService _tools = new FakeToolService();
        private readonly FakeModelCapabilityCache _capabilities = new FakeModelCapabilityCache();

        /// <summary>現在の設定値（テストの途中で変更できる）。</summary>
        private ChatBotSettings _settings = new ChatBotSettings("gemma4:12b", "あなたは親切なアシスタントです。", 20, Japanese);

        /// <summary>ChatAsync が返す応答（呼ばれた順。足りなくなったら最後のものを返し続ける）。</summary>
        private readonly List<ChatResult> _responses = new();

        private int _chatCount;

        public ChatBotServiceToolTests()
        {
            _ollama.OnChat = (model, _, _) =>
            {
                int index = Interlocked.Increment(ref _chatCount) - 1;
                return Task.FromResult(_responses.Count == 0
                    ? new ChatResult("応答", model)
                    : _responses[Math.Min(index, _responses.Count - 1)]);
            };
        }

        private ChatBotService CreateService() => new ChatBotService(_ollama, _history, _log, _ => _settings, _tools, _capabilities);

        private static JsonElement Json(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }

        private static ChatResult Calls(params ToolCall[] calls) => new ChatResult(string.Empty, "gemma4:12b") { ToolCalls = calls };

        private static ToolCall Call(string name, string arguments = "{}", string? id = null) => new ToolCall(name, Json(arguments)) { Id = id };

        private static ChatResult Text(string content) => new ChatResult(content, "gemma4:12b");

        private FakeChatTool AddTool(string name)
        {
            FakeChatTool tool = new FakeChatTool(name);
            _tools.Tools.Add(tool);
            return tool;
        }

        /// <summary>発言を 1 件処理し、終わるまで待つ。</summary>
        private async Task<FakeIncomingMessage> RunAsync(FakeIncomingMessage? message = null)
        {
            message ??= new FakeIncomingMessage { ChannelId = 100, GuildId = 10, Content = "今何時？" };
            ChatBotService service = CreateService();
            service.Enqueue(message);
            await WaitAsync(service.WhenIdleAsync());
            return message;
        }

        /// <summary>テストが固まらないよう、待機に上限を付ける。</summary>
        private static async Task WaitAsync(Task task)
        {
            Task finished = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            Assert.Same(task, finished);
            await task;
        }

        /// <summary>n 回目（0 始まり）の問い合わせで送ったメッセージ。</summary>
        private IReadOnlyList<ChatMessage> Request(int index) => _ollama.ChatCalls[index].Messages;

        // ── ツールを渡す条件 ───────────────────────────────────────────────

        [Fact]
        public async Task NoAvailableTools_DoesNotCheckModelAndSendsNoTools()
        {
            FakeIncomingMessage message = await RunAsync();

            Assert.Empty(_capabilities.Calls);
            Assert.Null(Assert.Single(_ollama.ChatToolCalls));
            Assert.Equal(new[] { "応答" }, message.Sent);
        }

        [Fact]
        public async Task ModelDoesNotSupportTools_SendsNoTools()
        {
            FakeChatTool tool = AddTool("get_current_time");
            _capabilities.SupportsTools = false;

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(new[] { "gemma4:12b" }, _capabilities.Calls);
            Assert.Null(Assert.Single(_ollama.ChatToolCalls));
            Assert.Empty(tool.Executions);
            Assert.Equal(new[] { "応答" }, message.Sent);
        }

        [Fact]
        public async Task WithoutToolServices_SendsNoTools()
        {
            ChatBotService service = new ChatBotService(_ollama, _history, _log, _ => _settings);
            FakeIncomingMessage message = new FakeIncomingMessage();

            service.Enqueue(message);
            await WaitAsync(service.WhenIdleAsync());

            Assert.Null(Assert.Single(_ollama.ChatToolCalls));
        }

        [Fact]
        public async Task AvailableTools_AskedWithMessagePermissionContext()
        {
            AddTool("get_current_time");
            FakeIncomingMessage message = new FakeIncomingMessage
            {
                ChannelId = 150,
                GuildId = 10,
                ParentChannelId = 100,
                AuthorRoleIds = new ulong[] { 7 },
                IsAuthorAdministrator = true,
            };

            await RunAsync(message);

            PermissionContext context = Assert.Single(_tools.Contexts);
            Assert.Equal((10UL, 150UL, 100UL, true), (context.GuildId!.Value, context.ChannelId, context.ParentChannelId!.Value, context.IsAdministrator));
            Assert.Equal(new ulong[] { 7 }, context.RoleIds);
        }

        [Fact]
        public async Task Tools_SentAsDefinitionsInDisplayLanguage()
        {
            FakeChatTool tool = AddTool("get_current_time");
            // 定義の名前は、ツールの名前にそろえる（権限・実行はツールの名前で行うため）
            tool.OnGetDefinition = culture => new ToolDefinition("other_name", culture.Name == "en" ? "Returns the time" : "時刻を返す");
            _settings = _settings with { Culture = English };

            await RunAsync();

            ToolDefinition definition = Assert.Single(Assert.Single(_ollama.ChatToolCalls)!);
            Assert.Equal("get_current_time", definition.Name);
            Assert.Equal("Returns the time", definition.Description);
        }

        // ── ツールの呼び出しの繰り返し ─────────────────────────────────────

        [Fact]
        public async Task ToolCall_ExecutesAndAsksAgainWithResult()
        {
            FakeChatTool tool = AddTool("get_weather");
            bool typingDuringTool = false;
            FakeIncomingMessage message = new FakeIncomingMessage { ChannelId = 100, GuildId = 10, Content = "東京の天気は？" };
            tool.OnExecute = (arguments, _, _) =>
            {
                typingDuringTool = message.IsTyping;
                return Task.FromResult("晴れ（" + arguments.GetProperty("city").GetString() + "）");
            };
            _responses.Add(Calls(Call("get_weather", """{"city":"東京"}""", "call_1")));
            _responses.Add(Text("東京は晴れです。"));

            await RunAsync(message);

            Assert.Equal(2, _ollama.ChatCalls.Count);
            Assert.All(_ollama.ChatToolCalls, tools => Assert.NotNull(tools));
            Assert.Equal(("""{"city":"東京"}""", Japanese), Assert.Single(tool.Executions));

            // 2 回目の問い合わせには、呼び出し（assistant）と結果（tool）が加わる
            IReadOnlyList<ChatMessage> second = Request(1);
            Assert.Equal(Request(0).Count + 2, second.Count);
            ChatMessage assistant = second[^2];
            Assert.Equal(ChatRole.Assistant, assistant.Role);
            Assert.Equal("call_1", Assert.Single(assistant.ToolCalls!).Id);
            ChatMessage result = second[^1];
            Assert.Equal(ChatRole.Tool, result.Role);
            Assert.Equal(("get_weather", "call_1", "晴れ（東京）"), (result.ToolName, result.ToolCallId, result.Content));

            // 返信の末尾にだけ使用したツールを表示し、入力中の表示はツールの実行中も続ける
            Assert.Equal(new[] { "東京は晴れです。\n-# 使用したツール: get_weather" }, message.Sent);
            Assert.True(typingDuringTool);
            Assert.Equal(1, message.TypingStartedCount);
            Assert.False(message.IsTyping);
        }

        [Fact]
        public async Task ToolCall_HistoryAndLogExcludeToolProgressAndFooter()
        {
            AddTool("get_current_time");
            _responses.Add(Calls(Call("get_current_time")));
            _responses.Add(Text("10時です。"));

            await RunAsync();

            // 会話履歴には、ユーザーの発言と最終的な応答だけを入れる（仕様 7.4.1）
            IReadOnlyList<ChatMessage> history = _history.GetHistory(100, 20);
            Assert.Equal(new[] { ChatRole.User, ChatRole.Assistant }, history.Select(m => m.Role));
            Assert.Equal("10時です。", history[1].Content);
            Assert.Null(history[1].ToolCalls);
            Assert.Equal("10時です。", _log.Entries.Single(e => e.Kind == BotLogKind.Response).Message);
        }

        [Fact]
        public async Task MultipleRounds_UntilNoToolCalls()
        {
            FakeChatTool time = AddTool("get_current_time");
            FakeChatTool weather = AddTool("get_weather");
            _responses.Add(Calls(Call("get_current_time")));
            _responses.Add(Calls(Call("get_weather", """{"city":"東京"}"""), Call("get_weather", """{"city":"大阪"}"""), Call("get_current_time")));
            _responses.Add(Text("まとめ"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(3, _ollama.ChatCalls.Count);
            Assert.Equal(2, time.Executions.Count);
            Assert.Equal(2, weather.Executions.Count);
            // 使用したツールは、重複を除いて最初に使った順に並べる
            Assert.Equal(new[] { "まとめ\n-# 使用したツール: get_current_time, get_weather" }, message.Sent);
        }

        [Fact]
        public async Task ContentWithToolCalls_IsNotSent()
        {
            AddTool("get_current_time");
            _responses.Add(new ChatResult("調べます。", "gemma4:12b") { ToolCalls = new[] { Call("get_current_time") } });
            _responses.Add(Text("10時です。"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(new[] { "10時です。\n-# 使用したツール: get_current_time" }, message.Sent);
            Assert.Equal("調べます。", Request(1)[^2].Content);
        }

        // ── 使用したツールの表示 ───────────────────────────────────────────

        [Fact]
        public async Task ShowUsedToolsDisabled_NoFooter()
        {
            AddTool("get_current_time");
            _settings = _settings with { ShowUsedTools = false };
            _responses.Add(Calls(Call("get_current_time")));
            _responses.Add(Text("10時です。"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(new[] { "10時です。" }, message.Sent);
        }

        [Fact]
        public async Task Footer_InEnglish()
        {
            AddTool("get_current_time");
            _settings = _settings with { Culture = English };
            _responses.Add(Calls(Call("get_current_time")));
            _responses.Add(Text("It's 10."));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(new[] { "It's 10.\n-# Tools used: get_current_time" }, message.Sent);
        }

        [Fact]
        public async Task NoToolCalls_NoFooter()
        {
            AddTool("get_current_time");
            _responses.Add(Text("こんにちは。"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(new[] { "こんにちは。" }, message.Sent);
        }

        // ── 渡していないツール ─────────────────────────────────────────────

        [Fact]
        public async Task UnavailableTool_NotExecutedAndReportedToModel()
        {
            FakeChatTool tool = AddTool("get_current_time");
            _responses.Add(Calls(Call("delete_everything", "{}", "call_x")));
            _responses.Add(Text("そのツールは使えません。"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Empty(tool.Executions);
            ChatMessage result = Request(1)[^1];
            Assert.Equal(("delete_everything", "call_x"), (result.ToolName, result.ToolCallId));
            Assert.Equal("ツール「delete_everything」は使えません。", result.Content);
            // 実行していないツールは、使用したツールに含めない
            Assert.Equal(new[] { "そのツールは使えません。" }, message.Sent);
        }

        [Fact]
        public async Task ToolName_IsCaseSensitive()
        {
            FakeChatTool tool = AddTool("get_current_time");
            _responses.Add(Calls(Call("Get_Current_Time")));
            _responses.Add(Text("応答"));

            await RunAsync();

            Assert.Empty(tool.Executions);
        }

        // ── 回数の上限 ─────────────────────────────────────────────────────

        [Fact]
        public async Task Limit_ReachedAcrossRounds_FinalRequestWithoutTools()
        {
            FakeChatTool tool = AddTool("get_current_time");
            _settings = _settings with { ToolCallLimit = 3 };
            _responses.Add(Calls(Call("get_current_time")));
            _responses.Add(Calls(Call("get_current_time")));
            _responses.Add(Calls(Call("get_current_time")));
            _responses.Add(Text("最後の応答"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(3, tool.Executions.Count);
            Assert.Equal(4, _ollama.ChatCalls.Count);
            Assert.All(_ollama.ChatToolCalls.Take(3), tools => Assert.NotNull(tools));
            // 上限に達したら、経過を付けたまま、ツールを渡さずに最後の問い合わせを行う
            Assert.Null(_ollama.ChatToolCalls[3]);
            Assert.Equal(ChatRole.Tool, Request(3)[^1].Role);
            Assert.Equal(new[] { "最後の応答\n-# 使用したツール: get_current_time" }, message.Sent);
        }

        [Fact]
        public async Task Limit_ExceededWithinOneResponse_RestNotExecuted()
        {
            FakeChatTool time = AddTool("get_current_time");
            FakeChatTool weather = AddTool("get_weather");
            _settings = _settings with { ToolCallLimit = 2 };
            _responses.Add(Calls(Call("get_current_time", "{}", "a"), Call("get_current_time", "{}", "b"), Call("get_weather", "{}", "c")));
            _responses.Add(Text("最後の応答"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(2, time.Executions.Count);
            Assert.Empty(weather.Executions);
            Assert.Equal(2, _ollama.ChatCalls.Count);
            Assert.Null(_ollama.ChatToolCalls[1]);

            // すべての呼び出しに結果を返す。上限を超えた分は、実行しなかった旨を返す
            ChatMessage[] results = Request(1).Where(m => m.Role == ChatRole.Tool).ToArray();
            Assert.Equal(new[] { "a", "b", "c" }, results.Select(r => r.ToolCallId));
            Assert.Equal("1 回の応答でツールを呼べる回数の上限に達したため、このツールは実行しませんでした。", results[2].Content);
            Assert.Equal(new[] { "最後の応答\n-# 使用したツール: get_current_time" }, message.Sent);
        }

        [Fact]
        public async Task Limit_CountsUnavailableTools()
        {
            AddTool("get_current_time");
            _settings = _settings with { ToolCallLimit = 1 };
            _responses.Add(Calls(Call("unknown")));
            _responses.Add(Text("最後の応答"));

            await RunAsync();

            Assert.Equal(2, _ollama.ChatCalls.Count);
            Assert.Null(_ollama.ChatToolCalls[1]);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(50, 20)]
        public async Task Limit_OutOfRange_Clamped(int limit, int expected)
        {
            FakeChatTool tool = AddTool("get_current_time");
            _settings = _settings with { ToolCallLimit = limit };
            _responses.Add(Calls(Call("get_current_time")));

            await RunAsync();

            Assert.Equal(expected, tool.Executions.Count);
        }

        // ── 実行の失敗・タイムアウト・切り詰め ─────────────────────────────

        [Fact]
        public async Task ToolFails_ReportedToModelAndContinues()
        {
            FakeChatTool tool = AddTool("get_weather");
            tool.OnExecute = (_, _, _) => throw new InvalidOperationException("API に接続できません");
            _responses.Add(Calls(Call("get_weather")));
            _responses.Add(Text("天気を取得できませんでした。"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal("ツールの実行に失敗しました: API に接続できません", Request(1)[^1].Content);
            // 失敗したツールも、使用したツールに含める
            Assert.Equal(new[] { "天気を取得できませんでした。\n-# 使用したツール: get_weather" }, message.Sent);
        }

        [Fact]
        public async Task ToolFailsAsynchronously_ReportedToModel()
        {
            FakeChatTool tool = AddTool("get_weather");
            tool.OnExecute = async (_, _, _) =>
            {
                await Task.Yield();
                throw new InvalidOperationException("失敗");
            };
            _responses.Add(Calls(Call("get_weather")));
            _responses.Add(Text("応答"));

            await RunAsync();

            Assert.Equal("ツールの実行に失敗しました: 失敗", Request(1)[^1].Content);
        }

        [Fact]
        public async Task ToolTimesOut_ReportedToModel()
        {
            FakeChatTool tool = AddTool("slow_tool");
            CancellationToken received = default;
            tool.OnExecute = async (_, _, token) =>
            {
                received = token;
                await Task.Delay(Timeout.Infinite, token);
                return "終わらない";
            };
            _settings = _settings with { ToolTimeout = TimeSpan.FromMilliseconds(100) };
            _responses.Add(Calls(Call("slow_tool")));
            _responses.Add(Text("時間切れでした。"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal("ツールの実行がタイムアウトしました（0.1 秒）。", Request(1)[^1].Content);
            Assert.True(received.IsCancellationRequested);
            Assert.Equal(new[] { "時間切れでした。\n-# 使用したツール: slow_tool" }, message.Sent);
        }

        [Fact]
        public async Task ToolIgnoringCancellation_StillTimesOut()
        {
            FakeChatTool tool = AddTool("stuck_tool");
            TaskCompletionSource<string> never = new TaskCompletionSource<string>();
            tool.OnExecute = (_, _, _) => never.Task;
            _settings = _settings with { ToolTimeout = TimeSpan.FromMilliseconds(100) };
            _responses.Add(Calls(Call("stuck_tool")));
            _responses.Add(Text("応答"));

            await RunAsync();

            Assert.Equal("ツールの実行がタイムアウトしました（0.1 秒）。", Request(1)[^1].Content);
        }

        [Fact]
        public async Task ToolTimeout_InEnglish()
        {
            FakeChatTool tool = AddTool("slow_tool");
            tool.OnExecute = async (_, _, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return string.Empty;
            };
            _settings = _settings with { Culture = English, ToolTimeout = TimeSpan.FromMilliseconds(100) };
            _responses.Add(Calls(Call("slow_tool")));
            _responses.Add(Text("ok"));

            await RunAsync();

            Assert.Equal("The tool timed out (0.1 seconds).", Request(1)[^1].Content);
        }

        [Fact]
        public async Task LongResult_Truncated()
        {
            FakeChatTool tool = AddTool("get_page");
            tool.OnExecute = (_, _, _) => Task.FromResult("あいうえおかきくけこ");
            _settings = _settings with { ToolResultMaxLength = 5 };
            _responses.Add(Calls(Call("get_page")));
            _responses.Add(Text("応答"));

            await RunAsync();

            Assert.Equal("あいうえお\n（結果が長すぎるため、5 文字で切り詰めました）", Request(1)[^1].Content);
        }

        [Fact]
        public async Task NullResult_SentAsEmpty()
        {
            FakeChatTool tool = AddTool("get_nothing");
            tool.OnExecute = (_, _, _) => Task.FromResult<string>(null!);
            _responses.Add(Calls(Call("get_nothing")));
            _responses.Add(Text("応答"));

            await RunAsync();

            Assert.Equal(string.Empty, Request(1)[^1].Content);
        }

        // ── エラー・停止 ───────────────────────────────────────────────────

        [Fact]
        public async Task OllamaFailsAfterToolCall_ErrorReplyAndNoHistory()
        {
            AddTool("get_current_time");
            _ollama.OnChat = (model, _, _) => Interlocked.Increment(ref _chatCount) == 1
                ? Task.FromResult(Calls(Call("get_current_time")))
                : Task.FromException<ChatResult>(new OllamaException(OllamaErrorKind.ServerError, "500"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(new[] { "応答の生成に失敗しました。" }, message.Sent);
            Assert.Empty(_history.GetHistory(100, 20));
            Assert.Contains(_log.Entries, e => e.Kind == BotLogKind.Error);
        }

        [Fact]
        public async Task FinalResponseEmpty_ErrorReply()
        {
            AddTool("get_current_time");
            _settings = _settings with { ToolCallLimit = 1 };
            _ollama.OnChat = (model, _, _) => Interlocked.Increment(ref _chatCount) == 1
                ? Task.FromResult(Calls(Call("get_current_time")))
                : Task.FromException<ChatResult>(new OllamaException(OllamaErrorKind.EmptyResponse, "空"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(new[] { "応答の生成に失敗しました。" }, message.Sent);
        }

        [Fact]
        public async Task FinalResponseWithOnlyToolCalls_ErrorReply()
        {
            // ツールを渡さない最後の問い合わせでも、ツールの呼び出しだけ（本文が空）が返った場合はエラーにする（仕様 2.5）
            AddTool("get_current_time");
            _settings = _settings with { ToolCallLimit = 1 };
            _responses.Add(Calls(Call("get_current_time")));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(2, _ollama.ChatCalls.Count);
            Assert.Equal(new[] { "応答の生成に失敗しました。" }, message.Sent);
            Assert.Contains(_log.Entries, e => e.Kind == BotLogKind.Error && e.Message == "ツールを使った応答の本文が空でした。");
            Assert.Empty(_history.GetHistory(100, 20));
        }

        [Fact]
        public async Task CancelAllDuringTool_NothingSent()
        {
            FakeChatTool tool = AddTool("slow_tool");
            TaskCompletionSource started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            tool.OnExecute = async (_, _, token) =>
            {
                started.SetResult();
                await Task.Delay(Timeout.Infinite, token);
                return string.Empty;
            };
            _responses.Add(Calls(Call("slow_tool")));
            _responses.Add(Text("応答"));
            ChatBotService service = CreateService();
            FakeIncomingMessage message = new FakeIncomingMessage();

            service.Enqueue(message);
            await WaitAsync(started.Task);
            service.CancelAll();
            await WaitAsync(service.WhenIdleAsync());

            Assert.Empty(message.Sent);
            Assert.Single(_ollama.ChatCalls);
            Assert.Empty(_history.GetHistory(100, 20));
            Assert.DoesNotContain(_log.Entries, e => e.Kind == BotLogKind.Error);
        }

        // ── ツールのログ（仕様 7.7） ───────────────────────────────────────

        [Fact]
        public async Task ToolLog_Succeeded_RecordedBetweenReceivedAndResponse()
        {
            FakeChatTool tool = AddTool("get_weather");
            tool.OnExecute = (_, _, _) => Task.FromResult("晴れ");
            _responses.Add(Calls(Call("get_weather", """
                {
                  "city": "東京"
                }
                """)));
            _responses.Add(Text("晴れです。"));
            FakeIncomingMessage message = new FakeIncomingMessage { ChannelId = 100, GuildId = 10, GuildName = "テストサーバー", ChannelName = "general", AuthorDisplayName = "はなこ" };

            await RunAsync(message);

            Assert.Equal(new[] { BotLogKind.Received, BotLogKind.Tool, BotLogKind.Response }, _log.Entries.Select(e => e.Kind));
            BotLogEntry entry = _log.Entries[1];
            Assert.Equal("ツール「get_weather」を実行しました。", entry.Message);
            Assert.Equal("テストサーバー#general", entry.Location);
            Assert.Equal("はなこ", entry.Author);
            Assert.Null(entry.Model);
            Assert.Null(entry.ErrorDetail);
            BotLogToolInfo info = Assert.IsType<BotLogToolInfo>(entry.Tool);
            Assert.Equal(("get_weather", ToolCaller.Llm, """{"city":"東京"}""", true), (info.Name, info.Caller, info.Arguments, info.Succeeded));
            Assert.InRange(info.DurationMs, 0, 10_000);
        }

        [Fact]
        public async Task ToolLog_Failed_RecordsErrorDetail()
        {
            FakeChatTool tool = AddTool("get_weather");
            tool.OnExecute = (_, _, _) => throw new InvalidOperationException("API に接続できません");
            _responses.Add(Calls(Call("get_weather")));
            _responses.Add(Text("取得できませんでした。"));

            await RunAsync();

            BotLogEntry entry = _log.Entries.Single(e => e.Kind == BotLogKind.Tool);
            Assert.Equal("ツール「get_weather」の実行に失敗しました。", entry.Message);
            Assert.Equal("System.InvalidOperationException: API に接続できません", entry.ErrorDetail);
            Assert.False(entry.Tool!.Succeeded);
            Assert.Equal("{}", entry.Tool.Arguments);
            // ツールの失敗は応答のエラーではない
            Assert.DoesNotContain(_log.Entries, e => e.Kind == BotLogKind.Error);
        }

        [Fact]
        public async Task ToolLog_TimedOut_RecordedAsFailure()
        {
            FakeChatTool tool = AddTool("slow_tool");
            tool.OnExecute = async (_, _, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return string.Empty;
            };
            _settings = _settings with { ToolTimeout = TimeSpan.FromMilliseconds(100) };
            _responses.Add(Calls(Call("slow_tool")));
            _responses.Add(Text("時間切れでした。"));

            await RunAsync();

            BotLogEntry entry = _log.Entries.Single(e => e.Kind == BotLogKind.Tool);
            Assert.Equal("ツール「slow_tool」の実行がタイムアウトしました（0.1 秒）。", entry.Message);
            Assert.Null(entry.ErrorDetail);
            Assert.False(entry.Tool!.Succeeded);
            Assert.True(entry.Tool.DurationMs >= 90, $"所要時間 {entry.Tool.DurationMs} ms");
        }

        [Fact]
        public async Task ToolLog_InEnglish()
        {
            FakeChatTool tool = AddTool("get_weather");
            _settings = _settings with { Culture = English };
            _responses.Add(Calls(Call("get_weather")));
            _responses.Add(Text("ok"));

            await RunAsync();

            Assert.Equal("Ran the tool \"get_weather\".", _log.Entries.Single(e => e.Kind == BotLogKind.Tool).Message);
        }

        [Fact]
        public void ToolLog_FailedAndTimedOut_InEnglish()
        {
            Assert.Equal("The tool \"x\" failed.", string.Format(English, Strings.ResourceManager.GetString("BotLog_ToolFailed", English)!, "x"));
            Assert.Equal("The tool \"x\" timed out (30 seconds).", string.Format(English, Strings.ResourceManager.GetString("BotLog_ToolTimedOut", English)!, "x", 30));
        }

        [Fact]
        public async Task ToolLog_OnlyExecutedCallsRecorded()
        {
            // 実行した呼び出しだけを記録する。渡していないツール・上限を超えた呼び出しは記録しない
            AddTool("get_current_time");
            _settings = _settings with { ToolCallLimit = 2 };
            _responses.Add(Calls(Call("get_current_time", """{"n":1}"""), Call("unknown_tool"), Call("get_current_time", """{"n":3}""")));
            _responses.Add(Text("応答"));

            await RunAsync();

            BotLogEntry entry = Assert.Single(_log.Entries, e => e.Kind == BotLogKind.Tool);
            Assert.Equal("""{"n":1}""", entry.Tool!.Arguments);
        }

        [Fact]
        public async Task ToolLog_EachExecutionRecordedInOrder()
        {
            AddTool("get_weather");
            AddTool("get_current_time");
            _responses.Add(Calls(Call("get_weather", """{"city":"東京"}"""), Call("get_weather", """{"city":"大阪"}""")));
            _responses.Add(Calls(Call("get_current_time")));
            _responses.Add(Text("応答"));

            await RunAsync();

            Assert.Equal(
                new[] { "get_weather", "get_weather", "get_current_time" },
                _log.Entries.Where(e => e.Kind == BotLogKind.Tool).Select(e => e.Tool!.Name));
            Assert.Equal(
                new[] { """{"city":"東京"}""", """{"city":"大阪"}""", "{}" },
                _log.Entries.Where(e => e.Kind == BotLogKind.Tool).Select(e => e.Tool!.Arguments));
        }

        [Fact]
        public async Task ToolLog_WriteFails_ResponseContinues()
        {
            AddTool("get_current_time");
            _log.ThrowOnWrite = true;
            _responses.Add(Calls(Call("get_current_time")));
            _responses.Add(Text("10時です。"));

            FakeIncomingMessage message = await RunAsync();

            Assert.Equal(new[] { "10時です。\n-# 使用したツール: get_current_time" }, message.Sent);
        }

        [Fact]
        public async Task ToolLog_CancelAllDuringTool_NotRecorded()
        {
            FakeChatTool tool = AddTool("slow_tool");
            TaskCompletionSource started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            tool.OnExecute = async (_, _, token) =>
            {
                started.SetResult();
                await Task.Delay(Timeout.Infinite, token);
                return string.Empty;
            };
            _responses.Add(Calls(Call("slow_tool")));
            ChatBotService service = CreateService();

            service.Enqueue(new FakeIncomingMessage());
            await WaitAsync(started.Task);
            service.CancelAll();
            await WaitAsync(service.WhenIdleAsync());

            Assert.DoesNotContain(_log.Entries, e => e.Kind == BotLogKind.Tool);
        }

        // ── 静的なヘルパー ─────────────────────────────────────────────────

        [Fact]
        public void FormatToolLogArguments_CompactAndReadable()
        {
            string result = ChatBotService.FormatToolLogArguments(Json("""
                {
                  "city": "東京",
                  "days": [1, 2],
                  "quote": "a\"b"
                }
                """));

            Assert.Equal("""{"city":"東京","days":[1,2],"quote":"a\"b"}""", result);
        }

        [Fact]
        public void FormatToolLogArguments_NoArguments_EmptyObject()
        {
            Assert.Equal("{}", ChatBotService.FormatToolLogArguments(default));
            Assert.Equal("{}", ChatBotService.FormatToolLogArguments(Json("null")));
        }

        [Fact]
        public void FormatToolLogArguments_Long_Truncated()
        {
            string value = new string('あ', 600);

            string result = ChatBotService.FormatToolLogArguments(Json("{\"text\":\"" + value + "\"}"));

            Assert.Equal(ChatBotService.ToolLogArgumentsMaxLength + 1, result.Length);
            Assert.StartsWith("{\"text\":\"あああ", result);
            Assert.EndsWith("あ…", result);
        }

        [Fact]
        public void FormatToolLogArguments_ExactlyMaxLength_NotTruncated()
        {
            // {"t":"..."} の 8 文字 + 本文で、ちょうど上限の長さにする
            string json = "{\"t\":\"" + new string('a', ChatBotService.ToolLogArgumentsMaxLength - 8) + "\"}";

            Assert.Equal(json, ChatBotService.FormatToolLogArguments(Json(json)));
        }

        [Fact]
        public void FormatToolLogArguments_SupplementaryCharacters_NeverSplitIntoSurrogates()
        {
            // BMP 外の文字（「𠮷」・絵文字など）は JSON 化の時点で \uXXXX にエスケープされるため、
            // 切り詰めてもサロゲートペアの片方だけが残ることはない
            string json = "{\"t\":\"" + new string('a', 493) + "𠮷😀\"}";

            string result = ChatBotService.FormatToolLogArguments(Json(json));

            Assert.EndsWith("…", result);
            Assert.DoesNotContain(result, char.IsSurrogate);
        }

        [Fact]
        public void TruncateToolResult_ShortResult_Unchanged()
        {
            Assert.Equal("abc", ChatBotService.TruncateToolResult("abc", 3, Japanese));
        }

        [Fact]
        public void TruncateToolResult_DoesNotSplitSurrogatePair()
        {
            // 「𠮷」はサロゲートペア（2 文字分）。途中で切らずに、その前までにする
            string result = ChatBotService.TruncateToolResult("ab𠮷cd", 3, English);

            Assert.Equal("ab\n(The result was truncated to 3 characters because it was too long.)", result);
        }

        [Fact]
        public void FormatUsedTools_JoinsNames()
        {
            Assert.Equal("-# 使用したツール: a, b", ChatBotService.FormatUsedTools(new[] { "a", "b" }, Japanese));
            Assert.Equal("-# Tools used: a", ChatBotService.FormatUsedTools(new[] { "a" }, English));
        }
    }
}
