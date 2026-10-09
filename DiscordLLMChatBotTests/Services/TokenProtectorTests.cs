using System.Text;
using DiscordLLMChatBot.Services;

namespace DiscordLLMChatBotTests.Services
{
    public class TokenProtectorTests
    {
        // 実在しないダミーのトークン（形式だけ Discord のボットトークンに似せたもの）
        private const string SampleToken = "MTIzNDU2Nzg5MDEyMzQ1Njc4.GabcDE.abcdefghijklmnopqrstuvwxyz0123456789AB";

        private readonly TokenProtector _protector = new TokenProtector();

        [Fact]
        public void Protect_ThenUnprotect_ReturnsOriginalToken()
        {
            string protectedToken = _protector.Protect(SampleToken);

            Assert.True(_protector.TryUnprotect(protectedToken, out string token));
            Assert.Equal(SampleToken, token);
        }

        [Fact]
        public void Protect_ReturnsBase64WithoutPlainToken()
        {
            string protectedToken = _protector.Protect(SampleToken);

            Assert.NotEqual(SampleToken, protectedToken);
            Assert.DoesNotContain(SampleToken, protectedToken);
            Assert.DoesNotContain("MTIzNDU2Nzg5", protectedToken);
            Convert.FromBase64String(protectedToken);
        }

        [Fact]
        public void Protect_SameToken_ProducesDifferentCiphertext()
        {
            // DPAPI は毎回ランダムな値を混ぜるため、同じトークンでも暗号文は毎回変わる
            Assert.NotEqual(_protector.Protect(SampleToken), _protector.Protect(SampleToken));
        }

        [Fact]
        public void Protect_NonAsciiToken_RoundTrips()
        {
            string protectedToken = _protector.Protect("トークン🔑");

            Assert.True(_protector.TryUnprotect(protectedToken, out string token));
            Assert.Equal("トークン🔑", token);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Protect_EmptyToken_ReturnsEmpty(string? token)
        {
            Assert.Equal(string.Empty, _protector.Protect(token));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void TryUnprotect_EmptyInput_ReturnsFalse(string? protectedToken)
        {
            Assert.False(_protector.TryUnprotect(protectedToken, out string token));
            Assert.Equal(string.Empty, token);
        }

        [Theory]
        [InlineData("これは Base64 ではない")]
        [InlineData("abc")]
        public void TryUnprotect_InvalidBase64_ReturnsFalse(string protectedToken)
        {
            Assert.False(_protector.TryUnprotect(protectedToken, out string token));
            Assert.Equal(string.Empty, token);
        }

        [Fact]
        public void TryUnprotect_PlainBase64NotEncryptedByDpapi_ReturnsFalse()
        {
            // 平文のトークンを Base64 にしただけの値（暗号化されていない）は復号できない
            string notEncrypted = Convert.ToBase64String(Encoding.UTF8.GetBytes(SampleToken));

            Assert.False(_protector.TryUnprotect(notEncrypted, out _));
        }

        [Fact]
        public void TryUnprotect_TamperedData_ReturnsFalse()
        {
            byte[] bytes = Convert.FromBase64String(_protector.Protect(SampleToken));
            bytes[^1] ^= 0xFF;

            Assert.False(_protector.TryUnprotect(Convert.ToBase64String(bytes), out string token));
            Assert.Equal(string.Empty, token);
        }

        [Fact]
        public void TryUnprotect_EncryptedWithDifferentEntropy_ReturnsFalse()
        {
            // 別のアプリ（エントロピーが異なる）で暗号化したデータは復号できない。
            // 別の Windows ユーザー・別の PC で暗号化した場合も同じく false になる（テスト環境では再現できないため、こちらで代替する）
            TokenProtector other = new TokenProtector(Encoding.UTF8.GetBytes("OtherApplication"));
            string protectedByOther = other.Protect(SampleToken);

            Assert.False(_protector.TryUnprotect(protectedByOther, out _));
            Assert.True(other.TryUnprotect(protectedByOther, out string token));
            Assert.Equal(SampleToken, token);
        }
    }
}
