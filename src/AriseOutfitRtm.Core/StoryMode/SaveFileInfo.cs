using System;

namespace AriseOutfitRtm.Core.StoryMode
{
    /// <summary>What kind of save a detected file/folder looks like, based only on its
    /// name and location on disk - never on reading or decrypting its contents.</summary>
    public enum SaveKind
    {
        Unknown,
        PcProfileSave,
        Ps4ContainerExport,
    }

    /// <summary>
    /// Real, on-disk metadata for one detected save - nothing here is invented or
    /// decrypted. Every field comes straight from the filesystem.
    /// </summary>
    public sealed class SaveFileInfo
    {
        public string FullPath { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public bool IsDirectory { get; init; }
        public long SizeBytes { get; init; }
        public DateTime LastModifiedUtc { get; init; }
        public SaveKind Kind { get; init; } = SaveKind.Unknown;
    }
}
