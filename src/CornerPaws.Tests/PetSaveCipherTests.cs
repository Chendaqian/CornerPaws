using CornerPaws.Core;
using Xunit;

namespace CornerPaws.Tests
{
    /// <summary>
    /// 验证旧版宠物存档加解密的兼容性
    /// </summary>
    public class EncryptDecryptTests
    {
        private const string PassPhrase = "test-passphrase";

        /// <summary>
        /// 加密后再解密应保持原文不变
        /// </summary>
        /// <param name="text">要往返的文本</param>
        [Theory]
        [InlineData("")]
        [InlineData("1,-1,4,-1")]
        [InlineData("宠物存档")]
        public void EncryptedTextRoundTripsWithoutChanges(string text)
        {
            string encrypted = EncryptDecrypt.EncryptText(text, PassPhrase);

            Assert.Equal(text, EncryptDecrypt.DecryptText(encrypted, PassPhrase));
        }

        /// <summary>
        /// 能解密旧版本生成的宠物存档
        /// </summary>
        [Fact]
        public void DecryptsLegacyPetSave()
        {
            const string legacySave = "czyD05hHzKxJTmszGeJxGzxjyjROMvPeX0p0EN5IfWnicHhUTp5aQXbj4znw0yWP6pgcxB7NHDc2Wd+ZRmUIM1ZaLn5mIMxAAOyZQ9QRu8SAQeMosZ4RCLAZRgvwOFKn";

            Assert.Equal("1,-1,4,-1", EncryptDecrypt.DecryptText(legacySave, PassPhrase));
        }
    }
}