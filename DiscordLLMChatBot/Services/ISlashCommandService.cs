using System.Globalization;
using DiscordBotLib.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// スラッシュコマンドとオートコンプリートを受け付け、権限を確かめてから各コマンドの処理に渡す（仕様 7.2・7.5）。
    /// </summary>
    public interface ISlashCommandService
    {
        /// <summary>
        /// 処理できるコマンドの名前（無効なものも含む。組み込み、プラグインの順）。「ツールとコマンド」画面の一覧に使う（仕様 7.5.3）。
        /// プラグインのものは、このアプリを起動してから一度でも起動したプラグインのもの（仕様 7.2.3）。
        /// </summary>
        IReadOnlyList<string> CommandNames { get; }

        /// <summary>
        /// <see cref="CommandNames"/> や登録するコマンドが変わりうるとき（プラグインが起動した・使えなくなったときなど）に発生する。
        /// プラグインを動かしているスレッドから発生することがある。
        /// </summary>
        event EventHandler? CommandsChanged;

        /// <summary>
        /// Discord に登録するコマンドの定義を返す。権限で無効になっているコマンドと、使えなくなったプラグインのコマンドは含めない（仕様 7.2.1・7.2.3）。
        /// </summary>
        /// <param name="culture">説明の言語</param>
        IReadOnlyList<SlashCommandDefinition> GetCommandDefinitions(CultureInfo culture);

        /// <summary>
        /// 受信したコマンドの処理を始める。すぐに戻り、処理はバックグラウンドで行う。Discord の受信イベントから直接呼んでよい。
        /// </summary>
        void Enqueue(ISlashCommandContext command);

        /// <summary>
        /// オートコンプリートの問い合わせの処理を始める。すぐに戻り、処理はバックグラウンドで行う。
        /// </summary>
        void EnqueueAutocomplete(IAutocompleteContext request);

        /// <summary>
        /// 実行中のコマンド・オートコンプリートの処理をすべて中断する（Discord には何も送らない）。
        /// 呼び出し後に受け付けたものは、通常どおり処理する。
        /// </summary>
        void CancelAll();

        /// <summary>
        /// 現時点で実行中の処理がすべて終わるまで待つ。
        /// </summary>
        Task WhenIdleAsync();
    }
}
