using System;
using System.IO;
using System.Linq;
using AriseOutfitRtm.Core.Outfits;
using Xunit;

namespace AriseOutfitRtm.Core.Tests
{
    public class OutfitPresetStoreTests : IDisposable
    {
        private readonly string tempDir;
        private readonly OutfitPresetStore store;

        public OutfitPresetStoreTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-tests-" + Guid.NewGuid());
            store = new OutfitPresetStore(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Save_ThenLoad_RoundTripsText()
        {
            store.Save("Casual Fit", "name = Casual Fit\ntop = 1/0");

            string loaded = store.Load("Casual Fit");

            Assert.Equal("name = Casual Fit\ntop = 1/0", loaded);
        }

        [Fact]
        public void ListPresetNames_ReturnsSavedPresetsSorted()
        {
            store.Save("Zebra", "name = Zebra");
            store.Save("Apple", "name = Apple");

            var names = store.ListPresetNames();

            Assert.Equal(new[] { "Apple", "Zebra" }, names);
        }

        [Fact]
        public void Load_ThrowsForMissingPreset()
        {
            Assert.Throws<FileNotFoundException>(() => store.Load("does not exist"));
        }

        [Fact]
        public void Delete_RemovesPreset()
        {
            store.Save("Temp", "name = Temp");
            Assert.True(store.Exists("Temp"));

            store.Delete("Temp");

            Assert.False(store.Exists("Temp"));
        }

        [Fact]
        public void Rename_MovesPresetToNewName()
        {
            store.Save("Old Name", "name = Old Name");

            store.Rename("Old Name", "New Name");

            Assert.False(store.Exists("Old Name"));
            Assert.True(store.Exists("New Name"));
        }

        [Fact]
        public void Rename_ThrowsIfTargetAlreadyExists()
        {
            store.Save("A", "name = A");
            store.Save("B", "name = B");

            Assert.Throws<InvalidOperationException>(() => store.Rename("A", "B"));
        }

        [Fact]
        public void Save_SanitizesInvalidFileNameCharacters()
        {
            store.Save("weird:/name", "name = weird");

            var names = store.ListPresetNames();
            Assert.Single(names);
        }

        [Fact]
        public void Duplicate_CopiesTextUnderAnAutoNumberedName()
        {
            store.Save("Fit", "name = Fit\ntop = 1/0");

            string copyName = store.Duplicate("Fit");
            Assert.Equal("Fit copy", copyName);
            Assert.Equal("name = Fit\ntop = 1/0", store.Load(copyName));

            string secondCopyName = store.Duplicate("Fit");
            Assert.Equal("Fit copy 2", secondCopyName);
        }

        [Fact]
        public void Favorites_PersistAndExcludeDeletedPresets()
        {
            store.Save("A", "name = A");
            store.Save("B", "name = B");

            store.SetFavorite("A", true);
            store.SetFavorite("B", true);
            Assert.True(store.IsFavorite("A"));
            Assert.Equal(new[] { "A", "B" }, store.ListFavorites().OrderBy(n => n));

            store.SetFavorite("A", false);
            Assert.False(store.IsFavorite("A"));

            store.Delete("B");
            Assert.DoesNotContain("B", store.ListFavorites());
        }

        [Fact]
        public void ListPresetNames_DoesNotIncludeTheFavoritesSidecarFile()
        {
            store.Save("A", "name = A");
            store.SetFavorite("A", true);

            var names = store.ListPresetNames();

            Assert.Single(names);
            Assert.Equal("A", names[0]);
        }
    }
}
