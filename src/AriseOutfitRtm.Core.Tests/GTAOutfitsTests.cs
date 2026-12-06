using AriseOutfitRtm.Core.Connection;
using AriseOutfitRtm.Core.Outfits;
using Xunit;

namespace AriseOutfitRtm.Core.Tests
{
    /// <summary>
    /// Covers GTAOutfits' own logic (not the wire protocol, which
    /// ConnectionErrorHandlingTests already exercises) - in particular the
    /// batched ReadComponents introduced to cut 32 per-field reads down to 4
    /// per-array reads. A real console is not required: with nothing connected,
    /// PS4Connection.ReadMemory already returns null for every call, which is
    /// exactly the "short/missing buffer" case the batching's field-offset math
    /// has to handle safely.
    /// </summary>
    public class GTAOutfitsTests
    {
        private static OutfitOffsets LoadShippedOffsets() =>
            OutfitOffsets.Load(
                System.IO.Path.Combine(System.AppContext.BaseDirectory, "profile", "offsets.ini"), "1.57");

        [Fact]
        public void ReadComponents_ReturnsAllZero_WhenProcessNeverAttached()
        {
            using PS4Connection connection = new PS4Connection();
            GTAOutfits outfits = new GTAOutfits(connection, LoadShippedOffsets());

            GTAOutfits.OutfitComponents c = outfits.ReadComponents(0);

            Assert.Equal(0, c.Top); Assert.Equal(0, c.TopTex);
            Assert.Equal(0, c.Hat); Assert.Equal(0, c.HatTex);
            Assert.Equal(0, c.Bracelets); Assert.Equal(0, c.BraceletsTex);
        }

        [Fact]
        public void ReadComponents_ReturnsAllZero_WhenAttachedButNotConnected()
        {
            // SetProcess makes currentPid != -1, so ReadComponents takes the real
            // path into connection.ReadMemory(...) for all four arrays - which
            // returns null here since nothing is connected, exercising the
            // batching's "?? new byte[span]" fallback and ReadField's bounds check.
            using PS4Connection connection = new PS4Connection();
            GTAOutfits outfits = new GTAOutfits(connection, LoadShippedOffsets());
            outfits.SetProcess(1234);

            GTAOutfits.OutfitComponents c = outfits.ReadComponents(0);

            Assert.Equal(0, c.Mask); Assert.Equal(0, c.MaskTex);
            Assert.Equal(0, c.Hair); Assert.Equal(0, c.HairTex);
            Assert.Equal(0, c.Gloves); Assert.Equal(0, c.GlovesTex);
            Assert.Equal(0, c.Legs); Assert.Equal(0, c.LegsTex);
            Assert.Equal(0, c.Bag); Assert.Equal(0, c.BagTex);
            Assert.Equal(0, c.Shoes); Assert.Equal(0, c.ShoesTex);
            Assert.Equal(0, c.Misc); Assert.Equal(0, c.MiscTex);
            Assert.Equal(0, c.Undershirt); Assert.Equal(0, c.UndershirtTex);
            Assert.Equal(0, c.Armor); Assert.Equal(0, c.ArmorTex);
            Assert.Equal(0, c.Decals); Assert.Equal(0, c.DecalsTex);
            Assert.Equal(0, c.Top); Assert.Equal(0, c.TopTex);
            Assert.Equal(0, c.Hat); Assert.Equal(0, c.HatTex);
            Assert.Equal(0, c.Glasses); Assert.Equal(0, c.GlassesTex);
            Assert.Equal(0, c.Earring); Assert.Equal(0, c.EarringTex);
            Assert.Equal(0, c.Watches); Assert.Equal(0, c.WatchesTex);
            Assert.Equal(0, c.Bracelets); Assert.Equal(0, c.BraceletsTex);
        }

        [Fact]
        public void SlotCount_MatchesShippedOffsets()
        {
            using PS4Connection connection = new PS4Connection();
            GTAOutfits outfits = new GTAOutfits(connection, LoadShippedOffsets());

            Assert.Equal(20, outfits.SlotCount);
        }
    }
}
