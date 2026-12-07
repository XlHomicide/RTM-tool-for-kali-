using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class FeatureLibraryTests
    {
        [Fact]
        public void All_IsNotEmpty()
        {
            Assert.NotEmpty(FeatureLibrary.All);
        }

        [Fact]
        public void Find_KnownId_ReturnsDefinition()
        {
            FeatureActionDefinition? action = FeatureLibrary.Find("player.setcash");
            Assert.NotNull(action);
            Assert.Equal(FeatureCategory.Player, action!.Category);
        }

        [Fact]
        public void Find_UnknownId_ReturnsNull()
        {
            Assert.Null(FeatureLibrary.Find("nonexistent.feature"));
        }

        [Fact]
        public void UnfinishedEntries_HaveNoBackendReference()
        {
            foreach (FeatureActionDefinition action in FeatureLibrary.All)
            {
                if (action.Status == FeatureStatus.Unfinished)
                    Assert.True(string.IsNullOrEmpty(action.BackendReference));
            }
        }

        [Fact]
        public void VerifiedEntries_HaveABackendReference()
        {
            foreach (FeatureActionDefinition action in FeatureLibrary.All)
            {
                if (action.Status == FeatureStatus.Verified)
                    Assert.False(string.IsNullOrEmpty(action.BackendReference));
            }
        }

        [Fact]
        public void AllIds_AreUnique()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (FeatureActionDefinition action in FeatureLibrary.All)
                Assert.True(seen.Add(action.Id), $"Duplicate feature id: {action.Id}");
        }

        [Fact]
        public void WorldCategory_HasNoVerifiedEntries()
        {
            foreach (FeatureActionDefinition action in FeatureLibrary.All)
            {
                if (action.Category == FeatureCategory.World)
                    Assert.Equal(FeatureStatus.Unfinished, action.Status);
            }
        }
    }
}
