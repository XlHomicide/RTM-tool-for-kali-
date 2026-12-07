using System.Collections.Generic;
using AriseOutfitRtm.Core.MemoryInspector;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.MemoryInspector
{
    public class MemoryReportExporterTests
    {
        [Fact]
        public void FormatScanReport_IncludesEveryHit()
        {
            List<MemoryScanHit> hits = new()
            {
                new MemoryScanHit { Address = 0x1000, Value = 500 },
                new MemoryScanHit { Address = 0x2000, Value = 750 },
            };

            string report = MemoryReportExporter.FormatScanReport(hits, MemoryValueType.Int32);

            Assert.Contains("0x1000", report);
            Assert.Contains("500", report);
            Assert.Contains("0x2000", report);
            Assert.Contains("Hits: 2", report);
        }

        [Fact]
        public void FormatDiffReport_ShowsOldAndNewValues()
        {
            List<MemoryDiffHit> hits = new()
            {
                new MemoryDiffHit { Address = 0x3000, OldValue = 100, NewValue = 200 },
            };

            string report = MemoryReportExporter.FormatDiffReport(hits, MemoryValueType.Int32, SnapshotCompareMode.Increased);

            Assert.Contains("100 -> 200", report);
            Assert.Contains("Mode: Increased", report);
        }

        [Fact]
        public void FilterDiffHits_EmptyFilter_ReturnsAllHits()
        {
            List<MemoryDiffHit> hits = new() { new MemoryDiffHit { Address = 0x1000, OldValue = 1, NewValue = 2 } };
            Assert.Single(MemoryReportExporter.FilterDiffHits(hits, null));
            Assert.Single(MemoryReportExporter.FilterDiffHits(hits, ""));
        }

        [Fact]
        public void FilterDiffHits_MatchesByAddressSubstring()
        {
            List<MemoryDiffHit> hits = new()
            {
                new MemoryDiffHit { Address = 0x1000, OldValue = 1, NewValue = 2 },
                new MemoryDiffHit { Address = 0x2000, OldValue = 1, NewValue = 2 },
            };

            List<MemoryDiffHit> filtered = MemoryReportExporter.FilterDiffHits(hits, "1000");

            Assert.Single(filtered);
            Assert.Equal(0x1000UL, filtered[0].Address);
        }

        [Fact]
        public void FilterDiffHits_MatchesByValue()
        {
            List<MemoryDiffHit> hits = new()
            {
                new MemoryDiffHit { Address = 0x1000, OldValue = 5, NewValue = 999 },
                new MemoryDiffHit { Address = 0x2000, OldValue = 5, NewValue = 10 },
            };

            List<MemoryDiffHit> filtered = MemoryReportExporter.FilterDiffHits(hits, "999");

            Assert.Single(filtered);
        }

        [Fact]
        public void FilterScanHits_MatchesByAddressOrValue()
        {
            List<MemoryScanHit> hits = new()
            {
                new MemoryScanHit { Address = 0x1000, Value = 500 },
                new MemoryScanHit { Address = 0x2000, Value = 750 },
            };

            Assert.Single(MemoryReportExporter.FilterScanHits(hits, "2000"));
            Assert.Single(MemoryReportExporter.FilterScanHits(hits, "500"));
            Assert.Equal(2, MemoryReportExporter.FilterScanHits(hits, "").Count);
        }
    }
}
