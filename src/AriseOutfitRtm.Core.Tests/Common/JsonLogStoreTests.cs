using System;
using System.IO;
using AriseOutfitRtm.Core.Common;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.Common
{
    public class JsonLogStoreTests : IDisposable
    {
        private readonly string tempDir;
        private readonly string filePath;

        public JsonLogStoreTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-jsonlog-tests-" + Guid.NewGuid());
            filePath = Path.Combine(tempDir, "subdir", "log.json");
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void LoadAll_WhenFileMissing_ReturnsEmptyList()
        {
            JsonLogStore<string> store = new(filePath);
            Assert.Empty(store.LoadAll());
        }

        [Fact]
        public void Append_ThenLoadAll_RoundTrips()
        {
            JsonLogStore<string> store = new(filePath);
            store.Append("first");
            store.Append("second");

            Assert.Equal(new[] { "first", "second" }, store.LoadAll());
        }

        [Fact]
        public void Append_BeyondMax_TrimsOldestEntries()
        {
            JsonLogStore<int> store = new(filePath);
            for (int i = 0; i < 5; i++)
                store.Append(i, maxEntries: 3);

            Assert.Equal(new[] { 2, 3, 4 }, store.LoadAll());
        }

        [Fact]
        public void Clear_RemovesTheFile()
        {
            JsonLogStore<string> store = new(filePath);
            store.Append("x");
            Assert.True(File.Exists(filePath));

            store.Clear();

            Assert.False(File.Exists(filePath));
            Assert.Empty(store.LoadAll());
        }
    }
}
