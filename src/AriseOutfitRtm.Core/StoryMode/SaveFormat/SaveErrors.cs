using System;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    /// <summary>Integrity status of a save as loaded (checksums etc.).</summary>
    public sealed record IntegrityReport(bool IsValid, string Summary);

    /// <summary>The file is not a GTA V save, or its data is not in the layout this code expects.</summary>
    public sealed class SaveFormatException : Exception
    {
        public SaveFormatException(string message, Exception? inner = null) : base(message, inner) { }
    }
}
