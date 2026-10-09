using System.Security.Cryptography;
using System.Text;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// Windows の DPAPI（<see cref="ProtectedData"/>、<see cref="DataProtectionScope.CurrentUser"/>）を用いた
    /// <see cref="ITokenProtector"/> の実装（仕様 3.5）。
    /// 暗号化したトークンは、暗号化したのと同じ Windows ユーザーでしか復号できない。
    /// </summary>
    public sealed class TokenProtector : ITokenProtector
    {
        /// <summary>
        /// 既定の追加エントロピー。同じユーザーの別アプリが DPAPI で暗号化したデータと区別するために使う。
        /// </summary>
        private static readonly byte[] DefaultEntropy = Encoding.UTF8.GetBytes("DiscordLLMChatBot.DiscordBotToken");

        private readonly byte[] _entropy;

        /// <summary>
        /// 既定の追加エントロピーで初期化する。
        /// </summary>
        public TokenProtector()
            : this(DefaultEntropy)
        {
        }

        /// <summary>
        /// 追加エントロピーを指定して初期化する（テスト用。エントロピーが異なると復号できないことの確認に使う）。
        /// </summary>
        /// <param name="entropy">追加エントロピー</param>
        internal TokenProtector(byte[] entropy)
        {
            _entropy = entropy;
        }

        /// <inheritdoc />
        public string Protect(string? token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return string.Empty;
            }

            byte[] encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(token), _entropy, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(encrypted);
        }

        /// <inheritdoc />
        public bool TryUnprotect(string? protectedToken, out string token)
        {
            token = string.Empty;
            if (string.IsNullOrEmpty(protectedToken))
            {
                return false;
            }

            try
            {
                byte[] decrypted = ProtectedData.Unprotect(Convert.FromBase64String(protectedToken), _entropy, DataProtectionScope.CurrentUser);
                token = Encoding.UTF8.GetString(decrypted);
                return true;
            }
            catch (FormatException)
            {
                // Base64 として不正（設定ファイルを手で書き換えた場合など）
                return false;
            }
            catch (CryptographicException)
            {
                // 別の Windows ユーザー・別の PC で暗号化された、またはデータが壊れている
                return false;
            }
        }
    }
}
