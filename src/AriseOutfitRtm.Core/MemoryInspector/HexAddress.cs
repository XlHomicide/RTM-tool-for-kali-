using System;
using System.Globalization;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    /// <summary>Shared hex-address parsing, used by every address field in this module so the accepted format stays consistent (with or without a "0x" prefix).</summary>
    public static class HexAddress
    {
        public static bool TryParse(string? text, out ulong address)
        {
            text = (text ?? string.Empty).Trim();
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                text = text[2..];
            return ulong.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out address);
        }

        public static string Format(ulong address) => $"0x{address:X}";
    }
}
