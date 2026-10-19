using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// ツールとコマンドの権限の読み書きと判定（仕様 7.5）。
    /// 応答の処理（スレッドプール）と設定画面（UI スレッド）から同時に呼んでよい。
    /// </summary>
    public interface IPermissionService
    {
        /// <summary>
        /// 権限を返す。保存していないものは既定値（<see cref="BuiltInPermissions.GetDefault"/>）を返す。
        /// 返した値を変更しても設定には反映されない（反映するには <see cref="SetPermission"/> を呼ぶ）。
        /// </summary>
        FeaturePermission GetPermission(FeatureKind kind, string name);

        /// <summary>保存した権限があるかどうか（false の場合は既定値を使っている）。</summary>
        bool HasCustomPermission(FeatureKind kind, string name);

        /// <summary>権限を保存する（設定ファイルにもすぐに保存する）。</summary>
        void SetPermission(FeatureKind kind, string name, FeaturePermission permission);

        /// <summary>保存した権限を消して、既定値に戻す（設定ファイルにもすぐに保存する）。</summary>
        void ResetPermission(FeatureKind kind, string name);

        /// <summary>指定した場所・人が、ツール・コマンドを使えるかどうかを返す（仕様 7.5.2）。</summary>
        bool IsAllowed(FeatureKind kind, string name, PermissionContext context);

        /// <summary>権限が変更されたときに発生する（変更したスレッドから発生する）。</summary>
        event EventHandler<PermissionChangedEventArgs>? PermissionChanged;
    }

    /// <summary>
    /// 権限の変更を表すイベント引数。
    /// </summary>
    /// <param name="Kind">ツールかコマンドか</param>
    /// <param name="Name">ツール名・コマンド名</param>
    public sealed record PermissionChangedEventArgs(FeatureKind Kind, string Name);
}
