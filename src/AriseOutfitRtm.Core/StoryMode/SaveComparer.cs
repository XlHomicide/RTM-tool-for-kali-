using System;
using System.IO;

namespace AriseOutfitRtm.Core.StoryMode
{
    public sealed class SaveComparisonResult
    {
        public bool Identical { get; init; }
        public long SizeA { get; init; }
        public long SizeB { get; init; }
        /// <summary>Byte offset of the first mismatch, or null if identical (as far as compared) or sizes differ before any byte was compared.</summary>
        public long? FirstDifferingOffset { get; init; }
        public string Summary { get; init; } = string.Empty;
    }

    /// <summary>
    /// Honest, byte-level comparison of two save files - it reports where two files
    /// first diverge, not what that difference "means", because no verified GTA V
    /// save-content layout exists to interpret it against.
    /// </summary>
    public static class SaveComparer
    {
        private const int BufferSize = 64 * 1024;

        public static SaveComparisonResult Compare(string pathA, string pathB)
        {
            using FileStream streamA = File.OpenRead(pathA);
            using FileStream streamB = File.OpenRead(pathB);

            long sizeA = streamA.Length;
            long sizeB = streamB.Length;

            byte[] bufferA = new byte[BufferSize];
            byte[] bufferB = new byte[BufferSize];
            long offset = 0;
            long compareLength = Math.Min(sizeA, sizeB);

            while (offset < compareLength)
            {
                int toRead = (int)Math.Min(BufferSize, compareLength - offset);
                int readA = streamA.Read(bufferA, 0, toRead);
                int readB = streamB.Read(bufferB, 0, toRead);
                int readLength = Math.Min(readA, readB);

                for (int i = 0; i < readLength; i++)
                {
                    if (bufferA[i] != bufferB[i])
                    {
                        return BuildResult(sizeA, sizeB, offset + i);
                    }
                }

                offset += readLength;
                if (readLength == 0)
                    break;
            }

            if (sizeA != sizeB)
                return BuildResult(sizeA, sizeB, compareLength);

            return new SaveComparisonResult
            {
                Identical = true,
                SizeA = sizeA,
                SizeB = sizeB,
                FirstDifferingOffset = null,
                Summary = $"Identical - both files are {sizeA:N0} bytes.",
            };
        }

        private static SaveComparisonResult BuildResult(long sizeA, long sizeB, long firstDiff)
        {
            string summary = sizeA == sizeB
                ? $"Differ - same size ({sizeA:N0} bytes), first difference at byte offset {firstDiff:N0}."
                : $"Differ - sizes differ ({sizeA:N0} vs {sizeB:N0} bytes); first difference at byte offset {firstDiff:N0}.";

            return new SaveComparisonResult
            {
                Identical = false,
                SizeA = sizeA,
                SizeB = sizeB,
                FirstDifferingOffset = firstDiff,
                Summary = summary,
            };
        }
    }
}
