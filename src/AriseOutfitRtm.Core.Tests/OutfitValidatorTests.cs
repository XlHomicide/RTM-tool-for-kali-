using AriseOutfitRtm.Core.Outfits;
using Xunit;

namespace AriseOutfitRtm.Core.Tests
{
    public class OutfitValidatorTests
    {
        [Fact]
        public void IsNameValid_AcceptsExactlyThirtyOneBytes()
        {
            string name = new string('a', 31);
            bool ok = OutfitValidator.IsNameValid(name, out string? error);
            Assert.True(ok, error);
        }

        [Fact]
        public void IsNameValid_RejectsThirtyTwoBytes()
        {
            string name = new string('a', 32);
            bool ok = OutfitValidator.IsNameValid(name, out string? error);
            Assert.False(ok);
            Assert.Contains("31", error);
        }

        [Fact]
        public void IsNameValid_CountsUtf8BytesNotCharacters()
        {
            // Each 'é' is 2 bytes in UTF-8: 20 chars * 2 bytes = 40 bytes > 31.
            string name = new string('é', 20);
            bool ok = OutfitValidator.IsNameValid(name, out string? error);
            Assert.False(ok);
            Assert.Contains("40", error);
        }

        [Theory]
        [InlineData(-1, 0, true)]
        [InlineData(0, 0, true)]
        [InlineData(1024, 64, true)]
        [InlineData(-1, -1, true)]
        [InlineData(-2, 0, false)]
        [InlineData(1025, 0, false)]
        [InlineData(0, -2, false)]
        [InlineData(0, 65, false)]
        public void IsDrawTexValid_EnforcesRange(int draw, int tex, bool expectedValid)
        {
            bool ok = OutfitValidator.IsDrawTexValid("Top", draw, tex, out string? error);
            Assert.Equal(expectedValid, ok);
            if (!expectedValid)
                Assert.NotNull(error);
        }

        [Fact]
        public void Validate_ReturnsNoErrorsForDefaultComponents()
        {
            var errors = OutfitValidator.Validate(new GTAOutfits.OutfitComponents());
            Assert.Empty(errors);
        }

        [Fact]
        public void Validate_ReportsOutOfRangeFields()
        {
            GTAOutfits.OutfitComponents c = new GTAOutfits.OutfitComponents { Top = 99999, TopTex = -5 };
            var errors = OutfitValidator.Validate(c);

            Assert.Contains(errors, e => e.Contains("Top"));
        }
    }
}
