using System.Collections.Generic;
using AriseOutfitRtm.Core.Outfits;
using Xunit;

namespace AriseOutfitRtm.Core.Tests
{
    public class OutfitImportTests
    {
        private const string SampleText =
            "name = Example outfit\n" +
            "top = 7/0\n" +
            "undershirt = 15/0\n" +
            "legs = 10/0\n" +
            "feet = 1/0\n" +
            "accessories = 0/0\n" +
            "bags = 0/0\n" +
            "mask = 0/0\n" +
            "gloves = 0/0\n" +
            "decals = 0/0\n" +
            "armor = 0/0\n" +
            "hats = 0/0\n" +
            "glasses = 0/0\n" +
            "ears = 0/0\n" +
            "watches = 0/0\n" +
            "bracelets = 0/0";

        [Fact]
        public void TryParse_ParsesNameAndAllComponents()
        {
            bool ok = OutfitImport.TryParse(SampleText, out OutfitImport.ImportedOutfit outfit, out string? error);

            Assert.True(ok, error);
            Assert.Equal("Example outfit", outfit.Name);
            Assert.Equal(15, outfit.Parts.Count);
            Assert.Equal(7, outfit.Parts["top"].Draw);
            Assert.Equal(0, outfit.Parts["top"].Tex);
            Assert.Equal(15, outfit.Parts["undershirt"].Draw);
            Assert.Equal(1, outfit.Parts["feet"].Draw);
        }

        [Fact]
        public void TryParse_AcceptsAliases()
        {
            bool ok = OutfitImport.TryParse("shoes = 3/2\nhat = 5/0\nbracelet = 9/1", out OutfitImport.ImportedOutfit outfit, out string? error);

            Assert.True(ok, error);
            Assert.Equal(new OutfitImport.DrawTex { Draw = 3, Tex = 2 }, outfit.Parts["feet"]);
            Assert.Equal(new OutfitImport.DrawTex { Draw = 5, Tex = 0 }, outfit.Parts["hats"]);
            Assert.Equal(new OutfitImport.DrawTex { Draw = 9, Tex = 1 }, outfit.Parts["bracelets"]);
        }

        [Fact]
        public void TryParse_RejectsEmptyText()
        {
            bool ok = OutfitImport.TryParse("", out _, out string? error);
            Assert.False(ok);
            Assert.NotNull(error);
        }

        [Fact]
        public void TryParse_RejectsTextWithNoFields()
        {
            bool ok = OutfitImport.TryParse("this has no equals signs at all", out _, out string? error);
            Assert.False(ok);
            Assert.Equal("No 'field = value' pairs found.", error);
        }

        [Fact]
        public void TryParse_RejectsMalformedDrawTex()
        {
            bool ok = OutfitImport.TryParse("top = not-a-pair", out _, out string? error);
            Assert.False(ok);
            Assert.Contains("draw/texture", error);
        }

        [Fact]
        public void TryParse_RejectsEmptyName()
        {
            bool ok = OutfitImport.TryParse("name = \ntop = 1/0", out _, out string? error);
            Assert.False(ok);
            Assert.Equal("The name is empty.", error);
        }

        [Fact]
        public void FormatThenParse_RoundTrips()
        {
            OutfitImport.TryParse(SampleText, out OutfitImport.ImportedOutfit original, out _);
            string formatted = OutfitImport.Format(original);

            bool ok = OutfitImport.TryParse(formatted, out OutfitImport.ImportedOutfit reparsed, out string? error);

            Assert.True(ok, error);
            Assert.Equal(original.Name, reparsed.Name);
            Assert.Equal(original.Parts.Count, reparsed.Parts.Count);
            foreach (var kv in original.Parts)
                Assert.Equal(kv.Value, reparsed.Parts[kv.Key]);
        }

        [Fact]
        public void FormatFull_ProducesAllSixteenComponents()
        {
            GTAOutfits.OutfitComponents c = new GTAOutfits.OutfitComponents { Top = 7, TopTex = 1, Hat = 3, HatTex = 2 };
            string text = OutfitImport.FormatFull("My outfit", c);

            bool ok = OutfitImport.TryParse(text, out OutfitImport.ImportedOutfit reparsed, out string? error);
            Assert.True(ok, error);
            Assert.Equal("My outfit", reparsed.Name);
            Assert.Equal(16, reparsed.Parts.Count);
            Assert.Equal(7, reparsed.Parts["top"].Draw);
            Assert.Equal(3, reparsed.Parts["hats"].Draw);
        }

        [Fact]
        public void MinusOneTexture_SurvivesParseFormatApplyAndValidation()
        {
            // -1 must round-trip through every stage of the pipeline unchanged:
            // text parsing, re-formatting, applying onto an existing component set,
            // and validation - none of them may coerce it to 0 or reject it.
            bool parsed = OutfitImport.TryParse("top = 7/-1", out OutfitImport.ImportedOutfit imported, out string? parseError);
            Assert.True(parsed, parseError);
            Assert.Equal(-1, imported.Parts["top"].Tex);

            string formatted = OutfitImport.Format(imported);
            Assert.Contains("top = 7/-1", formatted);

            GTAOutfits.OutfitComponents result = OutfitImport.ApplyTo(imported, new GTAOutfits.OutfitComponents());
            Assert.Equal(7, result.Top);
            Assert.Equal(-1, result.TopTex);

            List<string> errors = OutfitValidator.Validate(result);
            Assert.Empty(errors);
        }

        [Fact]
        public void JsonRoundTrip_PreservesAllComponentsAndMinusOneTexture()
        {
            GTAOutfits.OutfitComponents original = new GTAOutfits.OutfitComponents
            {
                Top = 7, TopTex = -1, Hat = 3, HatTex = 2, Legs = 10, LegsTex = 0,
            };
            string json = OutfitImport.ToJsonFull("JSON outfit", original);

            bool ok = OutfitImport.TryParseJsonFull(json, out string? name, out GTAOutfits.OutfitComponents result, out string? error);

            Assert.True(ok, error);
            Assert.Equal("JSON outfit", name);
            Assert.Equal(7, result.Top);
            Assert.Equal(-1, result.TopTex);
            Assert.Equal(3, result.Hat);
            Assert.Equal(2, result.HatTex);
            Assert.Equal(10, result.Legs);
        }

        [Fact]
        public void TryParseJsonFull_RejectsInvalidJson()
        {
            bool ok = OutfitImport.TryParseJsonFull("not json at all", out _, out _, out string? error);
            Assert.False(ok);
            Assert.NotNull(error);
        }

        [Fact]
        public void ApplyTo_OnlyOverwritesParsedFields()
        {
            GTAOutfits.OutfitComponents original = new GTAOutfits.OutfitComponents { Top = 1, TopTex = 1, Legs = 2, LegsTex = 2 };
            OutfitImport.TryParse("top = 9/9", out OutfitImport.ImportedOutfit imported, out _);

            GTAOutfits.OutfitComponents result = OutfitImport.ApplyTo(imported, original);

            Assert.Equal(9, result.Top);
            Assert.Equal(9, result.TopTex);
            Assert.Equal(2, result.Legs); // untouched
            Assert.Equal(2, result.LegsTex);
        }
    }
}
