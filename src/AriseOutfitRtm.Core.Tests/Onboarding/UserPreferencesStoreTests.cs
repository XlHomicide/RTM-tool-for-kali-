using System;
using System.IO;
using AriseOutfitRtm.Core.Onboarding;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.Onboarding
{
    public class UserPreferencesStoreTests : IDisposable
    {
        private readonly string tempDir;
        private readonly string filePath;
        private readonly UserPreferencesStore store;

        public UserPreferencesStoreTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-prefs-tests-" + Guid.NewGuid());
            filePath = Path.Combine(tempDir, "preferences.json");
            store = new UserPreferencesStore(filePath);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Load_WithNoFile_ReturnsDefaults()
        {
            UserPreferences prefs = store.Load();

            Assert.False(prefs.FirstRunCompleted);
            Assert.Null(prefs.FirstRunCompletedUtc);
            Assert.Empty(prefs.FavoriteToolIds);
            Assert.Empty(prefs.PinnedToolIds);
        }

        [Fact]
        public void Save_ThenLoad_RoundTripsFirstRunState()
        {
            UserPreferences prefs = new UserPreferences();
            prefs.MarkFirstRunCompleted();

            store.Save(prefs);
            UserPreferences loaded = store.Load();

            Assert.True(loaded.FirstRunCompleted);
            Assert.NotNull(loaded.FirstRunCompletedUtc);
        }

        [Fact]
        public void Save_ThenLoad_RoundTripsFavoritesAndPins()
        {
            UserPreferences prefs = new UserPreferences();
            prefs.ToggleFavorite("outfit-studio");
            prefs.TogglePinned("mod-menu-creator");

            store.Save(prefs);
            UserPreferences loaded = store.Load();

            Assert.True(loaded.IsFavorite("outfit-studio"));
            Assert.True(loaded.IsPinned("mod-menu-creator"));
            Assert.False(loaded.IsFavorite("vehicle-studio"));
        }

        [Fact]
        public void Load_WithCorruptFile_ReturnsDefaultsRatherThanThrowing()
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(filePath, "{ not valid json");

            UserPreferences prefs = store.Load();

            Assert.False(prefs.FirstRunCompleted);
        }

        [Fact]
        public void Save_ThenLoad_RoundTripsModMenuWorkspaceSizes()
        {
            UserPreferences prefs = new UserPreferences
            {
                ModMenuExplorerWidth = 320,
                ModMenuInspectorWidth = 360,
                ModMenuOutputHeight = 200,
                ModMenuAdvancedToolsVisible = false,
            };

            store.Save(prefs);
            UserPreferences loaded = store.Load();

            Assert.Equal(320, loaded.ModMenuExplorerWidth);
            Assert.Equal(360, loaded.ModMenuInspectorWidth);
            Assert.Equal(200, loaded.ModMenuOutputHeight);
            Assert.False(loaded.ModMenuAdvancedToolsVisible);
        }

        [Fact]
        public void Load_WithNoFile_ModMenuWorkspaceSizesAreNull()
        {
            UserPreferences prefs = store.Load();

            Assert.Null(prefs.ModMenuExplorerWidth);
            Assert.Null(prefs.ModMenuInspectorWidth);
            Assert.Null(prefs.ModMenuOutputHeight);
            Assert.True(prefs.ModMenuAdvancedToolsVisible);
        }

        [Fact]
        public void ToggleFavorite_Twice_RemovesIt()
        {
            UserPreferences prefs = new UserPreferences();
            prefs.ToggleFavorite("outfit-studio");
            Assert.True(prefs.IsFavorite("outfit-studio"));

            prefs.ToggleFavorite("outfit-studio");

            Assert.False(prefs.IsFavorite("outfit-studio"));
        }
    }
}
