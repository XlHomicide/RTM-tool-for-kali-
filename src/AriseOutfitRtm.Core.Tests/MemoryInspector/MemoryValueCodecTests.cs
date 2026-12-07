using System;
using AriseOutfitRtm.Core.MemoryInspector;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.MemoryInspector
{
    public class MemoryValueCodecTests
    {
        [Theory]
        [InlineData(MemoryValueType.Int16, 2)]
        [InlineData(MemoryValueType.UInt16, 2)]
        [InlineData(MemoryValueType.Int32, 4)]
        [InlineData(MemoryValueType.UInt32, 4)]
        [InlineData(MemoryValueType.Single, 4)]
        [InlineData(MemoryValueType.Int64, 8)]
        [InlineData(MemoryValueType.UInt64, 8)]
        [InlineData(MemoryValueType.Double, 8)]
        public void SizeOf_MatchesNativeSize(MemoryValueType type, int expected)
        {
            Assert.Equal(expected, MemoryValueCodec.SizeOf(type));
        }

        [Fact]
        public void TryRead_DecodesInt32Correctly()
        {
            byte[] buffer = BitConverter.GetBytes(123456);
            Assert.True(MemoryValueCodec.TryRead(buffer, 0, MemoryValueType.Int32, out decimal value));
            Assert.Equal(123456m, value);
        }

        [Fact]
        public void TryRead_DecodesNegativeInt32Correctly()
        {
            byte[] buffer = BitConverter.GetBytes(-42);
            Assert.True(MemoryValueCodec.TryRead(buffer, 0, MemoryValueType.Int32, out decimal value));
            Assert.Equal(-42m, value);
        }

        [Fact]
        public void TryRead_DecodesSingleCorrectly()
        {
            byte[] buffer = BitConverter.GetBytes(3.5f);
            Assert.True(MemoryValueCodec.TryRead(buffer, 0, MemoryValueType.Single, out decimal value));
            Assert.Equal(3.5m, value);
        }

        [Fact]
        public void TryRead_DecodesUInt64Correctly()
        {
            byte[] buffer = BitConverter.GetBytes(18446744073709551615UL);
            Assert.True(MemoryValueCodec.TryRead(buffer, 0, MemoryValueType.UInt64, out decimal value));
            Assert.Equal(18446744073709551615m, value);
        }

        [Fact]
        public void TryRead_AtOffset_ReadsTheRightBytes()
        {
            byte[] buffer = new byte[12];
            BitConverter.GetBytes(999).CopyTo(buffer, 4);

            Assert.True(MemoryValueCodec.TryRead(buffer, 4, MemoryValueType.Int32, out decimal value));
            Assert.Equal(999m, value);
        }

        [Fact]
        public void TryRead_ReturnsFalse_WhenBufferTooShort()
        {
            byte[] buffer = new byte[2];
            Assert.False(MemoryValueCodec.TryRead(buffer, 0, MemoryValueType.Int32, out _));
        }

        [Fact]
        public void TryRead_ReturnsFalse_WhenOffsetNegative()
        {
            byte[] buffer = new byte[8];
            Assert.False(MemoryValueCodec.TryRead(buffer, -1, MemoryValueType.Int32, out _));
        }

        [Fact]
        public void ValuesEqual_IntegerTypes_RequireExactMatch()
        {
            Assert.True(MemoryValueCodec.ValuesEqual(10m, 10m, MemoryValueType.Int32));
            Assert.False(MemoryValueCodec.ValuesEqual(10m, 10.00001m, MemoryValueType.Int32));
        }

        [Fact]
        public void ValuesEqual_FloatTypes_ToleratesTinyDifference()
        {
            Assert.True(MemoryValueCodec.ValuesEqual(1.0m, 1.00001m, MemoryValueType.Single));
            Assert.False(MemoryValueCodec.ValuesEqual(1.0m, 1.1m, MemoryValueType.Single));
        }
    }
}
