namespace DiscordLLMChatBotTests
{
    /// <summary>
    /// <see cref="DiscordLLMChatBot.Helpers.LocalizationManager"/>（プロセス全体で共有するシングルトン）の表示言語を変更するテストをまとめるコレクション。
    /// 表示言語の変更が他のテストに影響しないよう、このコレクションのテストは他のテストと並行して実行しない。
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class LocalizationCollection
    {
        /// <summary>コレクション名。</summary>
        public const string Name = "LocalizationManager";
    }
}
