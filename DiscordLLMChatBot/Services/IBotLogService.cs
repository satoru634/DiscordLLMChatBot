using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// ボットのログを日付ごとの JSON Lines ファイルに記録・読み込みするサービス（仕様 4 章）。
    /// </summary>
    public interface IBotLogService
    {
        /// <summary>
        /// ログを 1 件記録したときに発生する（ログ画面への自動追加用。仕様 4.4）。
        /// 記録したスレッドから発生するため、UI を更新する場合は UI スレッドに戻すこと。
        /// </summary>
        event EventHandler<BotLogEntry>? EntryWritten;

        /// <summary>
        /// 現在時刻でログを 1 件記録し、その日付のファイルの末尾に追記する。
        /// 複数のスレッドから同時に呼んでも、1 件ずつ順番に書き込む。
        /// </summary>
        /// <param name="kind">種別</param>
        /// <param name="message">本文</param>
        /// <param name="location">場所</param>
        /// <param name="author">発言者の表示名</param>
        /// <param name="model">使用したモデル名</param>
        /// <param name="errorDetail">エラーの詳細（<see cref="BotLogService.FormatException"/> の結果など）</param>
        /// <param name="tool">ツールの実行の情報（種別がツールのとき。仕様 7.7）</param>
        /// <returns>記録したログ</returns>
        /// <exception cref="System.IO.IOException">ファイルへの書き込みに失敗した場合</exception>
        Task<BotLogEntry> WriteAsync(
            BotLogKind kind, string message,
            string? location = null, string? author = null, string? model = null, string? errorDetail = null,
            BotLogToolInfo? tool = null);

        /// <summary>
        /// ログファイルがある日付の一覧を、新しい順に返す。
        /// </summary>
        IReadOnlyList<DateOnly> GetAvailableDates();

        /// <summary>
        /// 指定した日付のログを、記録した順（古い順）に読み込む。
        /// ファイルがない場合は空のリストを返し、JSON として解釈できない行は読み飛ばす。
        /// </summary>
        /// <param name="date">日付</param>
        /// <param name="cancellationToken">キャンセルトークン</param>
        Task<IReadOnlyList<BotLogEntry>> ReadAsync(DateOnly date, CancellationToken cancellationToken = default);

        /// <summary>
        /// 保持日数を過ぎたログファイルを削除する（仕様 4.3）。
        /// </summary>
        /// <param name="retentionDays">保持日数（1〜365）</param>
        /// <returns>削除したファイルの数</returns>
        /// <exception cref="ArgumentOutOfRangeException">保持日数が範囲外の場合</exception>
        int DeleteExpiredLogs(int retentionDays);
    }
}
