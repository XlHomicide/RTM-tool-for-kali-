using System;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    /// <summary>The numeric interpretations offered when inspecting a raw memory buffer. Not tied to any GTA V structure - purely a byte-decoding choice the investigator makes.</summary>
    public enum MemoryValueType
    {
        Int16,
        UInt16,
        Int32,
        UInt32,
        Int64,
        UInt64,
        Single,
        Double,
    }

    /// <summary>Decodes/compares raw bytes as a chosen <see cref="MemoryValueType"/>. Pure, offline logic - no console involved - so it is fully testable without hardware.</summary>
    public static class MemoryValueCodec
    {
        private const decimal FloatEpsilon = 0.0001m;

        public static int SizeOf(MemoryValueType type) => type switch
        {
            MemoryValueType.Int16 or MemoryValueType.UInt16 => 2,
            MemoryValueType.Int32 or MemoryValueType.UInt32 or MemoryValueType.Single => 4,
            MemoryValueType.Int64 or MemoryValueType.UInt64 or MemoryValueType.Double => 8,
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

        public static bool TryRead(byte[] buffer, int offset, MemoryValueType type, out decimal value)
        {
            int size = SizeOf(type);
            if (offset < 0 || offset + size > buffer.Length)
            {
                value = default;
                return false;
            }

            value = type switch
            {
                MemoryValueType.Int16 => BitConverter.ToInt16(buffer, offset),
                MemoryValueType.UInt16 => BitConverter.ToUInt16(buffer, offset),
                MemoryValueType.Int32 => BitConverter.ToInt32(buffer, offset),
                MemoryValueType.UInt32 => BitConverter.ToUInt32(buffer, offset),
                MemoryValueType.Int64 => BitConverter.ToInt64(buffer, offset),
                MemoryValueType.UInt64 => BitConverter.ToUInt64(buffer, offset),
                MemoryValueType.Single => (decimal)BitConverter.ToSingle(buffer, offset),
                MemoryValueType.Double => (decimal)BitConverter.ToDouble(buffer, offset),
                _ => throw new ArgumentOutOfRangeException(nameof(type)),
            };
            return true;
        }

        /// <summary>Exact for integer types; within a small epsilon for Single/Double, since their binary form can differ slightly between reads of logically "the same" value.</summary>
        public static bool ValuesEqual(decimal a, decimal b, MemoryValueType type) =>
            type is MemoryValueType.Single or MemoryValueType.Double
                ? Math.Abs(a - b) < FloatEpsilon
                : a == b;

        public static bool TryParse(string text, MemoryValueType type, out decimal value) =>
            decimal.TryParse(text, out value);
    }
}
