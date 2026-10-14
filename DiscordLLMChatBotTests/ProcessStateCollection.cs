namespace DiscordLLMChatBotTests
{
    /// <summary>
    /// 作業フォルダー（<see cref="Environment.CurrentDirectory"/>）など、プロセス全体で共有される状態を一時的に変更するテストをまとめるコレクション。
    /// 変更が他のテストに影響しないよう、このコレクションのテストは他のテストと並行して実行しない。
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class ProcessStateCollection
    {
        /// <summary>コレクション名。</summary>
        public const string Name = "ProcessState";
    }
}
