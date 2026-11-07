namespace DiscordLLMChatBot.Services.Commands
{
    /// <summary>
    /// コマンドの候補（オートコンプリート）で共通に使う値（仕様 7.2.2）。
    /// </summary>
    public static class CommandChoices
    {
        /// <summary>
        /// 「一覧を表示する」選択肢の値。これを選んで実行した場合は、<c>name</c> を省略した場合と同じに扱う。
        /// Discord はコマンドを選ぶと候補を開き、Enter で先頭の候補を選ぶため、省略して実行するための選択肢として候補の先頭に置く。
        /// プリセット名（50 文字以内）・モデル名と重ならないよう、51 文字以上（Discord の上限の 100 文字以内）の決まった文字列にしている。
        /// </summary>
        public const string ShowListValue = "__discord_llm_chatbot__show_current_setting_and_list__";

        /// <summary>
        /// コマンドの引数の値から、指定された名前を取り出す。省略された場合・空の場合・「一覧を表示する」選択肢の場合は null を返す。
        /// </summary>
        /// <param name="options">コマンドの引数</param>
        /// <param name="optionName">引数名</param>
        public static string? GetName(IReadOnlyDictionary<string, object?> options, string optionName)
        {
            ArgumentNullException.ThrowIfNull(options);
            string? name = options.TryGetValue(optionName, out object? value) ? (value as string)?.Trim() : null;
            return string.IsNullOrEmpty(name) || name == ShowListValue ? null : name;
        }
    }
}
