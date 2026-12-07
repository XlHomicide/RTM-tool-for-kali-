using System;
using System.Collections.Generic;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    public sealed class PointerHop
    {
        /// <summary>The address this hop read an 8-byte pointer value from.</summary>
        public ulong Address { get; init; }
        /// <summary>The raw 8 bytes at <see cref="Address"/>, read as a little-endian pointer.</summary>
        public ulong PointerValue { get; init; }
        /// <summary>The offset applied to <see cref="PointerValue"/> to get the next hop's address.</summary>
        public long OffsetApplied { get; init; }
        public ulong NextAddress => (ulong)((long)PointerValue + OffsetApplied);
    }

    /// <summary>
    /// Follows a pointer chain: read 8 bytes at an address, treat them as a pointer,
    /// add the next offset, repeat. This is the standard "multi-level pointer" /
    /// pointer-chain technique, built only on the already-verified ReadMemory
    /// primitive - it makes no claim that any hop is a real GTA V structure, and
    /// stops (rather than guessing) the moment a read fails.
    /// </summary>
    public static class PointerChainResolver
    {
        public static List<PointerHop> Resolve(ulong baseAddress, IReadOnlyList<long> offsets, Func<ulong, int, byte[]?> readMemory)
        {
            if (readMemory == null)
                throw new ArgumentNullException(nameof(readMemory));

            List<PointerHop> hops = new();
            ulong current = baseAddress;

            foreach (long offset in offsets)
            {
                byte[]? bytes = readMemory(current, 8);
                if (bytes == null || bytes.Length < 8)
                    break;

                ulong pointerValue = BitConverter.ToUInt64(bytes, 0);
                PointerHop hop = new() { Address = current, PointerValue = pointerValue, OffsetApplied = offset };
                hops.Add(hop);
                current = hop.NextAddress;
            }

            return hops;
        }

        /// <summary>Parses "0x10,-0x8,20" style comma-separated signed hex/decimal offsets.</summary>
        public static bool TryParseOffsets(string? text, out List<long> offsets)
        {
            offsets = new List<long>();
            if (string.IsNullOrWhiteSpace(text))
                return true; // empty chain is valid - zero hops

            foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                bool negative = part.StartsWith('-');
                string magnitude = negative ? part[1..] : part;

                long value;
                if (magnitude.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    if (!long.TryParse(magnitude[2..], System.Globalization.NumberStyles.HexNumber, null, out value))
                        return false;
                }
                else if (!long.TryParse(magnitude, out value))
                {
                    return false;
                }

                offsets.Add(negative ? -value : value);
            }

            return true;
        }
    }
}
