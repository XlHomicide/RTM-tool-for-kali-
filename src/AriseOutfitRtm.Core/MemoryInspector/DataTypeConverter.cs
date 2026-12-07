using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    /// <summary>Every supported reading of the same raw bytes, side by side - purely a decoding convenience, no console involved.</summary>
    public sealed class DataTypeConversionResult
    {
        public string? Int8 { get; init; }
        public string? UInt8 { get; init; }
        public string? Int16 { get; init; }
        public string? UInt16 { get; init; }
        public string? Int32 { get; init; }
        public string? UInt32 { get; init; }
        public string? Int64 { get; init; }
        public string? UInt64 { get; init; }
        public string? Single { get; init; }
        public string? Double { get; init; }
        public string Hex { get; init; } = string.Empty;
        public string Ascii { get; init; } = string.Empty;
        public string Utf8 { get; init; } = string.Empty;
    }

    public static class DataTypeConverter
    {
        public static DataTypeConversionResult Convert(byte[] bytes)
        {
            if (bytes == null)
                throw new ArgumentNullException(nameof(bytes));

            return new DataTypeConversionResult
            {
                Int8 = bytes.Length >= 1 ? ((sbyte)bytes[0]).ToString(CultureInfo.InvariantCulture) : null,
                UInt8 = bytes.Length >= 1 ? bytes[0].ToString(CultureInfo.InvariantCulture) : null,
                Int16 = bytes.Length >= 2 ? BitConverter.ToInt16(bytes, 0).ToString(CultureInfo.InvariantCulture) : null,
                UInt16 = bytes.Length >= 2 ? BitConverter.ToUInt16(bytes, 0).ToString(CultureInfo.InvariantCulture) : null,
                Int32 = bytes.Length >= 4 ? BitConverter.ToInt32(bytes, 0).ToString(CultureInfo.InvariantCulture) : null,
                UInt32 = bytes.Length >= 4 ? BitConverter.ToUInt32(bytes, 0).ToString(CultureInfo.InvariantCulture) : null,
                Int64 = bytes.Length >= 8 ? BitConverter.ToInt64(bytes, 0).ToString(CultureInfo.InvariantCulture) : null,
                UInt64 = bytes.Length >= 8 ? BitConverter.ToUInt64(bytes, 0).ToString(CultureInfo.InvariantCulture) : null,
                Single = bytes.Length >= 4 ? BitConverter.ToSingle(bytes, 0).ToString(CultureInfo.InvariantCulture) : null,
                Double = bytes.Length >= 8 ? BitConverter.ToDouble(bytes, 0).ToString(CultureInfo.InvariantCulture) : null,
                Hex = string.Join(" ", bytes.Select(b => b.ToString("X2"))),
                Ascii = new string(bytes.Select(b => b is >= 0x20 and < 0x7F ? (char)b : '.').ToArray()),
                Utf8 = TryDecodeUtf8(bytes),
            };
        }

        /// <summary>Parses "2A 00 FF" or "2A00FF" (with or without spaces, case-insensitive) into bytes.</summary>
        public static bool TryParseHexBytes(string? text, out byte[] bytes)
        {
            bytes = Array.Empty<byte>();
            string cleaned = (text ?? string.Empty).Replace(" ", "").Replace("-", "").Trim();
            if (cleaned.Length == 0 || cleaned.Length % 2 != 0)
                return false;

            byte[] result = new byte[cleaned.Length / 2];
            for (int i = 0; i < result.Length; i++)
            {
                if (!byte.TryParse(cleaned.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result[i]))
                    return false;
            }

            bytes = result;
            return true;
        }

        private static string TryDecodeUtf8(byte[] bytes)
        {
            try
            {
                Decoder decoder = Encoding.UTF8.GetDecoder();
                decoder.Fallback = DecoderFallback.ExceptionFallback;
                char[] chars = new char[bytes.Length];
                int count = decoder.GetChars(bytes, 0, bytes.Length, chars, 0, flush: true);
                return new string(chars, 0, count);
            }
            catch (DecoderFallbackException)
            {
                return "(not valid UTF-8)";
            }
        }
    }
}
