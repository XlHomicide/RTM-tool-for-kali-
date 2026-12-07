using AriseOutfitRtm.Core.MemoryInspector;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.MemoryInspector
{
    public class HexAddressTests
    {
        [Theory]
        [InlineData("0x22971F338", true, 0x22971F338UL)]
        [InlineData("22971F338", true, 0x22971F338UL)]
        [InlineData("  0xFF  ", true, 0xFFUL)]
        [InlineData("not hex", false, 0UL)]
        [InlineData("", false, 0UL)]
        [InlineData(null, false, 0UL)]
        public void TryParse_AcceptsWithOrWithoutPrefix(string? input, bool expectedSuccess, ulong expectedValue)
        {
            bool success = HexAddress.TryParse(input, out ulong address);

            Assert.Equal(expectedSuccess, success);
            if (expectedSuccess)
                Assert.Equal(expectedValue, address);
        }

        [Fact]
        public void Format_ProducesUppercaseHexWithPrefix()
        {
            Assert.Equal("0xFF", HexAddress.Format(0xFF));
        }
    }
}
