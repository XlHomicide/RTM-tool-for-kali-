using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class Ps4SaveCryptoTests
    {
        [Fact]
        public void EncryptThenDecrypt_RoundTripsExactly()
        {
            byte[] plain = new byte[64];
            new Random(42).NextBytes(plain);

            byte[] cipher = Ps4SaveCrypto.Encrypt(plain);
            byte[] roundTripped = Ps4SaveCrypto.Decrypt(cipher);

            Assert.Equal(plain, roundTripped);
        }

        [Fact]
        public void Encrypt_ProducesCipherTextDifferentFromPlaintext()
        {
            byte[] plain = new byte[32];
            new Random(7).NextBytes(plain);

            byte[] cipher = Ps4SaveCrypto.Encrypt(plain);

            Assert.NotEqual(plain, cipher);
            Assert.Equal(plain.Length, cipher.Length);
        }

        [Fact]
        public void Encrypt_IsDeterministic()
        {
            byte[] plain = new byte[32];
            new Random(99).NextBytes(plain);

            Assert.Equal(Ps4SaveCrypto.Encrypt(plain), Ps4SaveCrypto.Encrypt(plain));
        }
    }
}
