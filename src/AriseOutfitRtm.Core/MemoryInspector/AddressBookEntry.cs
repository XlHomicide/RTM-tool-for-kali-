using System;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    /// <summary>
    /// How sure the investigator is that this address holds what its label claims -
    /// never set by this tool, only by the person recording the finding. Ordered from
    /// least to most sure; "Incompatible" means a write/read was tried and the address
    /// did not behave as expected on this game version/firmware.
    /// </summary>
    public enum AddressConfidence
    {
        /// <summary>A raw candidate from a search/diff - nothing has looked at it yet.</summary>
        Unconfirmed,
        /// <summary>Looks plausible (e.g. survived more than one scan narrowing) but untested.</summary>
        Candidate,
        /// <summary>A read or write was attempted and observed, but the result is not yet conclusive.</summary>
        Tested,
        /// <summary>Verified: writing to it produced the expected, observed in-game effect.</summary>
        Verified,
        /// <summary>Tried and found not to behave as expected - kept as a record of what NOT to try again.</summary>
        Incompatible,
    }

    /// <summary>
    /// One entry in the local, offline Story Mode address research database. This is
    /// deliberately separate from `profile/offsets.ini` (the Outfit system's verified,
    /// ship-with-the-app offset table): nothing here is trusted or used to write memory
    /// automatically. It only records what the user found, so findings aren't lost
    /// between sessions and can be organized/reviewed before anyone decides to trust one.
    /// Also doubles as a pointer-chain record when <see cref="BaseAddressHex"/> is set -
    /// see Pointer Investigation in the Memory Inspector.
    /// </summary>
    public sealed class AddressBookEntry
    {
        public string Label { get; set; } = string.Empty;
        public string GameTitle { get; set; } = "Grand Theft Auto V";
        public string TitleId { get; set; } = string.Empty;
        public string GameVersion { get; set; } = string.Empty;
        public string Region { get; set; } = string.Empty;
        public string FirmwareCompatibility { get; set; } = string.Empty;

        public string AddressHex { get; set; } = string.Empty;
        public MemoryValueType ValueType { get; set; } = MemoryValueType.Int32;
        public string Description { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public string Evidence { get; set; } = string.Empty;
        public AddressConfidence Confidence { get; set; } = AddressConfidence.Unconfirmed;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>Set only for a pointer-chain finding (see Pointer Investigation): the chain's starting address.</summary>
        public string BaseAddressHex { get; set; } = string.Empty;
        /// <summary>Comma-separated signed hex/decimal offsets applied at each hop, e.g. "0x10,-0x8,0x20". Empty for a plain (non-pointer) address.</summary>
        public string PointerOffsets { get; set; } = string.Empty;

        public bool IsPointerChain => !string.IsNullOrWhiteSpace(BaseAddressHex);

        public bool TryGetAddress(out ulong address) => HexAddress.TryParse(AddressHex, out address);
    }
}
