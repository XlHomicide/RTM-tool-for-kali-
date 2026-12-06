using System;
using System.IO;
using AriseOutfitRtm.Core.Outfits;
using Xunit;

namespace AriseOutfitRtm.Core.Tests
{
    public class VehicleNoteStoreTests : IDisposable
    {
        private readonly string tempDir;
        private readonly VehicleNoteStore store;

        public VehicleNoteStoreTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-vehicle-tests-" + Guid.NewGuid());
            store = new VehicleNoteStore(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Save_ThenLoad_RoundTripsAllFields()
        {
            store.Save(new VehicleNote
            {
                Name = "My Zentorno",
                Model = "zentorno",
                PrimaryColor = "Red",
                SecondaryColor = "Black",
                Notes = "Fully modded",
            });

            VehicleNote loaded = store.Load("My Zentorno");

            Assert.Equal("My Zentorno", loaded.Name);
            Assert.Equal("zentorno", loaded.Model);
            Assert.Equal("Red", loaded.PrimaryColor);
            Assert.Equal("Black", loaded.SecondaryColor);
            Assert.Equal("Fully modded", loaded.Notes);
        }

        [Fact]
        public void ListNoteNames_ReturnsSavedNotesSorted()
        {
            store.Save(new VehicleNote { Name = "Zebra" });
            store.Save(new VehicleNote { Name = "Apple" });

            var names = store.ListNoteNames();

            Assert.Equal(new[] { "Apple", "Zebra" }, names);
        }

        [Fact]
        public void Load_ThrowsForMissingNote()
        {
            Assert.Throws<FileNotFoundException>(() => store.Load("does not exist"));
        }

        [Fact]
        public void Delete_RemovesNote()
        {
            store.Save(new VehicleNote { Name = "Temp" });
            Assert.True(store.Exists("Temp"));

            store.Delete("Temp");

            Assert.False(store.Exists("Temp"));
        }

        [Fact]
        public void Duplicate_CopiesAllFieldsUnderAnAutoNumberedName()
        {
            store.Save(new VehicleNote { Name = "Fit", Model = "adder", Notes = "notes here" });

            string copyName = store.Duplicate("Fit");
            Assert.Equal("Fit copy", copyName);
            VehicleNote copy = store.Load(copyName);
            Assert.Equal("adder", copy.Model);
            Assert.Equal("notes here", copy.Notes);

            string secondCopyName = store.Duplicate("Fit");
            Assert.Equal("Fit copy 2", secondCopyName);
        }

        [Fact]
        public void Save_SanitizesInvalidFileNameCharacters()
        {
            store.Save(new VehicleNote { Name = "weird:/name" });

            var names = store.ListNoteNames();
            Assert.Single(names);
        }
    }
}
