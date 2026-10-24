using System.Globalization;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;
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

        /// <summary><see cref="_tails"/> と <see cref="_cancellation"/> を保護するロック。</summary>
        private readonly object _lock = new object();

        /// <summary>チャンネルごとの、最後に追加した発言の処理タスク。</summary>
        private readonly Dictionary<ulong, Task> _tails = new Dictionary<ulong, Task>();

        /// <summary>現在追加される発言に渡すキャンセルの発生元。<see cref="CancelAll"/> で入れ替える。</summary>
        private CancellationTokenSource _cancellation = new CancellationTokenSource();

        /// <summary>
        /// 依存するサービスと、設定値の取得元を指定して初期化する。
        /// </summary>
        /// <param name="ollamaClient">Ollama クライアント</param>
        /// <param name="historyStore">会話履歴</param>
        /// <param name="logService">ログ</param>
        /// <param name="settingsProvider">発言に使う設定値を返す関数（発言の処理を始めるたびに呼ぶ。プリセットは発言の場所で決まる。仕様 7.3.2）</param>
        public ChatBotService(
            IOllamaClient ollamaClient,
            IConversationHistoryStore historyStore,
            IBotLogService logService,
            Func<IIncomingMessage, ChatBotSettings> settingsProvider)
        {
            _ollamaClient = ollamaClient;
            _historyStore = historyStore;
            _logService = logService;
            _settingsProvider = settingsProvider;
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

                ChatResult result;
                using (message.EnterTypingState())
                {
                    result = await _ollamaClient.ChatAsync(settings.Model, request, cancellationToken);
                }

                await message.SendResponseAsync(result.Content, cancellationToken);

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
            BotLogKind kind, string text, string? location, string? author = null, string? model = null, string? errorDetail = null)
        {
            try
            {
                await _logService.WriteAsync(kind, text, location, author, model, errorDetail);
            }
            catch (Exception)
            {
                // ログに書けない状況でボットの応答まで止めないよう、ここで握りつぶす
            }
        }
    }
}
