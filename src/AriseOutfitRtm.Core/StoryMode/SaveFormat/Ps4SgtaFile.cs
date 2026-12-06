using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    /// <summary>
    /// Outer (unencrypted) header of a GTA V PS4 Story Mode save, and the encrypted body that
    /// follows it. This is this project's own code, but the header layout, the PS4-vs-PS3
    /// detection rule, the header length (0x114), and the title-checksum algorithm are all
    /// read directly from bucanero/save-decrypters' gta5-decrypter/main.c (GPL-3.0) - see
    /// THIRD_PARTY_LICENSES/gta5-decrypter_GPL-3.0.txt and NOTICE-StoryMode-SaveFormat.txt.
    /// <para/>
    /// This operates on the GTA5-level save blob only - the data the game itself encrypts and
    /// checksums. It assumes the PS4 system-level save-container wrapper (the per-console/account
    /// "keystone" layer Sony does not publish) has already been removed, e.g. by a tool such as
    /// Apollo Save Tool or Save Mounter running on your own jailbroken PS4. That outer layer is
    /// not handled here: nobody has published its key, and this project does not invent one.
    /// <code>
    /// 0x000  u32 BE      version (observed value: 1)
    /// 0x004  UTF-16LE    title, zero-padded (0x100 bytes)
    /// 0x104  u32 BE      title checksum (recomputed on save; see ComputeTitleChecksum)
    /// 0x108  12 bytes    reserved - meaning not confirmed for PS4 specifically; preserved as-is
    /// 0x114  ...         AES-256-ECB encrypted body (Ps4SaveCrypto), length a multiple of 16
    /// </code>
    /// </summary>
    public sealed class Ps4SgtaFile
    {
        public const int TitleOffset = 0x004;
        public const int TitleBytes = 0x100;
        public const int TitleChecksumOffset = 0x104;
        public const int ReservedOffset = 0x108;
        public const int ReservedBytes = 0x0C;
        public const int BodyOffset = 0x114;
        public const int MaxTitleChars = TitleBytes / 2 - 1;

        public const long MaxFileBytes = 64L * 1024 * 1024;

        public uint Version { get; set; } = 1;
        public string Title { get; set; } = "";
        public byte[] Reserved { get; set; } = new byte[ReservedBytes];
        public byte[] EncryptedBody { get; set; } = [];

        public static byte[] ReadAllBytesLimited(string path, long maxBytes = MaxFileBytes)
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            long length = stream.Length;
            if (length > maxBytes)
                throw new SaveFormatException($"'{Path.GetFileName(path)}' is too large to read.");
            byte[] bytes = new byte[(int)length];
            stream.ReadExactly(bytes);
            return bytes;
        }

        /// <summary>
        /// Matches gta5-decrypter's platform check: a PS4 save's first 3 header bytes are zero
        /// (the big-endian version field 00 00 00 01), unlike the PS3 layout it also supports
        /// (which this project does not implement).
        /// </summary>
        public static bool LooksLikePs4(byte[] file) =>
            file.Length >= BodyOffset + 16
            && (file.Length - BodyOffset) % 16 == 0
            && file[0] == 0 && file[1] == 0 && file[2] == 0;

        public static Ps4SgtaFile Read(byte[] file)
        {
            if (!LooksLikePs4(file))
                throw new SaveFormatException(
                    "This does not look like a decrypted GTA V PS4 save (expected a 00 00 00 01 header and a body length that is a multiple of 16 bytes).");

            string titleRaw = Encoding.Unicode.GetString(file, TitleOffset, TitleBytes);
            int nul = titleRaw.IndexOf('\0');
            return new Ps4SgtaFile
            {
                Version = BinaryPrimitives.ReadUInt32BigEndian(file),
                Title = nul >= 0 ? titleRaw[..nul] : titleRaw,
                Reserved = file[ReservedOffset..BodyOffset],
                EncryptedBody = file[BodyOffset..],
            };
        }

        public byte[] Write()
        {
            if (Title.Length > MaxTitleChars)
                throw new SaveFormatException($"Title is longer than {MaxTitleChars} characters.");
            if (Reserved.Length != ReservedBytes)
                throw new SaveFormatException($"Reserved header region must be exactly {ReservedBytes} bytes.");

            byte[] file = new byte[BodyOffset + EncryptedBody.Length];
            BinaryPrimitives.WriteUInt32BigEndian(file, Version);
            Encoding.Unicode.GetBytes(Title.PadRight(TitleBytes / 2, '\0'), file.AsSpan(TitleOffset, TitleBytes));
            uint titleChecksum = ComputeTitleChecksum(Version, file.AsSpan(TitleOffset, TitleBytes));
            BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(TitleChecksumOffset), titleChecksum);
            Reserved.CopyTo(file, ReservedOffset);
            EncryptedBody.CopyTo(file, BodyOffset);
            return file;
        }

        /// <summary>
        /// Ported from gta5-decrypter's PS4 "fix title checksum" step: hash the little-endian
        /// in-memory bytes of the version field (seed 0) to get a seed, then hash the 256-byte
        /// title block with that seed.
        /// </summary>
        public static uint ComputeTitleChecksum(uint version, ReadOnlySpan<byte> titleBytes256)
        {
            Span<byte> versionLe = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(versionLe, version);
            uint seed = GtaHash.Checksum(versionLe, 0);
            return GtaHash.Checksum(titleBytes256, seed);
        }

        /// <summary>Quick header sniff used for auto-detection (no key needed).</summary>
        public static bool LooksLikePs4(string path)
        {
            try
            {
                FileInfo info = new(path);
                if (!info.Exists || info.Length < BodyOffset + 16 || (info.Length - BodyOffset) % 16 != 0)
                    return false;
                Span<byte> head = stackalloc byte[3];
                using FileStream fs = info.OpenRead();
                fs.ReadExactly(head);
                return head[0] == 0 && head[1] == 0 && head[2] == 0;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
