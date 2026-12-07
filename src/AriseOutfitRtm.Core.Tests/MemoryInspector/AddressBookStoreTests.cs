using System;
using System.IO;
using AriseOutfitRtm.Core.MemoryInspector;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.MemoryInspector
{
    public class AddressBookStoreTests : IDisposable
    {
        private readonly string tempDir;
        private readonly AddressBookStore store;

        public AddressBookStoreTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-addressbook-tests-" + Guid.NewGuid());
            store = new AddressBookStore(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Save_ThenLoad_RoundTripsAllFields()
        {
            store.Save(new AddressBookEntry
            {
                Label = "Candidate money value",
                AddressHex = "0x22971F338",
                ValueType = MemoryValueType.Int64,
                GameVersion = "1.57",
                TitleId = "CUSA00411",
                Notes = "Found via CompareSnapshots Increased after picking up $500",
                Confidence = AddressConfidence.Unconfirmed,
            });

            AddressBookEntry loaded = store.Load("Candidate money value");

            Assert.Equal("Candidate money value", loaded.Label);
            Assert.Equal("0x22971F338", loaded.AddressHex);
            Assert.Equal(MemoryValueType.Int64, loaded.ValueType);
            Assert.Equal("1.57", loaded.GameVersion);
            Assert.Equal("CUSA00411", loaded.TitleId);
            Assert.Equal(AddressConfidence.Unconfirmed, loaded.Confidence);
        }

        [Fact]
        public void ListEntryNames_ReturnsSavedEntriesSorted()
        {
            store.Save(new AddressBookEntry { Label = "Zebra" });
            store.Save(new AddressBookEntry { Label = "Apple" });

            var names = store.ListEntryNames();

            Assert.Equal(new[] { "Apple", "Zebra" }, names);
        }

        [Fact]
        public void LoadAll_ReturnsEveryEntry()
        {
            store.Save(new AddressBookEntry { Label = "A" });
            store.Save(new AddressBookEntry { Label = "B" });

            var all = store.LoadAll();

            Assert.Equal(2, all.Count);
        }

        [Fact]
        public void Load_ThrowsForMissingEntry()
        {
            Assert.Throws<FileNotFoundException>(() => store.Load("does not exist"));
        }

        [Fact]
        public void Delete_RemovesEntry()
        {
            store.Save(new AddressBookEntry { Label = "Temp" });
            Assert.True(store.Exists("Temp"));

            store.Delete("Temp");

            Assert.False(store.Exists("Temp"));
        }

        [Fact]
        public void Save_SanitizesInvalidFileNameCharacters()
        {
            store.Save(new AddressBookEntry { Label = "weird:/name" });
            Assert.Single(store.ListEntryNames());
        }

        [Fact]
        public void NewEntry_DefaultsToGtaVAndUnconfirmed()
        {
            AddressBookEntry entry = new();
            Assert.Equal("Grand Theft Auto V", entry.GameTitle);
            Assert.Equal(AddressConfidence.Unconfirmed, entry.Confidence);
            Assert.False(entry.IsPointerChain);
        }

        [Fact]
        public void Save_ThenLoad_RoundTripsPointerChainAndNewFields()
        {
            store.Save(new AddressBookEntry
            {
                Label = "Pointer candidate",
                BaseAddressHex = "0x12345678",
                PointerOffsets = "0x10,-0x8",
                Region = "EU",
                FirmwareCompatibility = "9.00",
                Evidence = "Value dropped to 0 after respawn",
                Confidence = AddressConfidence.Tested,
            });

            AddressBookEntry loaded = store.Load("Pointer candidate");

            Assert.True(loaded.IsPointerChain);
            Assert.Equal("0x10,-0x8", loaded.PointerOffsets);
            Assert.Equal("EU", loaded.Region);
            Assert.Equal("9.00", loaded.FirmwareCompatibility);
            Assert.Equal("Value dropped to 0 after respawn", loaded.Evidence);
            Assert.Equal(AddressConfidence.Tested, loaded.Confidence);
        }

        [Theory]
        [InlineData("0x22971F338", true, 0x22971F338UL)]
        [InlineData("22971F338", true, 0x22971F338UL)]
        [InlineData("not an address", false, 0UL)]
        [InlineData("", false, 0UL)]
        public void TryGetAddress_ParsesHexWithOrWithoutPrefix(string input, bool expectedSuccess, ulong expectedValue)
        {
            AddressBookEntry entry = new() { AddressHex = input };
            bool success = entry.TryGetAddress(out ulong address);

            Assert.Equal(expectedSuccess, success);
            if (expectedSuccess)
                Assert.Equal(expectedValue, address);
        }
    }
}
