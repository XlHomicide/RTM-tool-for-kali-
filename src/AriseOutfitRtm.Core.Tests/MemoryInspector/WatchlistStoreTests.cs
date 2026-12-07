using System;
using System.IO;
using AriseOutfitRtm.Core.MemoryInspector;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.MemoryInspector
{
    public class WatchlistStoreTests : IDisposable
    {
        private readonly string tempDir;
        private readonly WatchlistStore store;

        public WatchlistStoreTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-watchlist-tests-" + Guid.NewGuid());
            store = new WatchlistStore(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Save_ThenLoad_RoundTripsFieldsAndHistory()
        {
            WatchlistEntry entry = new() { Label = "Money", AddressHex = "0x1000", ValueType = MemoryValueType.Int64, Category = "Economy" };
            entry.AddSample(500);
            entry.AddSample(750);
            store.Save(entry);

            WatchlistEntry loaded = store.Load("Money");

            Assert.Equal("0x1000", loaded.AddressHex);
            Assert.Equal(MemoryValueType.Int64, loaded.ValueType);
            Assert.Equal("Economy", loaded.Category);
            Assert.Equal(2, loaded.History.Count);
            Assert.Equal(750, loaded.History[^1].Value);
        }

        [Fact]
        public void AddSample_TrimsHistoryToMax()
        {
            WatchlistEntry entry = new();
            for (int i = 0; i < 10; i++)
                entry.AddSample(i, maxHistory: 3);

            Assert.Equal(3, entry.History.Count);
            Assert.Equal(new decimal[] { 7, 8, 9 }, entry.History.ConvertAll(h => h.Value));
        }

        [Fact]
        public void ExportThenImport_RoundTripsAllEntries()
        {
            store.Save(new WatchlistEntry { Label = "A", AddressHex = "0x1" });
            store.Save(new WatchlistEntry { Label = "B", AddressHex = "0x2" });
            string exportPath = Path.Combine(tempDir, "export.json");

            store.ExportTo(exportPath);

            string freshDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-watchlist-import-" + Guid.NewGuid());
            try
            {
                WatchlistStore freshStore = new(freshDir);
                int imported = freshStore.ImportFrom(exportPath);

                Assert.Equal(2, imported);
                Assert.Equal(2, freshStore.LoadAll().Count);
            }
            finally
            {
                if (Directory.Exists(freshDir))
                    Directory.Delete(freshDir, recursive: true);
            }
        }

        [Fact]
        public void TryGetAddress_ParsesHex()
        {
            WatchlistEntry entry = new() { AddressHex = "0xABC" };
            Assert.True(entry.TryGetAddress(out ulong address));
            Assert.Equal(0xABCUL, address);
        }
    }
}
