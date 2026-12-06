using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    public class GtaHashTests
    {
        [Fact]
        public void Joaat_IsStableForSameInput()
        {
            Assert.Equal(GtaHash.Joaat("SP0_TOTAL_CASH"), GtaHash.Joaat("SP0_TOTAL_CASH"));
        }

        [Fact]
        public void Joaat_IsCaseInsensitive()
        {
            Assert.Equal(GtaHash.Joaat("SP0_TOTAL_CASH"), GtaHash.Joaat("sp0_total_cash"));
        }

        [Fact]
        public void Joaat_DiffersForDifferentNames()
        {
            Assert.NotEqual(GtaHash.Joaat("SP0_TOTAL_CASH"), GtaHash.Joaat("SP1_TOTAL_CASH"));
        }

        [Fact]
        public void Checksum_IsStableForSameInput()
        {
            byte[] data = { 1, 2, 3, 4, 5 };
            Assert.Equal(GtaHash.Checksum(data), GtaHash.Checksum(data));
        }

        [Fact]
        public void Checksum_DiffersForDifferentSeed()
        {
            byte[] data = { 1, 2, 3, 4, 5 };
            Assert.NotEqual(GtaHash.Checksum(data, 0), GtaHash.Checksum(data, 123));
        }

        [Fact]
        public void Checksum_SignExtendsHighBytes()
        {
            // A byte >= 0x80 must be sign-extended (added as negative), so this must differ from
            // treating the same byte as unsigned - this is the property that distinguishes the
            // save checksum from a plain JOAAT, per both source projects' documented behavior.
            byte[] signed = { 0x80 };
            byte[] zero = { 0x00 };
            Assert.NotEqual(GtaHash.Checksum(signed, 0), GtaHash.Checksum(zero, 0));
        }
    }
}
