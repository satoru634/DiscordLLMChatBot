using System.Globalization;
using System.Text;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;
using DiscordLLMChatBot.Services.Commands;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="ISlashCommandService"/> の実装。
    /// コマンドごとに、受信のログ → 権限の確認 → コマンドの処理、の順に行い、想定外のエラーには共通のメッセージで応答する（仕様 7.2.2）。
    /// </summary>
    public sealed class SlashCommandService : ISlashCommandService
    {
        /// <summary>オートコンプリートの候補を用意する時間の上限の既定値（Discord は 3 秒以内の応答を求める）。</summary>
        public static readonly TimeSpan DefaultAutocompleteTimeout = TimeSpan.FromSeconds(2);

        private readonly TimeSpan _autocompleteTimeout;

        private readonly IReadOnlyList<ISlashCommandHandler> _handlers;
        private readonly IPluginService? _pluginService;
        private readonly IPermissionService _permissionService;
        private readonly IBotLogService _logService;
        private readonly Func<CultureInfo> _cultureProvider;

        /// <summary><see cref="_running"/> と <see cref="_cancellation"/> を保護するロック。</summary>
        private readonly object _lock = new object();

        /// <summary>実行中の処理。</summary>
        private readonly HashSet<Task> _running = new HashSet<Task>();

        /// <summary>現在受け付ける処理に渡すキャンセルの発生元。<see cref="CancelAll"/> で入れ替える。</summary>
        private CancellationTokenSource _cancellation = new CancellationTokenSource();

        /// <param name="handlers">コマンドの処理（登録・表示の順）</param>
        /// <param name="permissionService">権限</param>
        /// <param name="logService">ログ</param>
        /// <param name="cultureProvider">現在の GUI の表示言語を返す関数</param>
        /// <param name="autocompleteTimeout">オートコンプリートの候補を用意する時間の上限（省略時は <see cref="DefaultAutocompleteTimeout"/>）</param>
        /// <param name="pluginService">プラグイン（null の場合は、組み込みのコマンドだけを扱う）</param>
        public SlashCommandService(
            IEnumerable<ISlashCommandHandler> handlers,
            IPermissionService permissionService,
            IBotLogService logService,
            Func<CultureInfo> cultureProvider,
            TimeSpan? autocompleteTimeout = null,
            IPluginService? pluginService = null)
        {
            _autocompleteTimeout = autocompleteTimeout ?? DefaultAutocompleteTimeout;
            ArgumentNullException.ThrowIfNull(handlers);
            _handlers = handlers.ToArray();
            _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
            _logService = logService ?? throw new ArgumentNullException(nameof(logService));
            _cultureProvider = cultureProvider ?? throw new ArgumentNullException(nameof(cultureProvider));
            _pluginService = pluginService;
            if (_pluginService != null)
            {
                _pluginService.PluginsChanged += (_, _) => CommandsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <inheritdoc />
        public event EventHandler? CommandsChanged;

        /// <inheritdoc />
        public IReadOnlyList<string> CommandNames => GetHandlers(activeOnly: false).Select(h => h.Name).ToArray();

        /// <inheritdoc />
        public IReadOnlyList<SlashCommandDefinition> GetCommandDefinitions(CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(culture);
            return GetHandlers(activeOnly: true)
                .Where(h => _permissionService.GetPermission(FeatureKind.Command, h.Name).IsEnabled)
                .Select(h => h.GetDefinition(culture))
                .ToArray();
        }

        /// <summary>
        /// 組み込みのコマンドと、プラグインのコマンドを返す（名前が重なるものは先のものだけ）。
        /// </summary>
        /// <param name="activeOnly">true の場合、使えなくなったプラグインのコマンドを除く（Discord に登録するもの）</param>
        private IReadOnlyList<ISlashCommandHandler> GetHandlers(bool activeOnly)
        {
            IReadOnlyList<ISlashCommandHandler> plugins = _pluginService == null
                ? Array.Empty<ISlashCommandHandler>()
                : activeOnly ? _pluginService.GetActiveCommands() : _pluginService.GetKnownCommands();
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            return _handlers.Concat(plugins).Where(h => names.Add(h.Name)).ToArray();
        }

        /// <inheritdoc />
        public void Enqueue(ISlashCommandContext command)
        {
            ArgumentNullException.ThrowIfNull(command);
            Start(token => HandleCommandAsync(command, token));
        }

        /// <inheritdoc />
        public void EnqueueAutocomplete(IAutocompleteContext request)
        {
            ArgumentNullException.ThrowIfNull(request);
            Start(token => HandleAutocompleteAsync(request, token));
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
                return Task.WhenAll(_running.ToArray());
            }
        }

        /// <summary>
        /// コマンドを表す文（例: <c>/model name:gemma3</c>）を作る。受信のログの本文に使う（仕様 7.7）。
        /// </summary>
        public static string FormatCommandText(ISlashCommandContext command)
        {
            ArgumentNullException.ThrowIfNull(command);
            StringBuilder text = new StringBuilder("/").Append(command.CommandName);
            foreach (KeyValuePair<string, object?> option in command.Options)
            {
                string value = option.Value switch
                {
                    bool b => b ? "true" : "false",
                    IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                    null => string.Empty,
                    _ => option.Value.ToString() ?? string.Empty,
                };
                text.Append(' ').Append(option.Key).Append(':').Append(value);
            }

            return text.ToString();
        }

        /// <summary>
        /// 処理をスレッドプールで始め、終わるまで実行中として控えておく。
        /// </summary>
        private void Start(Func<CancellationToken, Task> process)
        {
            Task task;
            lock (_lock)
            {
                CancellationToken token = _cancellation.Token;

                // 受信イベントのスレッドをふさがないよう、処理はスレッドプールで行う
                task = Task.Run(() => process(token));
                _running.Add(task);
            }

            task.ContinueWith(t =>
            {
                lock (_lock)
                {
                    _running.Remove(t);
                }
            }, TaskScheduler.Default);
        }

        /// <summary>
        /// コマンド 1 件を処理する。例外は外に出さない。
        /// </summary>
        private async Task HandleCommandAsync(ISlashCommandContext command, CancellationToken cancellationToken)
        {
            CultureInfo culture = _cultureProvider();
            await WriteLogSafelyAsync(BotLogKind.Received, FormatCommandText(command), command.Location, author: command.UserDisplayName);

            ISlashCommandHandler? handler = FindHandler(command.CommandName);
            if (handler == null || !_permissionService.IsAllowed(FeatureKind.Command, command.CommandName, PermissionContext.From(command)))
            {
                // 権限がない、または無効・不明なコマンド（仕様 7.2.2・7.5）
                await RespondSafelyAsync(command, Strings.Get("Command_NoPermission", culture), cancellationToken);
                return;
            }

            try
            {
                await handler.ExecuteAsync(command, culture, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // ボットの停止による中断。Discord には何も送らない
            }
            catch (Exception ex)
            {
                await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, command.Location, errorDetail: BotLogService.FormatException(ex));
                await RespondSafelyAsync(command, Strings.Get("Command_Failed", culture), cancellationToken);
            }
        }

        /// <summary>
        /// オートコンプリート 1 件を処理する。権限がない場合や、候補を期限内に用意できなかった場合は、候補を出さない。例外は外に出さない。
        /// </summary>
        private async Task HandleAutocompleteAsync(IAutocompleteContext request, CancellationToken cancellationToken)
        {
            IReadOnlyList<AutocompleteChoice> choices = Array.Empty<AutocompleteChoice>();
            ISlashCommandHandler? handler = FindHandler(request.CommandName);
            if (handler != null && _permissionService.IsAllowed(FeatureKind.Command, request.CommandName, PermissionContext.From(request)))
            {
                using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(_autocompleteTimeout);
                try
                {
                    choices = await handler.GetAutocompleteChoicesAsync(request, _cultureProvider(), timeout.Token);
                }
                catch (Exception)
                {
                    // 入力のたびに届くため、ログには記録せず、候補なしで応答する
                }
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            try
            {
                await request.RespondAsync(choices, cancellationToken);
            }
            catch (Exception)
            {
                // 応答の期限切れなど。入力のたびに届くため、ログには記録しない
            }
        }

        private ISlashCommandHandler? FindHandler(string name)
            => GetHandlers(activeOnly: false).FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.Ordinal));

        /// <summary>
        /// 実行した人だけに見えるメッセージで応答する。送信に失敗した場合はログに記録するだけにする。
        /// </summary>
        private async Task RespondSafelyAsync(ISlashCommandContext command, string text, CancellationToken cancellationToken)
        {
            try
            {
                await command.RespondAsync(text, ephemeral: true, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // ボットの停止による中断
            }
            catch (Exception ex)
            {
                await WriteLogSafelyAsync(BotLogKind.Error, ex.Message, command.Location, errorDetail: BotLogService.FormatException(ex));
            }
        }

        /// <summary>
        /// ログを記録する。ログの書き込みに失敗しても、コマンドの処理は止めない。
        /// </summary>
        private async Task WriteLogSafelyAsync(BotLogKind kind, string message, string? location, string? author = null, string? errorDetail = null)
        {
            try
            {
                await _logService.WriteAsync(kind, message, location, author, errorDetail: errorDetail);
            }
            catch (Exception)
            {
                // ログに書けない状況でコマンドの処理まで止めないよう、ここで握りつぶす
            }
        }
    }
}
