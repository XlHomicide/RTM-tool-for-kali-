using System;
using System.Collections.Generic;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    public sealed class WatchlistSample
    {
        public DateTime CapturedUtc { get; set; } = DateTime.UtcNow;
        public decimal Value { get; set; }
    }

    /// <summary>
    /// A single address the user is keeping an eye on. Separate from <see cref="AddressBookEntry"/>:
    /// the address book is a research journal (one confidence rating, free-form notes), while a
    /// watchlist entry is a live-polled value with a running history - the two can describe the same
    /// address for different purposes.
    /// </summary>
    public sealed class WatchlistEntry
    {
        public string Label { get; set; } = string.Empty;
        public string AddressHex { get; set; } = string.Empty;
        public MemoryValueType ValueType { get; set; } = MemoryValueType.Int32;
        public string Category { get; set; } = "Uncategorized";
        public List<WatchlistSample> History { get; set; } = new();

        public bool TryGetAddress(out ulong address) => HexAddress.TryParse(AddressHex, out address);

        /// <summary>Appends a sample, keeping only the most recent <paramref name="maxHistory"/> entries.</summary>
        public void AddSample(decimal value, int maxHistory = 50)
        {
            History.Add(new WatchlistSample { Value = value });
            if (History.Count > maxHistory)
                History.RemoveRange(0, History.Count - maxHistory);
        }
    }
}
