using System.Diagnostics;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;
using DiscordLLMChatBot.Services.Tools;
using OllamaLib;
using OllamaLib.Models;
using OllamaLib.Services;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="IChatBotService"/> の実装。
    /// チャンネルごとに処理のタスクを数珠つなぎにすることで、同じチャンネルの発言を受け取った順に処理する。
    /// </summary>
    public sealed class ChatBotService : IChatBotService
    {
        private readonly IOllamaClient _ollamaClient;
        private readonly IConversationHistoryStore _historyStore;
        private readonly IBotLogService _logService;
        private readonly Func<IIncomingMessage, ChatBotSettings> _settingsProvider;
        private readonly IToolService? _toolService;
        private readonly IModelCapabilityCache? _capabilityCache;

        /// <summary><see cref="_tails"/> と <see cref="_cancellation"/> を保護するロック。</summary>
        private readonly object _lock = new object();

        /// <summary>チャンネルごとの、最後に追加した発言の処理タスク。</summary>
        private readonly Dictionary<ulong, Task> _tails = new Dictionary<ulong, Task>();

        /// <summary>現在追加される発言に渡すキャンセルの発生元。<see cref="CancelAll"/> で入れ替える。</summary>
        private CancellationTokenSource _cancellation = new CancellationTokenSource();

        /// <summary>ツールのログに記録する引数の最大の長さ（仕様 7.7）。</summary>
        public const int ToolLogArgumentsMaxLength = 500;

        /// <summary>
        /// ログに記録する引数の JSON の書き出し方（1 行で、日本語や記号をなるべくエスケープせず読みやすくする）。
        /// ログ画面で表示するだけで HTML などに埋め込まないため、緩いエスケープでよい。
        /// </summary>
        private static readonly JsonSerializerOptions ToolLogArgumentsJsonOptions = new JsonSerializerOptions
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        /// <summary>
        /// 依存するサービスと、設定値の取得元を指定して初期化する。
        /// </summary>
        /// <param name="ollamaClient">Ollama クライアント</param>
        /// <param name="historyStore">会話履歴</param>
        /// <param name="logService">ログ</param>
        /// <param name="settingsProvider">発言に使う設定値を返す関数（発言の処理を始めるたびに呼ぶ。プリセットは発言の場所で決まる。仕様 7.3.2）</param>
        /// <param name="toolService">LLM が使えるツール（省略時はツールを使わない。仕様 7.4）</param>
        /// <param name="capabilityCache">モデルがツールに対応しているかどうかの確認（省略時はツールを使わない。仕様 7.4.2）</param>
        public ChatBotService(
            IOllamaClient ollamaClient,
            IConversationHistoryStore historyStore,
            IBotLogService logService,
            Func<IIncomingMessage, ChatBotSettings> settingsProvider,
            IToolService? toolService = null,
            IModelCapabilityCache? capabilityCache = null)
        {
            _ollamaClient = ollamaClient;
            _historyStore = historyStore;
            _logService = logService;
            _settingsProvider = settingsProvider;
            _toolService = toolService;
            _capabilityCache = capabilityCache;
        }

        /// <summary>
        /// Discord に返すエラーメッセージを、例外の種類と言語から決める（仕様 2.8）。
        /// </summary>
        /// <param name="exception">発生した例外</param>
        /// <param name="culture">言語</param>
        public static string GetErrorReply(Exception exception, CultureInfo culture)
        {
            string key = exception is OllamaException ollamaException
                ? ollamaException.Kind switch
                {
                    OllamaErrorKind.ConnectionFailed => "ChatBot_ErrorConnectionFailed",
                    OllamaErrorKind.Timeout => "ChatBot_ErrorTimeout",
                    _ => "ChatBot_ErrorGenerationFailed",
                }
                : "ChatBot_ErrorGenerationFailed";

            return Strings.ResourceManager.GetString(key, culture) ?? key;
        }

        /// <summary>
        /// 応答の末尾に付ける、使用したツールの表示を作る（仕様 7.4.1）。
        /// </summary>
        /// <param name="toolNames">使用したツールの名前（最初に使った順、重複なし）</param>
        /// <param name="culture">言語</param>
        public static string FormatUsedTools(IEnumerable<string> toolNames, CultureInfo culture)
        {
            return string.Format(culture, GetString("ChatBot_UsedTools", culture), string.Join(", ", toolNames));
        }

        /// <summary>
        /// LLM に渡すツールの結果を、最大の長さに切り詰める（仕様 7.4.1）。切り詰めた場合は、その旨を付ける。
        /// </summary>
        /// <param name="result">ツールの結果</param>
        /// <param name="maxLength">最大の長さ（文字数）</param>
        /// <param name="culture">切り詰めた旨の言語</param>
        public static string TruncateToolResult(string result, int maxLength, CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(result);
            if (result.Length <= maxLength)
            {
                return result;
            }

            // サロゲートペアの途中で切らない
            int length = Math.Max(0, maxLength);
            if (length > 0 && char.IsHighSurrogate(result[length - 1]))
            {
                length--;
            }

            return result[..length] + "\n" + string.Format(culture, GetString("ChatBot_ToolResultTruncated", culture), maxLength);
        }

        /// <summary>
        /// ツールのログに記録する引数の文字列を作る。改行・余分な空白のない JSON にし、
        /// <see cref="ToolLogArgumentsMaxLength"/> 文字を超える場合は切り詰めて「…」を付ける。引数がない場合は <c>{}</c>（仕様 7.7）。
        /// </summary>
        /// <param name="arguments">ツールの引数</param>
        /// <returns>ログに記録する文字列</returns>
        public static string FormatToolLogArguments(JsonElement arguments)
        {
            string json = arguments.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
                ? "{}"
                : JsonSerializer.Serialize(arguments, ToolLogArgumentsJsonOptions);

            // BMP 外の文字は JSON 化の時点で \uXXXX にエスケープされるため、どこで切ってもサロゲートペアを分けることはない
            return json.Length <= ToolLogArgumentsMaxLength ? json : json[..ToolLogArgumentsMaxLength] + "…";
        }

        private static string GetString(string key, CultureInfo culture) => Strings.ResourceManager.GetString(key, culture) ?? key;

        /// <inheritdoc />
        public void Enqueue(IIncomingMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            lock (_lock)
            {
                CancellationToken token = _cancellation.Token;
                Task previous = _tails.TryGetValue(message.ChannelId, out Task? tail) ? tail : Task.CompletedTask;

                // 受信イベントのスレッドをふさがないよう、処理はスレッドプールで行う
                _tails[message.ChannelId] = Task.Run(() => RunAfterAsync(previous, message, token));
            }
        }

        /// <inheritdoc />
        public void CancelAll()
        {
            CancellationTokenSource old;
            lock (_lock)
            {
                old = _cancellation;
                _cancellation = new CancellationTokenSource();
            }

            // 処理中のタスクがトークンを参照し続けるため、古い CancellationTokenSource は破棄しない（GC に任せる）
            old.Cancel();
        }

        /// <inheritdoc />
        public Task WhenIdleAsync()
        {
            lock (_lock)
            {
                return Task.WhenAll(_tails.Values.ToArray());
            }
        }

        /// <summary>
        /// 同じチャンネルの前の発言の処理が終わるのを待ってから、この発言を処理する。
        /// </summary>
        private async Task RunAfterAsync(Task previous, IIncomingMessage message, CancellationToken cancellationToken)
        {
            try
            {
                await previous;
            }
            catch (Exception)
            {
                // 前の処理の失敗で、後続の発言の処理を止めない（ProcessAsync は例外を外に出さないが、念のため）
            }

            try
            {
                await ProcessAsync(message, cancellationToken);
            }
            catch (Exception ex)
            {
                // 設定値の取得失敗など、想定外の例外。チャンネルの処理の連鎖を止めないよう、ログに記録して終える
                await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, message.Location, errorDetail: BotLogService.FormatException(ex));
            }
        }

        /// <summary>
        /// 発言 1 件を処理する。例外は外に出さない（ログに記録し、可能ならエラーメッセージを返信する）。
        /// </summary>
        private async Task ProcessAsync(IIncomingMessage message, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                // 処理を始める前に停止された
                return;
            }

            ChatBotSettings settings = _settingsProvider(message);
            int historyMaxCount = Math.Clamp(settings.HistoryMaxCount, ConversationHistoryStore.MinMaxCount, ConversationHistoryStore.MaxMaxCount);

            await WriteLogSafelyAsync(BotLogKind.Received, message.Content, message.Location, author: message.AuthorDisplayName);

            // 複数人が話すチャンネルで誰の発言か区別できるよう、「表示名: 本文」の形にする（仕様 2.4）
            ChatMessage userMessage = new ChatMessage(ChatRole.User, $"{message.AuthorDisplayName}: {message.Content}");

            try
            {
                List<ChatMessage> request = new List<ChatMessage>();
                if (!string.IsNullOrWhiteSpace(settings.SystemPrompt))
                {
                    request.Add(new ChatMessage(ChatRole.System, settings.SystemPrompt));
                }

                // 生成中に /reset で履歴が消去された場合に、消去前の会話の続きを追加しないよう、版を控えておく（仕様 7.2.2）
                long historyVersion = _historyStore.GetVersion(message.ChannelId);
                request.AddRange(_historyStore.GetHistory(message.ChannelId, historyMaxCount));
                request.Add(userMessage);

                // ツールの実行中も含めて、入力中の表示を続ける（仕様 7.4.1）
                ChatResult result;
                IReadOnlyList<string> usedTools;
                using (message.EnterTypingState())
                {
                    (result, usedTools) = await GenerateAsync(message, settings, request, cancellationToken);
                }

                // 使用したツールの表示は、返信にだけ付ける（会話履歴とログには含めない。仕様 7.4.1）
                string reply = usedTools.Count > 0 && settings.ShowUsedTools
                    ? result.Content + "\n" + FormatUsedTools(usedTools, settings.Culture)
                    : result.Content;
                await message.SendResponseAsync(reply, cancellationToken);

                // 返信まで成功したときだけ履歴に追加する（仕様 2.3）。生成中に履歴が消去されていれば追加しない
                _historyStore.AddExchange(
                    message.ChannelId, userMessage, new ChatMessage(ChatRole.Assistant, result.Content), historyMaxCount, historyVersion);
                await WriteLogSafelyAsync(BotLogKind.Response, result.Content, message.Location, model: result.Model);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // ボットの停止による中断。Discord には何も送らない（仕様 3.2）
            }
            catch (Exception ex)
            {
                await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, message.Location, errorDetail: BotLogService.FormatException(ex));
                await SendErrorReplyAsync(message, ex, settings.Culture, cancellationToken);
            }
        }

        /// <summary>
        /// 応答を生成する。使えるツールがあり、モデルがツールに対応していれば、ツールを使った応答の流れ（仕様 7.4.1）で生成する。
        /// </summary>
        /// <param name="message">発言</param>
        /// <param name="settings">発言に使う設定値</param>
        /// <param name="request">問い合わせるメッセージ（ツールの呼び出しと結果を、この後ろに追加していく）</param>
        /// <param name="cancellationToken">ボットの停止による中断</param>
        /// <returns>最後の応答と、使用したツールの名前（最初に使った順、重複なし）</returns>
        private async Task<(ChatResult Result, IReadOnlyList<string> UsedTools)> GenerateAsync(
            IIncomingMessage message, ChatBotSettings settings, List<ChatMessage> request, CancellationToken cancellationToken)
        {
            IReadOnlyList<IChatTool> tools = await GetToolsAsync(message, settings, cancellationToken);
            if (tools.Count == 0)
            {
                return (await _ollamaClient.ChatAsync(settings.Model, request, cancellationToken), Array.Empty<string>());
            }

            // 実行できるのは、この発言で LLM に渡したツールだけ（権限のないツールを実行させない。仕様 7.5）
            Dictionary<string, IChatTool> toolsByName = tools.ToDictionary(t => t.Name, StringComparer.Ordinal);
            ToolDefinition[] definitions = tools.Select(t => t.GetDefinition(settings.Culture) with { Name = t.Name }).ToArray();
            int limit = Math.Clamp(settings.ToolCallLimit, ChatBotSettings.MinToolCallLimit, ChatBotSettings.MaxToolCallLimit);
            int callCount = 0;
            List<string> usedTools = new List<string>();

            while (true)
            {
                ChatResult result = await _ollamaClient.ChatAsync(settings.Model, request, definitions, cancellationToken);
                if (!result.HasToolCalls)
                {
                    return (result, usedTools);
                }

                // ツールの呼び出しと一緒に返った本文は送らず、経過として問い合わせに加える
                request.Add(ChatMessage.FromToolCallResult(result));
                foreach (ToolCall call in result.ToolCalls)
                {
                    string content;
                    if (callCount >= limit)
                    {
                        content = GetString("ChatBot_ToolResultLimitReached", settings.Culture);
                    }
                    else
                    {
                        callCount++;
                        if (toolsByName.TryGetValue(call.Name, out IChatTool? tool))
                        {
                            if (!usedTools.Contains(call.Name))
                            {
                                usedTools.Add(call.Name);
                            }

                            content = await ExecuteToolAsync(tool, call, message, settings, cancellationToken);
                        }
                        else
                        {
                            content = string.Format(settings.Culture, GetString("ChatBot_ToolResultUnavailable", settings.Culture), call.Name);
                        }
                    }

                    request.Add(ChatMessage.ToolResult(call, content));
                }

                if (callCount >= limit)
                {
                    // 上限に達したら、ツールを渡さずに最後の問い合わせを行う（仕様 7.4.1）
                    ChatResult final = await _ollamaClient.ChatAsync(settings.Model, request, cancellationToken);
                    if (string.IsNullOrWhiteSpace(final.Content))
                    {
                        // ツールを渡していないのにツールの呼び出しだけが返った場合など。空の応答はエラーとして扱う（仕様 2.5）
                        throw new InvalidOperationException(GetString("ChatBot_ErrorEmptyResponseAfterTools", settings.Culture));
                    }

                    return (final, usedTools);
                }
            }
        }

        /// <summary>
        /// この発言で LLM に渡すツールを返す。使えるツールがない場合・モデルがツールに対応していない場合は空を返す（仕様 7.4.1・7.4.2）。
        /// </summary>
        private async Task<IReadOnlyList<IChatTool>> GetToolsAsync(IIncomingMessage message, ChatBotSettings settings, CancellationToken cancellationToken)
        {
            if (_toolService is null || _capabilityCache is null)
            {
                return Array.Empty<IChatTool>();
            }

            // 使えるツールがなければ、モデルの機能も確認しない
            IReadOnlyList<IChatTool> tools = _toolService.GetAvailableTools(PermissionContext.From(message));
            if (tools.Count == 0 || !await _capabilityCache.SupportsToolsAsync(settings.Model, cancellationToken))
            {
                return Array.Empty<IChatTool>();
            }

            return tools;
        }

        /// <summary>
        /// ツールを 1 回実行し、LLM に返す結果を返す。失敗・タイムアウトした場合は、その旨を結果として返す（仕様 7.4.1）。
        /// 実行したことは、種別「ツール」のログに記録する（仕様 7.7）。
        /// ボットの停止による中断だけは <see cref="OperationCanceledException"/> のまま投げる（ログには記録しない）。
        /// </summary>
        private async Task<string> ExecuteToolAsync(
            IChatTool tool, ToolCall call, IIncomingMessage message, ChatBotSettings settings, CancellationToken cancellationToken)
        {
            CultureInfo culture = settings.Culture;
            string content;
            string logText;
            string? errorDetail = null;
            bool succeeded = false;
            long started = Stopwatch.GetTimestamp();
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(settings.ToolTimeout);
                try
                {
                    // 中断に応じないツールでも待ち続けないよう、待つ側でもタイムアウトさせる。
                    // 同期的に処理するツールで応答の処理をふさがないよう、スレッドプールで実行する
                    string result = await Task.Run(() => tool.ExecuteAsync(call.Arguments, culture, timeout.Token), timeout.Token)
                        .WaitAsync(timeout.Token);
                    content = TruncateToolResult(result ?? string.Empty, settings.ToolResultMaxLength, culture);
                    logText = string.Format(culture, GetString("BotLog_ToolSucceeded", culture), tool.Name);
                    succeeded = true;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (OperationCanceledException) when (timeout.IsCancellationRequested)
                {
                    content = string.Format(culture, GetString("ChatBot_ToolResultTimeout", culture), settings.ToolTimeout.TotalSeconds);
                    logText = string.Format(culture, GetString("BotLog_ToolTimedOut", culture), tool.Name, settings.ToolTimeout.TotalSeconds);
                }
                catch (Exception ex)
                {
                    content = string.Format(culture, GetString("ChatBot_ToolResultFailed", culture), ex.Message);
                    logText = string.Format(culture, GetString("BotLog_ToolFailed", culture), tool.Name);
                    errorDetail = BotLogService.FormatException(ex);
                }
            }

            long durationMs = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            BotLogToolInfo info = new BotLogToolInfo(tool.Name, ToolCaller.Llm, FormatToolLogArguments(call.Arguments), succeeded, durationMs);
            await WriteLogSafelyAsync(
                BotLogKind.Tool, logText, message.Location, author: message.AuthorDisplayName, errorDetail: errorDetail, tool: info);
            return content;
        }

        /// <summary>
        /// エラーメッセージを返信する。送信にも失敗した場合はログに記録するだけにする（仕様 2.8）。
        /// </summary>
        private async Task SendErrorReplyAsync(IIncomingMessage message, Exception error, CultureInfo culture, CancellationToken cancellationToken)
        {
            try
            {
                await message.SendResponseAsync(GetErrorReply(error, culture), cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // ボットの停止による中断
            }
            catch (Exception ex)
            {
                await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, message.Location, errorDetail: BotLogService.FormatException(ex));
            }
        }

        /// <summary>
        /// ログを記録する。ログの書き込みに失敗しても、応答の処理は止めない。
        /// </summary>
        private async Task WriteLogSafelyAsync(
            BotLogKind kind, string text, string? location, string? author = null, string? model = null, string? errorDetail = null,
            BotLogToolInfo? tool = null)
        {
            try
            {
                await _logService.WriteAsync(kind, text, location, author, model, errorDetail, tool);
            }
            catch (Exception)
            {
                // ログに書けない状況でボットの応答まで止めないよう、ここで握りつぶす
            }
        }
    }
}
