using System;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    /// <summary>
    /// A single captured copy of a contiguous memory region, taken by the user at a
    /// point in time (via <see cref="Connection.PS4Connection.ReadMemory"/>). Purely a
    /// client-side research artifact - it is never written back, and capturing one
    /// makes no claim about what any byte in it means.
    /// </summary>
    public sealed class MemorySnapshot
    {
        public string Label { get; }
        public ulong BaseAddress { get; }
        public byte[] Data { get; }
        public DateTime CapturedAtUtc { get; }

        public MemorySnapshot(string label, ulong baseAddress, byte[] data, DateTime? capturedAtUtc = null)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            Label = label ?? string.Empty;
            BaseAddress = baseAddress;
            Data = data;
            CapturedAtUtc = capturedAtUtc ?? DateTime.UtcNow;
        }

        public ulong EndAddress => BaseAddress + (ulong)Data.Length;

        public bool CoversSameRangeAs(MemorySnapshot other) =>
            other != null && BaseAddress == other.BaseAddress && Data.Length == other.Data.Length;
    }
}
