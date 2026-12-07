using System;
using System.Collections.Generic;
using AriseOutfitRtm.Core.MemoryInspector;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.MemoryInspector
{
    public class PointerChainResolverTests
    {
        [Fact]
        public void Resolve_SingleHop_FollowsPointerAndAppliesOffset()
        {
            // At address 0x1000, memory holds the pointer 0x2000.
            byte[] pointerBytes = BitConverter.GetBytes(0x2000UL);
            Func<ulong, int, byte[]?> reader = (addr, len) => addr == 0x1000UL ? pointerBytes : null;

            List<PointerHop> hops = PointerChainResolver.Resolve(0x1000UL, new long[] { 0x10 }, reader);

            Assert.Single(hops);
            Assert.Equal(0x1000UL, hops[0].Address);
            Assert.Equal(0x2000UL, hops[0].PointerValue);
            Assert.Equal(0x2010UL, hops[0].NextAddress);
        }

        [Fact]
        public void Resolve_MultipleHops_ChainsThroughEachPointer()
        {
            byte[] firstPointer = BitConverter.GetBytes(0x2000UL);
            byte[] secondPointer = BitConverter.GetBytes(0x3000UL);
            Func<ulong, int, byte[]?> reader = (addr, len) => addr switch
            {
                0x1000UL => firstPointer,
                0x2008UL => secondPointer, // 0x2000 + offset 0x8
                _ => null,
            };

            List<PointerHop> hops = PointerChainResolver.Resolve(0x1000UL, new long[] { 0x8, 0x4 }, reader);

            Assert.Equal(2, hops.Count);
            Assert.Equal(0x3004UL, hops[1].NextAddress);
        }

        [Fact]
        public void Resolve_NegativeOffset_SubtractsFromPointer()
        {
            byte[] pointerBytes = BitConverter.GetBytes(0x2000UL);
            Func<ulong, int, byte[]?> reader = (addr, len) => pointerBytes;

            List<PointerHop> hops = PointerChainResolver.Resolve(0x1000UL, new long[] { -0x100 }, reader);

            Assert.Equal(0x1F00UL, hops[0].NextAddress);
        }

        [Fact]
        public void Resolve_StopsEarlyWhenAReadFails()
        {
            Func<ulong, int, byte[]?> reader = (addr, len) => null;

            List<PointerHop> hops = PointerChainResolver.Resolve(0x1000UL, new long[] { 0x8, 0x4, 0x2 }, reader);

            Assert.Empty(hops);
        }

        [Fact]
        public void Resolve_StopsEarlyWhenReadIsTooShort()
        {
            Func<ulong, int, byte[]?> reader = (addr, len) => new byte[] { 1, 2, 3 }; // fewer than 8 bytes

            List<PointerHop> hops = PointerChainResolver.Resolve(0x1000UL, new long[] { 0x8 }, reader);

            Assert.Empty(hops);
        }

        [Fact]
        public void Resolve_EmptyOffsetList_ReturnsNoHops()
        {
            List<PointerHop> hops = PointerChainResolver.Resolve(0x1000UL, Array.Empty<long>(), (a, l) => Array.Empty<byte>());
            Assert.Empty(hops);
        }

        [Theory]
        [InlineData("0x10,-0x8,0x20", true, new long[] { 0x10, -0x8, 0x20 })]
        [InlineData("16,-8,32", true, new long[] { 16, -8, 32 })]
        [InlineData("", true, new long[0])]
        [InlineData("not-a-number", false, new long[0])]
        public void TryParseOffsets_ParsesSignedHexAndDecimal(string input, bool expectedSuccess, long[] expected)
        {
            bool success = PointerChainResolver.TryParseOffsets(input, out List<long> offsets);

            Assert.Equal(expectedSuccess, success);
            if (expectedSuccess)
                Assert.Equal(expected, offsets);
        }
    }
}
