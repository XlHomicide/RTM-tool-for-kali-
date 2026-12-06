using System;
using System.Security.Cryptography;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    /// <summary>
    /// Body encryption of GTA V PS3/PS4 Story Mode saves: AES-256, ECB, no padding
    /// (the body length is already a multiple of 16 bytes). The key below is read
    /// verbatim from the public, GPL-3.0-licensed "GTAV_PS3_KEY" constant in
    /// bucanero/save-decrypters' gta5-decrypter/main.c - (c) 2021 Bucanero,
    /// https://github.com/bucanero/save-decrypters/tree/master/gta5-decrypter -
    /// see THIRD_PARTY_LICENSES/gta5-decrypter_GPL-3.0.txt and NOTICE-StoryMode-SaveFormat.txt.
    /// That source uses the same key for both PS3 and PS4 saves (only the outer
    /// header differs - see <see cref="Ps4SgtaFile"/>). Nothing about the key or
    /// algorithm here was invented: it is a direct, attributed port.
    /// </summary>
    public static class Ps4SaveCrypto
    {
        public const int KeyLength = 32;

        private static readonly byte[] GtaVPs3Ps4Key =
        [
            0x16, 0x85, 0xFF, 0xA3, 0x8D, 0x01, 0x0F, 0x0D, 0xFE, 0x66, 0x1C, 0xF9, 0xB5, 0x57, 0x2C, 0x50,
            0x0D, 0x80, 0x26, 0x48, 0xDB, 0x37, 0xB9, 0xED, 0x0F, 0x48, 0xC5, 0x73, 0x42, 0xC0, 0x22, 0xF5,
        ];

        public static byte[] Decrypt(ReadOnlySpan<byte> cipher)
        {
            using Aes aes = Create();
            return aes.DecryptEcb(cipher, PaddingMode.None);
        }

        public static byte[] Encrypt(ReadOnlySpan<byte> plain)
        {
            using Aes aes = Create();
            return aes.EncryptEcb(plain, PaddingMode.Zeros);
        }

        private static Aes Create()
        {
            Aes aes = Aes.Create();
            aes.Key = GtaVPs3Ps4Key;
            return aes;
        }
    }
}
