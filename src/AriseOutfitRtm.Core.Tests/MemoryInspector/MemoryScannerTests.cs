using System;
using System.Linq;
using AriseOutfitRtm.Core.MemoryInspector;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.MemoryInspector
{
    public class MemoryScannerTests
    {
        private static MemorySnapshot BuildInt32Snapshot(ulong baseAddress, params int[] values)
        {
            byte[] data = new byte[values.Length * 4];
            for (int i = 0; i < values.Length; i++)
                BitConverter.GetBytes(values[i]).CopyTo(data, i * 4);
            return new MemorySnapshot("test", baseAddress, data);
        }

        [Fact]
        public void FindValue_FindsExactMatchAtCorrectAlignedAddress()
        {
            MemorySnapshot snapshot = BuildInt32Snapshot(0x1000, 1, 2, 500, 4);

            var hits = MemoryScanner.FindValue(snapshot, MemoryValueType.Int32, 500);

            Assert.Single(hits);
            Assert.Equal((ulong)(0x1000 + 2 * 4), hits[0].Address);
            Assert.Equal(500m, hits[0].Value);
        }

        [Fact]
        public void FindValue_FindsMultipleMatches()
        {
            MemorySnapshot snapshot = BuildInt32Snapshot(0x2000, 7, 7, 1, 7);

            var hits = MemoryScanner.FindValue(snapshot, MemoryValueType.Int32, 7);

            Assert.Equal(3, hits.Count);
        }

        [Fact]
        public void FindValue_DefaultAlignment_SkipsUnalignedFalsePositives()
        {
            // Bytes 0x00000001 0x00000000 interpreted unaligned (offset 1..4) would
            // also decode to some int32, but default (4-byte) alignment must not
            // report that overlapping, almost-certainly-spurious match.
            byte[] data = { 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
            MemorySnapshot snapshot = new("test", 0x3000, data);

            var hits = MemoryScanner.FindValue(snapshot, MemoryValueType.Int32, 1);

            Assert.Single(hits);
            Assert.Equal((ulong)0x3000, hits[0].Address);
        }

        [Fact]
        public void FindValue_ReturnsEmpty_WhenNoMatch()
        {
            MemorySnapshot snapshot = BuildInt32Snapshot(0x1000, 1, 2, 3);
            Assert.Empty(MemoryScanner.FindValue(snapshot, MemoryValueType.Int32, 999));
        }

        [Fact]
        public void CompareSnapshots_Increased_FindsOnlyTheIncreasedAddress()
        {
            MemorySnapshot before = BuildInt32Snapshot(0x5000, 100, 100, 100);
            MemorySnapshot after = BuildInt32Snapshot(0x5000, 100, 250, 100);

            var hits = MemoryScanner.CompareSnapshots(before, after, MemoryValueType.Int32, SnapshotCompareMode.Increased);

            Assert.Single(hits);
            Assert.Equal((ulong)(0x5000 + 4), hits[0].Address);
            Assert.Equal(100m, hits[0].OldValue);
            Assert.Equal(250m, hits[0].NewValue);
        }

        [Fact]
        public void CompareSnapshots_Decreased_FindsOnlyTheDecreasedAddress()
        {
            MemorySnapshot before = BuildInt32Snapshot(0x5000, 100, 100, 100);
            MemorySnapshot after = BuildInt32Snapshot(0x5000, 100, 100, 10);

            var hits = MemoryScanner.CompareSnapshots(before, after, MemoryValueType.Int32, SnapshotCompareMode.Decreased);

            Assert.Single(hits);
            Assert.Equal((ulong)(0x5000 + 8), hits[0].Address);
        }

        [Fact]
        public void CompareSnapshots_Changed_IgnoresUnchangedAddresses()
        {
            MemorySnapshot before = BuildInt32Snapshot(0x6000, 1, 2, 3);
            MemorySnapshot after = BuildInt32Snapshot(0x6000, 1, 99, 3);

            var hits = MemoryScanner.CompareSnapshots(before, after, MemoryValueType.Int32, SnapshotCompareMode.Changed);

            Assert.Single(hits);
            Assert.Equal(2m, hits[0].OldValue);
            Assert.Equal(99m, hits[0].NewValue);
        }

        [Fact]
        public void CompareSnapshots_Unchanged_ReturnsOnlyStableAddresses()
        {
            MemorySnapshot before = BuildInt32Snapshot(0x6000, 1, 2, 3);
            MemorySnapshot after = BuildInt32Snapshot(0x6000, 1, 99, 3);

            var hits = MemoryScanner.CompareSnapshots(before, after, MemoryValueType.Int32, SnapshotCompareMode.Unchanged);

            Assert.Equal(2, hits.Count);
            Assert.DoesNotContain(hits, h => h.OldValue == 2m);
        }

        [Fact]
        public void CompareSnapshots_EqualsTarget_FiltersToGivenValue()
        {
            MemorySnapshot before = BuildInt32Snapshot(0x7000, 5, 5, 5);
            MemorySnapshot after = BuildInt32Snapshot(0x7000, 5, 777, 5);

            var hits = MemoryScanner.CompareSnapshots(before, after, MemoryValueType.Int32, SnapshotCompareMode.EqualsTarget, target: 777m);

            Assert.Single(hits);
            Assert.Equal(777m, hits[0].NewValue);
        }

        [Fact]
        public void CompareSnapshots_EqualsTarget_WithoutTarget_Throws()
        {
            MemorySnapshot before = BuildInt32Snapshot(0x7000, 5);
            MemorySnapshot after = BuildInt32Snapshot(0x7000, 5);

            Assert.Throws<ArgumentException>(() =>
                MemoryScanner.CompareSnapshots(before, after, MemoryValueType.Int32, SnapshotCompareMode.EqualsTarget));
        }

        [Fact]
        public void CompareSnapshots_MismatchedAddress_Throws()
        {
            MemorySnapshot before = BuildInt32Snapshot(0x1000, 1);
            MemorySnapshot after = BuildInt32Snapshot(0x2000, 1);

            Assert.Throws<ArgumentException>(() =>
                MemoryScanner.CompareSnapshots(before, after, MemoryValueType.Int32, SnapshotCompareMode.Changed));
        }

        [Fact]
        public void CompareSnapshots_MismatchedLength_Throws()
        {
            MemorySnapshot before = BuildInt32Snapshot(0x1000, 1, 2);
            MemorySnapshot after = BuildInt32Snapshot(0x1000, 1);

            Assert.Throws<ArgumentException>(() =>
                MemoryScanner.CompareSnapshots(before, after, MemoryValueType.Int32, SnapshotCompareMode.Changed));
        }

        [Fact]
        public void CompareSnapshots_DoesNotAssumeWhichAddressIsCorrect_JustReportsCandidates()
        {
            // Two addresses both "increased" - the scanner must report both as
            // candidates, with no further judgment about which (if any) is real.
            MemorySnapshot before = BuildInt32Snapshot(0x8000, 1, 1, 1);
            MemorySnapshot after = BuildInt32Snapshot(0x8000, 2, 1, 2);

            var hits = MemoryScanner.CompareSnapshots(before, after, MemoryValueType.Int32, SnapshotCompareMode.Increased);

            Assert.Equal(2, hits.Count);
        }
    }
}
