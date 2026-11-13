namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// ログ 1 件（仕様 4.1）。JSON Lines の 1 行として保存する。
    /// </summary>
    /// <param name="Timestamp">日時（ローカル時刻、タイムゾーンのオフセット付き）</param>
    /// <param name="Kind">種別</param>
    /// <param name="Message">本文（発言・応答の本文、またはシステムメッセージ）</param>
    /// <param name="Location">場所（<c>サーバー名#チャンネル名</c> または <c>DM</c>。該当しない場合は null）</param>
    /// <param name="Author">発言者の表示名（受信のとき）</param>
    /// <param name="Model">使用したモデル名（応答のとき）</param>
    /// <param name="ErrorDetail">例外の種類とメッセージ（エラーのとき、ツールの実行に失敗したとき）</param>
    /// <param name="Tool">ツールの実行の情報（ツールのとき。仕様 7.7）</param>
    public sealed record BotLogEntry(
        DateTimeOffset Timestamp,
        BotLogKind Kind,
        string Message,
        string? Location = null,
        string? Author = null,
        string? Model = null,
        string? ErrorDetail = null,
        BotLogToolInfo? Tool = null);
}
