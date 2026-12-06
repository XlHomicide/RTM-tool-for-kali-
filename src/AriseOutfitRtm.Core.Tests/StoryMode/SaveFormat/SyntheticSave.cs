using System.Buffers.Binary;
using AriseOutfitRtm.Core.StoryMode.SaveFormat;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    /// <summary>
    /// Builds a small, structurally valid, entirely synthetic GTA V PS4 save for tests. This is
    /// NOT a real save and is not claimed to be one: it exists only to exercise this project's own
    /// parser/crypto code (BlockContainer, StatStore, Ps4SgtaFile, Ps4SaveCrypto) against data whose
    /// correct contents are known in advance. End-to-end testing against a genuine PS4 Story Mode
    /// save still needs to happen separately, with a real file.
    /// </summary>
    internal static class SyntheticSave
    {
        /// <summary>Int32 stat names that must resolve for the money/stats editors this round implements.</summary>
        public static readonly string[] RequiredInt32Stats =
        [
            "SP0_TOTAL_CASH", "SP1_TOTAL_CASH", "SP2_TOTAL_CASH",
            "SP0_STAMINA", "SP1_STAMINA", "SP2_STAMINA",
            "SP0_SHOOTING_ABILITY", "SP1_SHOOTING_ABILITY", "SP2_SHOOTING_ABILITY",
        ];

        /// <summary>Builds a decrypted PSIN block containing Int32/Float/UInt64 stat tables StatStore can locate.</summary>
        public static byte[] BuildPsinBlock(IReadOnlyDictionary<string, int>? int32Overrides = null)
        {
            int32Overrides ??= new Dictionary<string, int>();

            List<string> int32Names = new(RequiredInt32Stats);
            for (int i = 0; i < 10; i++)
                int32Names.Add($"PADDING_INT_STAT_{i}");

            List<string> floatNames = new() { "TOTAL_PROGRESS_MADE" };
            for (int i = 0; i < 20; i++)
                floatNames.Add($"PADDING_FLOAT_STAT_{i}");

            List<string> uint64Names = new() { "SP0_TOTAL_PLAYING_TIME", "SP1_TOTAL_PLAYING_TIME", "SP2_TOTAL_PLAYING_TIME" };
            for (int i = 0; i < 15; i++)
                uint64Names.Add($"PADDING_U64_STAT_{i}");

            byte[] int32Table = BuildTable(int32Names, 8, (name, span) =>
                BinaryPrimitives.WriteInt32BigEndian(span, int32Overrides.TryGetValue(name, out int v) ? v : StableSeedInt(name)));

            byte[] floatTable = BuildTable(floatNames, 8, (name, span) =>
                BinaryPrimitives.WriteSingleBigEndian(span, name == "TOTAL_PROGRESS_MADE" ? 42.5f : StableSeedInt(name) % 100));

            byte[] uint64Table = BuildTable(uint64Names, 12, (name, span) =>
                BinaryPrimitives.WriteUInt64BigEndian(span, (ulong)(uint)StableSeedInt(name) * 1000UL));

            // A little non-matching padding between tables so the anchor-growing scan in StatStore
            // can't accidentally bleed from one table into the next.
            byte[] gap = new byte[16];
            return [.. int32Table, .. gap, .. floatTable, .. gap, .. uint64Table];
        }

        private static int StableSeedInt(string name) => (int)(GtaHash.Joaat(name) & 0x7FFFFFF);

        private static byte[] BuildTable(List<string> names, int stride, Action<string, byte[]> writeValue)
        {
            var sorted = names
                .Select(n => (Name: n, Hash: GtaHash.Joaat(n)))
                .OrderBy(e => e.Hash)
                .ToList();

            byte[] table = new byte[sorted.Count * stride];
            for (int i = 0; i < sorted.Count; i++)
            {
                Span<byte> entry = table.AsSpan(i * stride, stride);
                BinaryPrimitives.WriteUInt32BigEndian(entry, sorted[i].Hash);
                byte[] valueBuf = new byte[stride - 4];
                writeValue(sorted[i].Name, valueBuf);
                valueBuf.CopyTo(entry[4..]);
            }
            return table;
        }

        /// <summary>Wraps a PSIN payload in a minimal block container: PSIN, then CHKS with a correct checksum.</summary>
        public static byte[] BuildDecryptedBody(byte[] psinData)
        {
            byte[] psinBlock = WrapBlock("PSIN", psinData);
            byte[] chksPlaceholder = WrapBlock("CHKS", new byte[8]); // length + hash, filled in by BlockContainer.Build()
            byte[] body = [.. psinBlock, .. chksPlaceholder];

            BlockContainer container = BlockContainer.Parse(body);
            return container.Build();
        }

        private static byte[] WrapBlock(string id, byte[] data)
        {
            byte[] block = new byte[8 + data.Length];
            System.Text.Encoding.ASCII.GetBytes(id, block.AsSpan(0, 4));
            BinaryPrimitives.WriteInt32BigEndian(block.AsSpan(4), block.Length);
            data.CopyTo(block, 8);
            return block;
        }

        /// <summary>Builds a full, encrypted, on-disk PS4 save file (header + encrypted body).</summary>
        public static byte[] BuildPs4SaveFile(string title = "TEST_SAVE", IReadOnlyDictionary<string, int>? int32Overrides = null)
        {
            byte[] psin = BuildPsinBlock(int32Overrides);
            byte[] decryptedBody = BuildDecryptedBody(psin);

            Ps4SgtaFile sgta = new()
            {
                Version = 1,
                Title = title,
                Reserved = new byte[Ps4SgtaFile.ReservedBytes],
                EncryptedBody = Ps4SaveCrypto.Encrypt(decryptedBody),
            };
            return sgta.Write();
        }
    }
}
