using System;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    /// <summary>How sure the investigator is that this address holds what its label claims - never set by this tool, only by the person recording the finding.</summary>
    public enum AddressConfidence
    {
        /// <summary>A candidate from a search/diff - nothing has confirmed it yet.</summary>
        Unconfirmed,
        /// <summary>Behaves as expected across more than one test, but not fully confirmed in-game.</summary>
        Likely,
        /// <summary>Verified: writing to it produced the expected, observed in-game effect.</summary>
        Confirmed,
    }

    /// <summary>
    /// One entry in the local, offline Story Mode address research journal. This is
    /// deliberately separate from `profile/offsets.ini` (the Outfit system's verified,
    /// ship-with-the-app offset table): nothing here is trusted or used to write memory
    /// automatically. It only records what the user found, so findings aren't lost
    /// between sessions and can be organized/reviewed before anyone decides to trust one.
    /// </summary>
    public sealed class AddressBookEntry
    {
        public string Label { get; set; } = string.Empty;
        public string AddressHex { get; set; } = string.Empty;
        public MemoryValueType ValueType { get; set; } = MemoryValueType.Int32;
        public string GameVersion { get; set; } = string.Empty;
        public string TitleId { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public AddressConfidence Confidence { get; set; } = AddressConfidence.Unconfirmed;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        public bool TryGetAddress(out ulong address)
        {
            string text = AddressHex.Trim();
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                text = text[2..];
            return ulong.TryParse(text, System.Globalization.NumberStyles.HexNumber, null, out address);
        }
    }
}
