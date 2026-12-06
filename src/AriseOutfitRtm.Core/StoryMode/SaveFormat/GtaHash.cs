using System;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    /// <summary>
    /// Jenkins one-at-a-time hash variants used by GTA V's save format.
    /// Adapted from nikankad/GtaVEditor's Format/GtaHash.cs (Apache-2.0) - see
    /// THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt. Cross-checked against
    /// bucanero/save-decrypters' gta5-decrypter/main.c (GPL-3.0) jenkins_one_at_a_time_hash,
    /// which uses the same seed and sign-extension rule for the CHKS checksum.
    /// </summary>
    public static class GtaHash
    {
        /// <summary>Seed of the CHKS save checksum.</summary>
        public const uint ChecksumSeed = 0x3FAC7125;

        /// <summary>
        /// Save checksum stored in the CHKS block. Bytes are sign-extended before being
        /// added, which differs from the plain JOAAT for bytes >= 0x80.
        /// </summary>
        public static uint Checksum(ReadOnlySpan<byte> data) => Checksum(data, ChecksumSeed);

        /// <summary>
        /// Same sign-extended hash as <see cref="Checksum(ReadOnlySpan{byte})"/>, with a caller-supplied
        /// seed. bucanero/save-decrypters' gta5-decrypter reuses this one hash routine for both the CHKS
        /// checksum (seed 0x3FAC7125) and the PS4 title checksum at offset 0x104 (seed derived from the
        /// file's version field) - see Ps4SgtaFile.
        /// </summary>
        public static uint Checksum(ReadOnlySpan<byte> data, uint seed)
        {
            uint h = seed;
            foreach (byte b in data)
            {
                h += (uint)(sbyte)b;
                h += h << 10;
                h ^= h >> 6;
            }
            h += h << 3;
            h ^= h >> 11;
            h += h << 15;
            return h;
        }

        /// <summary>Standard JOAAT over unsigned bytes, seed 0.</summary>
        public static uint Joaat(ReadOnlySpan<byte> data)
        {
            uint h = 0;
            foreach (byte b in data)
            {
                h += b;
                h += h << 10;
                h ^= h >> 6;
            }
            h += h << 3;
            h ^= h >> 11;
            h += h << 15;
            return h;
        }

        /// <summary>Game-style name hash (stats, models): JOAAT of the lower-cased ASCII name.</summary>
        public static uint Joaat(string name) => Joaat(System.Text.Encoding.ASCII.GetBytes(name.ToLowerInvariant()));

        /// <summary>JOAAT of the exact-case ASCII name (used for PSO script variable names).</summary>
        public static uint JoaatExactCase(string name) => Joaat(System.Text.Encoding.ASCII.GetBytes(name));
    }
}
