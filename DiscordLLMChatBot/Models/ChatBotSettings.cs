using System.Globalization;

namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// 発言 1 件の処理に使う設定値のスナップショット。
    /// 発言の処理を始める時点で取得し、処理中に設定が変わっても影響を受けないようにする（仕様 2.7）。
    /// </summary>
    /// <param name="Model">使用モデル（仕様 3.4）</param>
    /// <param name="SystemPrompt">システムプロンプト（その発言に使うプリセットの本文。空の場合は送らない。仕様 2.4・7.3.2）</param>
    /// <param name="HistoryMaxCount">会話履歴の保持件数（1〜100。仕様 2.3）</param>
    /// <param name="Culture">Discord に返すエラーメッセージの言語（GUI の表示言語。仕様 2.8）</param>
    public sealed record ChatBotSettings(string Model, string SystemPrompt, int HistoryMaxCount, CultureInfo Culture)
    {
        /// <summary>1 回の応答でツールを呼べる回数の既定値（仕様 7.4.1）。</summary>
        public const int DefaultToolCallLimit = 5;

        /// <summary>1 回の応答でツールを呼べる回数の最小値。</summary>
        public const int MinToolCallLimit = 1;

        /// <summary>1 回の応答でツールを呼べる回数の最大値。</summary>
        public const int MaxToolCallLimit = 20;

        /// <summary>LLM に渡すツールの結果の最大の長さ（文字数。仕様 7.4.1）。</summary>
        public const int DefaultToolResultMaxLength = 8000;

        /// <summary>ツール 1 回の実行のタイムアウト（仕様 7.4.1）。</summary>
        public static readonly TimeSpan DefaultToolTimeout = TimeSpan.FromSeconds(30);

        /// <summary>1 回の応答でツールを呼べる回数（1〜20。仕様 7.4.1）。</summary>
        public int ToolCallLimit { get; init; } = DefaultToolCallLimit;

        /// <summary>使用したツールの名前を応答の末尾に表示するかどうか（仕様 7.4.1）。</summary>
        public bool ShowUsedTools { get; init; } = true;

        /// <summary>ツール 1 回の実行のタイムアウト（固定値。テストでは短くする）。</summary>
        public TimeSpan ToolTimeout { get; init; } = DefaultToolTimeout;

        /// <summary>LLM に渡すツールの結果の最大の長さ（固定値。テストでは短くする）。</summary>
        public int ToolResultMaxLength { get; init; } = DefaultToolResultMaxLength;

        /// <summary>
        /// 設定ファイルのボット設定、発言に使うプリセットの本文、現在の表示言語からスナップショットを作る。
        /// </summary>
        /// <param name="botSetting">ボット設定</param>
        /// <param name="systemPrompt">発言に使うプリセットの本文（仕様 7.3.2）</param>
        /// <param name="culture">現在の GUI の表示言語</param>
        public static ChatBotSettings From(BotSettingData botSetting, string systemPrompt, CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(botSetting);
            ArgumentNullException.ThrowIfNull(systemPrompt);
            ArgumentNullException.ThrowIfNull(culture);
            return new ChatBotSettings(botSetting.Model, systemPrompt, botSetting.HistoryMaxCount, culture)
            {
                ToolCallLimit = botSetting.ToolCallLimit,
                ShowUsedTools = botSetting.ShowUsedTools,
            };
        }
    }
}
