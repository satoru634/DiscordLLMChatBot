using System.Globalization;
using DiscordBotLib.Models;

namespace DiscordLLMChatBot.Services.Commands
{
    /// <summary>
    /// スラッシュコマンド 1 つの定義と処理（仕様 7.2）。
    /// 権限の確認・受信のログ・想定外のエラーへの応答は <see cref="SlashCommandService"/> が行うため、ここでは扱わない。
    /// </summary>
    public interface ISlashCommandHandler
    {
        /// <summary>コマンド名（権限の設定の名前にも使う）。</summary>
        string Name { get; }

        /// <summary>
        /// Discord に登録するコマンドの定義を返す。
        /// </summary>
        /// <param name="culture">説明の言語（登録する時点の GUI の表示言語）</param>
        SlashCommandDefinition GetDefinition(CultureInfo culture);

        /// <summary>
        /// コマンドを実行し、応答する。すぐに終わらない処理の前には、遅延応答（<see cref="ISlashCommandContext.DeferAsync"/>）を返すこと（仕様 7.2.4）。
        /// </summary>
        /// <param name="context">受信したコマンド</param>
        /// <param name="culture">応答の言語（GUI の表示言語）</param>
        /// <param name="cancellationToken">ボットの停止で取り消される</param>
        Task ExecuteAsync(ISlashCommandContext context, CultureInfo culture, CancellationToken cancellationToken);

        /// <summary>
        /// オートコンプリートの候補を返す。候補がない引数の場合は空の一覧を返す。
        /// </summary>
        /// <param name="context">オートコンプリートの問い合わせ</param>
        /// <param name="culture">候補の表示名の言語（GUI の表示言語）</param>
        /// <param name="cancellationToken">応答の期限（Discord の 3 秒の期限より短い）・ボットの停止で取り消される</param>
        Task<IReadOnlyList<AutocompleteChoice>> GetAutocompleteChoicesAsync(
            IAutocompleteContext context, CultureInfo culture, CancellationToken cancellationToken);
    }
}
