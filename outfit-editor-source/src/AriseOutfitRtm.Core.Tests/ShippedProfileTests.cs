using System;
using System.IO;
using AriseOutfitRtm.Core.GameCompat;
using AriseOutfitRtm.Core.Outfits;
using Xunit;

namespace AriseOutfitRtm.Core.Tests
{
    /// <summary>
    /// "Golden" regression tests against the profile/*.ini files actually shipped
    /// in this repository (copied next to the test binary), so a future edit to
    /// those files that breaks parsing - or silently drifts from the values
    /// ported from Arise RTM's offsets.ini/profile.ini - fails CI immediately.
    /// </summary>
    public class ShippedProfileTests
    {
        private static string ProfileDir => Path.Combine(AppContext.BaseDirectory, "profile");

        [Fact]
        public void ShippedOffsetsIni_MatchesOriginalAriseRtmValues()
        {
            OutfitOffsets offsets = OutfitOffsets.Load(Path.Combine(ProfileDir, "offsets.ini"), "1.57");

            Assert.Equal(0x22971F338UL, offsets.NamesBase);
            Assert.Equal(0x2310UL, offsets.ClothesDrawDelta);
            Assert.Equal(0x1A80UL, offsets.ClothesTexDelta);
            Assert.Equal(0x68, offsets.ClothesSlotStride);
            Assert.Equal(0x11F8UL, offsets.PropsDrawDelta);
            Assert.Equal(0xB60UL, offsets.PropsTexDelta);
            Assert.Equal(0x50, offsets.PropsSlotStride);
            Assert.Equal(0x40, offsets.SlotSize);
            Assert.Equal(20, offsets.SlotCount);
        }

        [Fact]
        public void ShippedGameIni_AllowsBothRegionTitleIds()
        {
            GameCompatibility compat = GameCompatibility.Load(Path.Combine(ProfileDir, "game.ini"), "1.57");

            Assert.True(compat.IsTitleIdSupported("CUSA00411")); // EU
            Assert.True(compat.IsTitleIdSupported("CUSA00419")); // US
            Assert.False(compat.IsTitleIdSupported("CUSA99999"));
            Assert.True(compat.IsPatchSupported("1.57"));
            Assert.False(compat.IsPatchSupported("1.50"));
        }

        [Fact]
        public void ShippedOutfitExample_ParsesAsSixteenComponentsNamedExample()
        {
            string text = File.ReadAllText(Path.Combine(ProfileDir, "outfit_example.txt"));
            bool ok = OutfitImport.TryParse(text, out OutfitImport.ImportedOutfit outfit, out string? error);

            Assert.True(ok, error);
            Assert.Equal("Example outfit", outfit.Name);
            Assert.Equal(15, outfit.Parts.Count);
        }
    }
}
