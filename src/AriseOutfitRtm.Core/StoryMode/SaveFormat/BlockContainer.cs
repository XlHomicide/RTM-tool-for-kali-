using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    /// <summary>
    /// One tagged chunk of the decrypted save body: 4-byte ASCII id, big-endian size
    /// (includes the 8-byte header), data. Adapted from nikankad/GtaVEditor's
    /// Format/BlockContainer.cs (Apache-2.0) - see
    /// THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt. The "CHKS block ends the
    /// sequence" structure and checksum placement are independently confirmed by
    /// bucanero/save-decrypters' gta5-decrypter/main.c (GPL-3.0) CHKS_HEADER search logic.
    /// </summary>
    public sealed class SaveBlock
    {
        public const int HeaderSize = 8;

        public SaveBlock(string id, byte[] data)
        {
            Id = id;
            Data = data;
        }

        public string Id { get; }
        public byte[] Data { get; set; }
        public int TotalSize => HeaderSize + Data.Length;

        public override string ToString() => $"{Id} ({TotalSize:N0} bytes)";
    }

    /// <summary>
    /// The decrypted save body: a sequence of blocks ending with a "CHKS" block that
    /// holds the body length and checksum.
    /// </summary>
    public sealed class BlockContainer
    {
        public const string ChecksumId = "CHKS";

        public List<SaveBlock> Blocks { get; }

        /// <summary>Bytes after the last block (AES zero padding); kept so unedited saves round-trip exactly.</summary>
        public byte[] Trailer { get; }

        private readonly int originalLength;

        private BlockContainer(List<SaveBlock> blocks, byte[] trailer)
        {
            Blocks = blocks;
            Trailer = trailer;
            originalLength = blocks.Sum(b => b.TotalSize);
        }

        public SaveBlock Checksum => Blocks.FirstOrDefault(b => b.Id == ChecksumId)
            ?? throw new SaveFormatException("Save has no CHKS block.");

        public static BlockContainer Parse(byte[] body)
        {
            List<SaveBlock> blocks = new();
            int pos = 0;
            while (pos + SaveBlock.HeaderSize <= body.Length)
            {
                string id = Encoding.ASCII.GetString(body, pos, 4);
                int size = BinaryPrimitives.ReadInt32BigEndian(body.AsSpan(pos + 4));
                if (!IsPrintableId(id) || size < SaveBlock.HeaderSize || size > body.Length - pos)
                    throw new SaveFormatException(
                        $"Invalid block at 0x{pos:X} (id '{Sanitize(id)}', size {size}). Wrong key or not a GTA V save?");
                blocks.Add(new SaveBlock(id, body[(pos + SaveBlock.HeaderSize)..(pos + size)]));
                pos += size;
                if (id == ChecksumId)
                    break;
            }
            if (blocks.Count == 0 || blocks[^1].Id != ChecksumId)
                throw new SaveFormatException("Save body ended without a CHKS block.");
            if (blocks[^1].Data.Length < 8)
                throw new SaveFormatException("CHKS block is too short.");
            return new BlockContainer(blocks, body[pos..]);
        }

        /// <summary>Serialises all blocks exactly as stored (no trailer).</summary>
        public byte[] Serialize()
        {
            byte[] output = new byte[Blocks.Sum(b => b.TotalSize)];
            int pos = 0;
            foreach (SaveBlock b in Blocks)
            {
                Encoding.ASCII.GetBytes(b.Id, output.AsSpan(pos, 4));
                BinaryPrimitives.WriteInt32BigEndian(output.AsSpan(pos + 4), b.TotalSize);
                b.Data.CopyTo(output, pos + SaveBlock.HeaderSize);
                pos += b.TotalSize;
            }
            return output;
        }

        /// <summary>Length and hash as the game computes them: over all blocks with CHKS data[0..8] zeroed.</summary>
        public (int Length, uint Hash) ComputeChecksum()
        {
            SaveBlock chks = Checksum;
            if (chks.Data.Length < 8)
                throw new SaveFormatException("CHKS block is too short.");
            byte[] saved = chks.Data[..8];
            Array.Clear(chks.Data, 0, 8);
            try
            {
                byte[] bytes = Serialize();
                return (bytes.Length, GtaHash.Checksum(bytes));
            }
            finally
            {
                saved.CopyTo(chks.Data, 0);
            }
        }

        public (int Length, uint Hash) StoredChecksum
        {
            get
            {
                byte[] d = Checksum.Data;
                if (d.Length < 8)
                    throw new SaveFormatException("CHKS block is too short.");
                return (BinaryPrimitives.ReadInt32BigEndian(d), BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(4)));
            }
        }

        public IntegrityReport Verify()
        {
            (int Length, uint Hash) stored = StoredChecksum;
            (int Length, uint Hash) actual = ComputeChecksum();
            if (stored.Length != actual.Length)
                return new IntegrityReport(false, $"Length mismatch: stored {stored.Length:N0}, actual {actual.Length:N0}.");
            if (stored.Hash != actual.Hash)
                return new IntegrityReport(false, $"Checksum mismatch: stored 0x{stored.Hash:X8}, actual 0x{actual.Hash:X8}.");
            return new IntegrityReport(true, $"Checksum OK (0x{actual.Hash:X8}, {actual.Length:N0} bytes).");
        }

        /// <summary>Recomputes CHKS and returns the body ready to encrypt.</summary>
        public byte[] Build()
        {
            (int length, uint hash) = ComputeChecksum();
            byte[] d = Checksum.Data;
            BinaryPrimitives.WriteInt32BigEndian(d, length);
            BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(4), hash);
            byte[] blocks = Serialize();
            return blocks.Length == originalLength ? [.. blocks, .. Trailer] : blocks;
        }

        private static bool IsPrintableId(string id) => id.All(c => c is >= ' ' and <= '~');

        private static string Sanitize(string id) => new(id.Select(c => c is >= ' ' and <= '~' ? c : '?').ToArray());
    }
}
