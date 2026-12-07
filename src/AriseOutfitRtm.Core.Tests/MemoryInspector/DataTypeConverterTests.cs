using System;
using AriseOutfitRtm.Core.MemoryInspector;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.MemoryInspector
{
    public class DataTypeConverterTests
    {
        [Fact]
        public void Convert_FourBytes_DecodesInt32AndFloatButNot64Bit()
        {
            byte[] bytes = BitConverter.GetBytes(1000); // Int32 = 1000
            DataTypeConversionResult result = DataTypeConverter.Convert(bytes);

            Assert.Equal("1000", result.Int32);
            Assert.Equal("1000", result.UInt32);
            Assert.Null(result.Int64);
            Assert.Null(result.Double);
            Assert.NotNull(result.Single);
        }

        [Fact]
        public void Convert_EightBytes_DecodesInt64AndDouble()
        {
            byte[] bytes = BitConverter.GetBytes(123456789012345L);
            DataTypeConversionResult result = DataTypeConverter.Convert(bytes);

            Assert.Equal("123456789012345", result.Int64);
            Assert.NotNull(result.Double);
        }

        [Fact]
        public void Convert_ProducesHexAndAsciiRepresentation()
        {
            byte[] bytes = { 0x41, 0x42, 0x00 }; // "AB" + a non-printable byte
            DataTypeConversionResult result = DataTypeConverter.Convert(bytes);

            Assert.Equal("41 42 00", result.Hex);
            Assert.Equal("AB.", result.Ascii);
        }

        [Fact]
        public void Convert_ValidUtf8_DecodesText()
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes("Hi");
            DataTypeConversionResult result = DataTypeConverter.Convert(bytes);

            Assert.Equal("Hi", result.Utf8);
        }

        [Fact]
        public void Convert_InvalidUtf8_ReportsNotValid()
        {
            byte[] bytes = { 0xFF, 0xFE };
            DataTypeConversionResult result = DataTypeConverter.Convert(bytes);

            Assert.Equal("(not valid UTF-8)", result.Utf8);
        }

        [Theory]
        [InlineData("2A 00 FF", true, new byte[] { 0x2A, 0x00, 0xFF })]
        [InlineData("2a00ff", true, new byte[] { 0x2A, 0x00, 0xFF })]
        [InlineData("2A0", false, new byte[0])]
        [InlineData("zz", false, new byte[0])]
        public void TryParseHexBytes_ParsesWithOrWithoutSpaces(string input, bool expectedSuccess, byte[] expected)
        {
            bool success = DataTypeConverter.TryParseHexBytes(input, out byte[] bytes);

            Assert.Equal(expectedSuccess, success);
            if (expectedSuccess)
                Assert.Equal(expected, bytes);
        }
    }
}
