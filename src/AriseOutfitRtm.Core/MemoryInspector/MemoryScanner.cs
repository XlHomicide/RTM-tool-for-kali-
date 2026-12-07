using System;
using System.Collections.Generic;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    public sealed class MemoryScanHit
    {
        public ulong Address { get; init; }
        public decimal Value { get; init; }
    }

    public sealed class MemoryDiffHit
    {
        public ulong Address { get; init; }
        public decimal OldValue { get; init; }
        public decimal NewValue { get; init; }
    }

    public enum SnapshotCompareMode
    {
        /// <summary>Value differs between the two snapshots.</summary>
        Changed,
        /// <summary>Value is identical between the two snapshots.</summary>
        Unchanged,
        /// <summary>Value is numerically greater in the second snapshot.</summary>
        Increased,
        /// <summary>Value is numerically smaller in the second snapshot.</summary>
        Decreased,
        /// <summary>Value in the second snapshot equals a given target.</summary>
        EqualsTarget,
    }

    /// <summary>
    /// Client-side, Cheat-Engine-style value search and snapshot comparison over bytes
    /// already read from the console via the existing, verified ReadMemory path. This
    /// finds candidate addresses only - it never asserts that a candidate is a real GTA V
    /// variable, let alone which one. Every method here is pure byte/number logic with no
    /// console dependency, so it is fully covered by automated tests.
    /// </summary>
    public static class MemoryScanner
    {
        /// <summary>
        /// Finds every address in <paramref name="snapshot"/> whose bytes, decoded as
        /// <paramref name="type"/>, equal <paramref name="target"/>. Scans at
        /// <paramref name="alignment"/>-byte steps (default: the type's own size, since
        /// game variables are normally naturally aligned) to avoid a flood of
        /// overlapping, spurious matches from unaligned offsets.
        /// </summary>
        public static List<MemoryScanHit> FindValue(MemorySnapshot snapshot, MemoryValueType type, decimal target, int? alignment = null)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));

            int size = MemoryValueCodec.SizeOf(type);
            int step = alignment ?? size;
            if (step <= 0)
                throw new ArgumentOutOfRangeException(nameof(alignment), "Alignment must be positive.");

            List<MemoryScanHit> hits = new();
            byte[] data = snapshot.Data;
            for (int offset = 0; offset + size <= data.Length; offset += step)
            {
                if (MemoryValueCodec.TryRead(data, offset, type, out decimal value) &&
                    MemoryValueCodec.ValuesEqual(value, target, type))
                {
                    hits.Add(new MemoryScanHit { Address = snapshot.BaseAddress + (ulong)offset, Value = value });
                }
            }
            return hits;
        }

        /// <summary>
        /// Compares two snapshots of the *same* address range, decoded as
        /// <paramref name="type"/>, and returns every address matching
        /// <paramref name="mode"/>. This is the narrowing step of a manual
        /// "change something in-game, take another snapshot, see what moved"
        /// investigation - exactly like a Cheat Engine "next scan".
        /// </summary>
        public static List<MemoryDiffHit> CompareSnapshots(
            MemorySnapshot before,
            MemorySnapshot after,
            MemoryValueType type,
            SnapshotCompareMode mode,
            decimal? target = null,
            int? alignment = null)
        {
            if (before == null)
                throw new ArgumentNullException(nameof(before));
            if (after == null)
                throw new ArgumentNullException(nameof(after));
            if (!before.CoversSameRangeAs(after))
                throw new ArgumentException("Snapshots must cover the same base address and length to be compared.");
            if (mode == SnapshotCompareMode.EqualsTarget && target == null)
                throw new ArgumentException("A target value is required for EqualsTarget comparisons.", nameof(target));

            int size = MemoryValueCodec.SizeOf(type);
            int step = alignment ?? size;
            if (step <= 0)
                throw new ArgumentOutOfRangeException(nameof(alignment), "Alignment must be positive.");

            List<MemoryDiffHit> hits = new();
            for (int offset = 0; offset + size <= before.Data.Length; offset += step)
            {
                if (!MemoryValueCodec.TryRead(before.Data, offset, type, out decimal oldValue))
                    continue;
                if (!MemoryValueCodec.TryRead(after.Data, offset, type, out decimal newValue))
                    continue;

                bool matches = mode switch
                {
                    SnapshotCompareMode.Changed => !MemoryValueCodec.ValuesEqual(oldValue, newValue, type),
                    SnapshotCompareMode.Unchanged => MemoryValueCodec.ValuesEqual(oldValue, newValue, type),
                    SnapshotCompareMode.Increased => newValue > oldValue,
                    SnapshotCompareMode.Decreased => newValue < oldValue,
                    SnapshotCompareMode.EqualsTarget => MemoryValueCodec.ValuesEqual(newValue, target!.Value, type),
                    _ => false,
                };

                if (matches)
                    hits.Add(new MemoryDiffHit { Address = before.BaseAddress + (ulong)offset, OldValue = oldValue, NewValue = newValue });
            }
            return hits;
        }
    }
}
