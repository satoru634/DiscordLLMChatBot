using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;
using DiscordLLMChatBot.Services.Commands;
using McpHostLib.Models;
using McpHostLib.Services;

namespace DiscordLLMChatBot.Services.Plugins
{
    /// <summary>
    /// プラグインのコマンド 1 つ（仕様 7.2.3）。LLM を介さずに、指定された引数でプラグインのツールを実行し、結果を返す。
    /// 権限の確認・受信のログは <see cref="SlashCommandService"/> が行う。
    /// </summary>
    public sealed class PluginCommandHandler : ISlashCommandHandler
    {
        private readonly IPluginHost _host;
        private readonly IBotLogService _logService;
        private readonly string _description;
        private readonly IReadOnlyList<SlashCommandOptionDefinition> _options;
        private readonly TimeSpan _timeout;
        private readonly int _resultMaxLength;

        /// <param name="host">プラグインの管理</param>
        /// <param name="pluginId">プラグインの id</param>
        /// <param name="name">コマンド名</param>
        /// <param name="description">コマンドの説明（マニフェストの <c>description</c>）</param>
        /// <param name="toolName">実行するツールの名前（プラグインの中での名前）</param>
        /// <param name="options">コマンドの引数（ツールの引数の型から作ったもの）</param>
        /// <param name="logService">ログ</param>
        /// <param name="timeout">実行のタイムアウト（省略時は 30 秒。仕様 7.4.1 と同じ）</param>
        /// <param name="resultMaxLength">結果の最大の長さ（省略時は 8000 文字。仕様 7.4.1 と同じ）</param>
        public PluginCommandHandler(
            IPluginHost host,
            string pluginId,
            string name,
            string description,
            string toolName,
            IReadOnlyList<SlashCommandOptionDefinition> options,
            IBotLogService logService,
            TimeSpan? timeout = null,
            int? resultMaxLength = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            PluginId = pluginId ?? throw new ArgumentNullException(nameof(pluginId));
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _description = description ?? throw new ArgumentNullException(nameof(description));
            ToolName = toolName ?? throw new ArgumentNullException(nameof(toolName));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _logService = logService ?? throw new ArgumentNullException(nameof(logService));
            _timeout = timeout ?? ChatBotSettings.DefaultToolTimeout;
            _resultMaxLength = resultMaxLength ?? ChatBotSettings.DefaultToolResultMaxLength;
            LogToolName = PluginChatTool.GetToolName(pluginId, toolName);
        }

        /// <inheritdoc />
        public string Name { get; }

        /// <summary>プラグインの id。</summary>
        public string PluginId { get; }

        /// <summary>実行するツールの名前（プラグインの中での名前）。</summary>
        public string ToolName { get; }

        /// <summary>ログに記録するツールの名前（LLM に渡す名前と同じ。仕様 7.7）。</summary>
        public string LogToolName { get; }

        /// <inheritdoc />
        public SlashCommandDefinition GetDefinition(CultureInfo culture) => new SlashCommandDefinition(Name, _description, _options);

        /// <inheritdoc />
        public async Task ExecuteAsync(ISlashCommandContext context, CultureInfo culture, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(culture);

            // ツールの実行はすぐに終わらないことがあるため、先に遅延応答（チャンネルの全員に見えるもの）を返す（仕様 7.2.4）
            await context.DeferAsync(ephemeral: false, cancellationToken);

            JsonElement arguments = PluginCommandOptions.BuildArguments(context.Options);
            string reply;
            string logText;
            string? errorDetail = null;
            bool succeeded = false;
            long started = Stopwatch.GetTimestamp();
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(_timeout);
                try
                {
                    PluginToolResult result = await _host.CallToolAsync(PluginId, ToolName, arguments, timeout.Token).WaitAsync(timeout.Token);
                    string text = ChatBotService.TruncateToolResult(result.Text ?? string.Empty, _resultMaxLength, culture);
                    if (result.IsError)
                    {
                        // ツールが失敗を返した場合は、その本文を示す（ツールの結果なので、そのまま示してよい）
                        reply = Strings.Format("Command_Plugin_ToolError", culture, string.IsNullOrWhiteSpace(text)
                            ? Strings.Get("Plugin_ToolReturnedErrorWithoutText", culture)
                            : text);
                        logText = Strings.Format("BotLog_ToolFailed", culture, LogToolName);
                        errorDetail = BotLogService.FormatException(new PluginToolFailedException(result.Text, culture));
                    }
                    else
                    {
                        reply = string.IsNullOrWhiteSpace(text) ? Strings.Get("Command_Plugin_EmptyResult", culture) : text;
                        logText = Strings.Format("BotLog_ToolSucceeded", culture, LogToolName);
                        succeeded = true;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    // ボットの停止による中断。Discord には何も送らない（ログにも記録しない）
                    throw;
                }
                catch (OperationCanceledException) when (timeout.IsCancellationRequested)
                {
                    reply = Strings.Format("Command_Plugin_Timeout", culture, _timeout.TotalSeconds);
                    logText = Strings.Format("BotLog_ToolTimedOut", culture, LogToolName, _timeout.TotalSeconds);
                }
                catch (Exception ex)
                {
                    // プラグインが動いていない・プロトコルのエラーなど。詳細はログにだけ記録する（仕様 7.2.4）
                    reply = Strings.Get("Command_Failed", culture);
                    logText = Strings.Format("BotLog_ToolFailed", culture, LogToolName);
                    errorDetail = BotLogService.FormatException(ex);
                }
            }

            long durationMs = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            BotLogToolInfo info = new BotLogToolInfo(
                LogToolName, ToolCaller.Command, ChatBotService.FormatToolLogArguments(arguments), succeeded, durationMs);
            await WriteLogSafelyAsync(logText, context, errorDetail, info);
            await context.RespondAsync(reply, ephemeral: false, cancellationToken);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<AutocompleteChoice>> GetAutocompleteChoicesAsync(
            IAutocompleteContext context, CultureInfo culture, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<AutocompleteChoice>>(Array.Empty<AutocompleteChoice>());

        /// <summary>
        /// ツールのログを記録する。ログの書き込みに失敗しても、コマンドの処理は止めない。
        /// </summary>
        private async Task WriteLogSafelyAsync(string text, ISlashCommandContext context, string? errorDetail, BotLogToolInfo info)
        {
            try
            {
                await _logService.WriteAsync(BotLogKind.Tool, text, context.Location, context.UserDisplayName, errorDetail: errorDetail, tool: info);
            }
            catch (Exception)
            {
                // ログに書けない状況でコマンドの処理まで止めないよう、ここで握りつぶす
            }
        }
    }
}
