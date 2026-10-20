using System.Windows.Threading;

namespace DiscordLLMChatBot.Helpers
{
    /// <summary>
    /// UI スレッド以外（Discord.Net のスレッド、ログの書き込みスレッドなど）から届いた変更を、UI スレッドで反映するためのヘルパー。
    /// </summary>
    public static class UiThread
    {
        /// <summary>
        /// アプリの Dispatcher を使って、UI スレッドで処理を実行する。
        /// UI スレッドから呼ばれた場合、またはアプリの Dispatcher がない場合（テストなど）は、その場で実行する。
        /// UI スレッド以外から呼ばれた場合は、完了を待たずに戻る。
        /// </summary>
        /// <param name="action">実行する処理</param>
        public static void Run(Action action)
        {
            Dispatcher? dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                dispatcher.BeginInvoke(action);
            }
        }

        /// <summary>
        /// アプリの Dispatcher を使って、UI スレッドで処理を実行し、完了を待てる <see cref="Task"/> を返す。
        /// UI スレッドから呼ばれた場合、またはアプリの Dispatcher がない場合（テストなど）は、その場で実行する。
        /// </summary>
        /// <param name="action">実行する処理</param>
        public static Task RunAsync(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            Dispatcher? dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
            {
                action();
                return Task.CompletedTask;
            }

            return dispatcher.InvokeAsync(action).Task;
        }
    }
}
