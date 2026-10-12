using System.Globalization;

namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// 発言 1 件の処理に使う設定値のスナップショット。
    /// 発言の処理を始める時点で取得し、処理中に設定が変わっても影響を受けないようにする（仕様 2.7）。
    /// </summary>
    /// <param name="Model">使用モデル（仕様 3.4）</param>
    /// <param name="SystemPrompt">システムプロンプト（空の場合は送らない。仕様 2.4）</param>
    /// <param name="HistoryMaxCount">会話履歴の保持件数（1〜100。仕様 2.3）</param>
    /// <param name="Culture">Discord に返すエラーメッセージの言語（GUI の表示言語。仕様 2.8）</param>
    public sealed record ChatBotSettings(string Model, string SystemPrompt, int HistoryMaxCount, CultureInfo Culture)
    {
        /// <summary>
        /// 設定ファイルのボット設定と、現在の表示言語からスナップショットを作る。
        /// </summary>
        /// <param name="botSetting">ボット設定</param>
        /// <param name="culture">現在の GUI の表示言語</param>
        public static ChatBotSettings From(BotSettingData botSetting, CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(botSetting);
            ArgumentNullException.ThrowIfNull(culture);
            return new ChatBotSettings(botSetting.Model, botSetting.SystemPrompt, botSetting.HistoryMaxCount, culture);
        }
    }
}
