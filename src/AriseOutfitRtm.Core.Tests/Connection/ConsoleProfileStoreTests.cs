using System;
using System.IO;
using AriseOutfitRtm.Core.Connection;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.Connection
{
    public class ConsoleProfileStoreTests : IDisposable
    {
        private readonly string tempDir;
        private readonly ConsoleProfileStore store;

        public ConsoleProfileStoreTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-consoleprofiles-tests-" + Guid.NewGuid());
            store = new ConsoleProfileStore(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Save_ThenLoad_RoundTripsFields()
        {
            store.Save(new ConsoleProfile { Label = "Living room PS4", Ip = "192.168.1.50", Notes = "9.00 GoldHEN" });

            ConsoleProfile loaded = store.Load("Living room PS4");

            Assert.Equal("192.168.1.50", loaded.Ip);
            Assert.Equal("9.00 GoldHEN", loaded.Notes);
        }

        [Fact]
        public void ListProfileNames_ReturnsSorted()
        {
            store.Save(new ConsoleProfile { Label = "Zebra" });
            store.Save(new ConsoleProfile { Label = "Apple" });

            Assert.Equal(new[] { "Apple", "Zebra" }, store.ListProfileNames());
        }

        [Fact]
        public void Delete_RemovesProfile()
        {
            store.Save(new ConsoleProfile { Label = "Temp" });
            Assert.True(store.Exists("Temp"));

            store.Delete("Temp");

            Assert.False(store.Exists("Temp"));
        }

        [Fact]
        public void Load_ThrowsForMissingProfile()
        {
            Assert.Throws<FileNotFoundException>(() => store.Load("nope"));
        }
    }
}
