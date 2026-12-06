using System.Linq;
using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class CollectiblesTests
    {
        private static GtaVPs4SaveDocument LoadSynthetic()
        {
            byte[] bytes = SyntheticSave.BuildPs4SaveFileWithMissions();
            string path = System.IO.Path.GetTempFileName();
            System.IO.File.WriteAllBytes(path, bytes);
            return GtaVPs4SaveDocument.Load(path);
        }

        [Fact]
        public void Load_FindsTheFivePackedKindsAndTheTwoFlagKinds()
        {
            var doc = LoadSynthetic();
            Collectibles sets = doc.Collectibles;

            Assert.Contains(sets, s => s.Kind == CollectibleKind.LetterScraps);
            Assert.Contains(sets, s => s.Kind == CollectibleKind.SpaceshipParts);
            Assert.Contains(sets, s => s.Kind == CollectibleKind.EpsilonTracts);
            Assert.Contains(sets, s => s.Kind == CollectibleKind.NuclearWaste);
            Assert.Contains(sets, s => s.Kind == CollectibleKind.SubmarinePieces);
            Assert.Contains(sets, s => s.Kind == CollectibleKind.ForSaleSigns);
            Assert.Contains(sets, s => s.Kind == CollectibleKind.StuntJumps);
        }

        [Fact]
        public void LetterScraps_FirstItemIsAlreadyCollected()
        {
            var doc = LoadSynthetic();
            CollectibleSet letters = doc.Collectibles.First(s => s.Kind == CollectibleKind.LetterScraps);

            Assert.Equal(50, letters.Total);
            Assert.False(letters.CountOnly);
            Assert.True(letters.Items[0].Collected);
            Assert.False(letters.Items[1].Collected);
            Assert.Equal(1, letters.Collected);
        }

        [Fact]
        public void LetterScraps_SetCollected_TogglesAndUpdatesTheCount()
        {
            var doc = LoadSynthetic();
            CollectibleSet letters = doc.Collectibles.First(s => s.Kind == CollectibleKind.LetterScraps);

            letters.SetCollected(new[] { letters.Items[1], letters.Items[2] }, true);

            Assert.True(letters.Items[1].Collected);
            Assert.True(letters.Items[2].Collected);
            Assert.Equal(3, letters.Collected);
        }

        [Fact]
        public void LetterScraps_SetAll_CollectsEveryItem()
        {
            var doc = LoadSynthetic();
            CollectibleSet letters = doc.Collectibles.First(s => s.Kind == CollectibleKind.LetterScraps);

            letters.SetAll(true);

            Assert.Equal(50, letters.Collected);
            Assert.All(letters.Items, i => Assert.True(i.Collected));
        }

        [Fact]
        public void ForSaleSigns_ReadsThePresetBitmask()
        {
            var doc = LoadSynthetic();
            CollectibleSet signs = doc.Collectibles.First(s => s.Kind == CollectibleKind.ForSaleSigns);

            Assert.Equal(15, signs.Total);
            Assert.True(signs.Items[0].Collected); // bit 0
            Assert.False(signs.Items[1].Collected); // bit 1
            Assert.True(signs.Items[2].Collected); // bit 2
            Assert.Equal(2, signs.Collected);
        }

        [Fact]
        public void StuntJumps_IsCountOnlyAndStartsAtThree()
        {
            var doc = LoadSynthetic();
            CollectibleSet stunts = doc.Collectibles.First(s => s.Kind == CollectibleKind.StuntJumps);

            Assert.True(stunts.CountOnly);
            Assert.Equal(50, stunts.Total);
            Assert.Equal(3, stunts.Collected);
        }

        [Fact]
        public void StuntJumps_SetCount_ChangesTheCount()
        {
            var doc = LoadSynthetic();
            CollectibleSet stunts = doc.Collectibles.First(s => s.Kind == CollectibleKind.StuntJumps);

            stunts.SetCount(25);

            Assert.Equal(25, stunts.Collected);
        }

        [Fact]
        public void StuntJumps_SetCount_RejectsOutOfRange()
        {
            var doc = LoadSynthetic();
            CollectibleSet stunts = doc.Collectibles.First(s => s.Kind == CollectibleKind.StuntJumps);

            Assert.Throws<System.ArgumentOutOfRangeException>(() => stunts.SetCount(51));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => stunts.SetCount(-1));
        }

        [Fact]
        public void LetterScraps_AndForSaleSigns_AreIndependentBitStorage()
        {
            var doc = LoadSynthetic();
            CollectibleSet letters = doc.Collectibles.First(s => s.Kind == CollectibleKind.LetterScraps);
            CollectibleSet signs = doc.Collectibles.First(s => s.Kind == CollectibleKind.ForSaleSigns);

            letters.SetCollected(new[] { letters.Items[5] }, true);

            Assert.True(letters.Items[5].Collected);
            Assert.False(signs.Items[1].Collected);
        }

        [Fact]
        public void EndToEnd_CollectibleEditsSurviveRebuildAndReload()
        {
            var doc = LoadSynthetic();
            CollectibleSet letters = doc.Collectibles.First(s => s.Kind == CollectibleKind.LetterScraps);
            CollectibleSet stunts = doc.Collectibles.First(s => s.Kind == CollectibleKind.StuntJumps);
            letters.SetAll(true);
            stunts.SetCount(50);

            string outPath = System.IO.Path.GetTempFileName();
            doc.Save(outPath);

            var reloaded = GtaVPs4SaveDocument.Load(outPath);
            Assert.True(reloaded.Integrity.IsValid);
            Assert.Equal(50, reloaded.Collectibles.First(s => s.Kind == CollectibleKind.LetterScraps).Collected);
            Assert.Equal(50, reloaded.Collectibles.First(s => s.Kind == CollectibleKind.StuntJumps).Collected);

            // Collecting all 50 scraps should have synced the matching stat the game also keeps.
            Assert.Equal(50, reloaded.Stats.GetInt("NUM_HIDDEN_PACKAGES_0"));
        }
    }
}
