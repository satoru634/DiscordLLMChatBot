namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// Discord ボットトークンを、設定ファイルに保存できる形に暗号化・復号する（仕様 3.5）。
    /// </summary>
    public interface ITokenProtector
    {
        /// <summary>
        /// トークンを暗号化し、Base64 文字列で返す。空のトークン（未設定）は空文字列のまま返す。
        /// </summary>
        /// <param name="token">平文のトークン</param>
        /// <returns>暗号化したトークン（Base64）、またはトークンが空の場合は空文字列</returns>
        string Protect(string? token);

        /// <summary>
        /// <see cref="Protect"/> で暗号化したトークンを復号する。
        /// </summary>
        /// <param name="protectedToken">暗号化したトークン（Base64）</param>
        /// <param name="token">復号したトークン（失敗した場合は空文字列）</param>
        /// <returns>
        /// 復号できた場合は true。
        /// 暗号化したトークンが空（未設定）の場合、Base64 として不正な場合、別の Windows ユーザーや別の PC で暗号化されていて復号できない場合は false。
        /// </returns>
        bool TryUnprotect(string? protectedToken, out string token);
    }
}
