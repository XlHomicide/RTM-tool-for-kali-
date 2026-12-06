namespace AriseOutfitRtm.Core.StoryMode
{
    /// <summary>
    /// What we can honestly say about a save's editable content, without opening
    /// fake controls for fields we cannot actually read or write.
    ///
    /// Why character/stat/mission editing is not implemented here, sourced:
    ///  - A PS4 save export's own container encryption uses a per-console,
    ///    per-account "keystone"/pfsSKKey that Sony does not publish (PS4
    ///    developer wiki, "Sealedkey / pfsSKKey", "Savegames"). Only the console
    ///    that made the save (or its owner's extracted keystone) can decrypt it.
    ///  - Independently of that, GTA V's own save content is believed to be
    ///    encrypted by Rockstar with AES-256-ECB (reported by reverse-engineers
    ///    on psx-scene.com's "GTA V Save Game Editing" thread) - this is
    ///    unverified forum speculation, not a documented key or block layout,
    ///    unlike GTA III/VC/SA whose save formats GTAMods/GTAForums fully
    ///    document.
    /// Combined, there is no verified way to turn save bytes into real fields
    /// (cash, stats, mission progress) without inventing a key, an offset table
    /// or both - which this project's rules explicitly forbid. So this class
    /// only ever reports that blocker; it never pretends to parse content.
    /// </summary>
    public sealed class SaveContentInspection
    {
        public bool ContentEditingSupported => false;

        public string BlockerReason { get; init; } =
            "GTA V's own save content is believed to use Rockstar's AES-256-ECB encryption " +
            "(reported by reverse-engineers, never formally documented or key-verified), and a " +
            "PS4 save export is separately encrypted with a per-console/per-account key Sony does " +
            "not publish. Reading or writing cash, stats, mission progress or inventory would " +
            "require a key or field offsets nobody has verified - so this tool will not invent " +
            "them. Only file-level operations (detect, backup, restore, compare, verify) are " +
            "implemented until a verified format is found.";

        public SaveKind Kind { get; init; }
    }

    public static class SaveContentInspector
    {
        public static SaveContentInspection Inspect(SaveFileInfo save)
        {
            return new SaveContentInspection { Kind = save.Kind };
        }
    }
}
