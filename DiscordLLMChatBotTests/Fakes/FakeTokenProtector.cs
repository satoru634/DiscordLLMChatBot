using DiscordLLMChatBot.Services;

namespace DiscordLLMChatBotTests.Fakes
{
    /// <summary>
    /// テスト用のトークン暗号化。DPAPI を使わず、先頭に "enc:" を付けるだけで暗号化したとみなす。
    /// "enc:" で始まらない値は「別のユーザー・別の PC で暗号化されて復号できない」値として扱う。
    /// </summary>
    public sealed class FakeTokenProtector : ITokenProtector
    {
        private const string Prefix = "enc:";

        public string Protect(string? token) => string.IsNullOrEmpty(token) ? string.Empty : Prefix + token;

        public bool TryUnprotect(string? protectedToken, out string token)
        {
            if (protectedToken != null && protectedToken.StartsWith(Prefix, StringComparison.Ordinal) && protectedToken.Length > Prefix.Length)
            {
                token = protectedToken[Prefix.Length..];
                return true;
            }

            token = string.Empty;
            return false;
        }
    }
}
