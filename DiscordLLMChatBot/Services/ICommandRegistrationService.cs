namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// スラッシュコマンドを、設定で選んだサーバーに登録し、選ばれていないサーバーからは削除する（仕様 7.2.1）。
    /// </summary>
    public interface ICommandRegistrationService
    {
        /// <summary>
        /// 登録し直しを要求する。ボットが稼働中でなければ何もしない。すぐに戻り、登録はバックグラウンドで行う。
        /// 登録の実行中に要求された場合は、実行中の登録が終わってから 1 回だけ登録し直す。
        /// </summary>
        void RequestSync();

        /// <summary>
        /// 実行中・実行待ちの登録がすべて終わるまで待つ。
        /// </summary>
        Task WhenIdleAsync();
    }
}
