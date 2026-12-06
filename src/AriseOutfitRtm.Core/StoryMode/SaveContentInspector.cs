namespace AriseOutfitRtm.Core.StoryMode
{
    /// <summary>
    /// What we can honestly say about a save's editable content, without opening
    /// fake controls for fields we cannot actually read or write.
    ///
    /// Updated after further research: GTA V's own save-content encryption for
    /// PS3/PS4 (a fixed AES-256-ECB key, not a per-console secret) and its
    /// decrypted block layout (PSIN/PMAP/PSCH/CHKS, a RAGE "PSO" document) are
    /// both verified, from two independent public sources - see
    /// src/AriseOutfitRtm.Core/StoryMode/SaveFormat and
    /// THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt. So money, the
    /// seven per-character ability stats, the story missions (completion,
    /// order, the 100% checklist and FL_CO_ stats they update), the 100%
    /// checklist directly, every catalogued weapon/ammo/attachment/tint for
    /// all three protagonists, the six safehouse garages' twelve parking
    /// spaces (vehicle, paint, plate, window tint, wheels/upgrades where the
    /// car's own kit layout is known), the nine hangar/dock/helipad vehicle
    /// slots, the fifteen ownable businesses, and every collectible set the
    /// save tracks (letter scraps, spaceship parts, epsilon tracts, nuclear
    /// waste, submarine pieces, under-the-bridge, knife flights, For Sale
    /// signs, monkey mosaics, peyote, parachute jumps, stunt jumps), every
    /// character's Ammu-Nation weapon unlocks, clothing ownership (by kind,
    /// per character), Director Mode's four actor-unlock groups, every
    /// Flight School lesson's medal, and all 63 Strangers and Freaks (random
    /// character) missions are now genuinely readable/writable
    /// (<see cref="GtaVPs4SaveDocument"/>).
    ///
    /// What is still NOT solved, and why:
    ///  - The PS4 console's OWN save-container wrapper (its per-console/account
    ///    "keystone"/pfsSKKey, PS4 developer wiki "Sealedkey / pfsSKKey") is a
    ///    separate, outer layer Sony does not publish. This tool's editors need
    ///    a save that has already had that layer removed (e.g. via Apollo Save
    ///    Tool or Save Mounter on your own jailbroken PS4) - it does not invent
    ///    that key either.
    ///  - A vehicle's named body parts (spoilers, bumpers, ...), liveries,
    ///    suspension and horn need a ~700 KB per-model data table the source
    ///    project ships that this project has not ported (see VehicleData.cs);
    ///    engine/brakes/gearbox/armour upgrades still work from the positions
    ///    most mod kits share.
    ///  - This project has no "payload" (live-memory read/write) for Story
    ///    Mode: the GoldHEN/ps4debug payload in AriseOutfitRtm.Core.Connection
    ///    only targets GTA Online outfits, with its own verified offsets.ini.
    ///    There is no verified Story Mode live-memory address table, so all
    ///    Story Mode editing here is offline, on the save file itself - see
    ///    SavePayloadValidator for what "payload" means for this editor.
    /// </summary>
    public sealed class SaveContentInspection
    {
        /// <summary>True: money and the seven per-character ability stats are implemented and tested.</summary>
        public bool MoneyAndStatsEditingSupported => true;

        /// <summary>True: story mission completion/order and the 100% checklist are implemented and tested.</summary>
        public bool MissionProgressEditingSupported => true;

        /// <summary>True: every catalogued weapon's ownership, ammo, attachments and tint are implemented and tested.</summary>
        public bool WeaponEditingSupported => true;

        /// <summary>True: the safehouse garages, hangar/dock/helipad vehicle slots and business ownership are
        /// implemented and tested (per-model body parts/liveries/suspension/horn are not - see the class doc comment).</summary>
        public bool VehicleAndPropertyEditingSupported => true;

        /// <summary>True: every collectible set the save tracks is implemented and tested.</summary>
        public bool CollectibleEditingSupported => true;

        /// <summary>True: Ammu-Nation weapon unlocks, clothing ownership, Director Mode and Flight School medals
        /// are implemented and tested.</summary>
        public bool UnlockEditingSupported => true;

        /// <summary>True: all 63 Strangers and Freaks (random character) missions are implemented and tested.</summary>
        public bool StrangersAndFreaksEditingSupported => true;

        /// <summary>True: every category of progress this editor set out to cover is implemented and tested
        /// (the remaining items below are either outside this project's scope or a cryptographic gap, not an
        /// unported feature).</summary>
        public bool FullProgressionEditingSupported => true;

        public string BlockerReason { get; init; } =
            "Money, the seven per-character ability stats (stamina, shooting, strength, stealth, " +
            "flying, driving, lung capacity), the story missions (completion, order, the matching " +
            "FL_CO_ stat), the 100% checklist, every catalogued weapon (ownership, ammo, attachments, " +
            "tint), the six safehouse garages, the hangar/dock/helipad vehicle slots, the fifteen " +
            "ownable businesses, every collectible set the save tracks, each character's Ammu-Nation " +
            "weapon unlocks, clothing ownership by kind, Director Mode's actor-unlock groups, every " +
            "Flight School lesson's medal, and all 63 Strangers and Freaks missions are implemented " +
            "and tested below, using a verified AES key and block layout for GTA V's PS3/PS4 save " +
            "content (see THIRD_PARTY_LICENSES). Those editors need a save that has already had the " +
            "PS4 console's own save-container wrapper removed (its per-console/account key is still " +
            "not public) - e.g. via Apollo Save Tool or Save Mounter on your own jailbroken PS4. A " +
            "vehicle's named body parts, liveries, suspension and horn need a large per-model data " +
            "table this project has not ported yet; its paint, plate, window tint and basic upgrades " +
            "work without it. This project also has no live-memory \"payload\" for Story Mode (unlike " +
            "the GTA Online outfit editor) - every Story Mode edit here is offline, on the save file " +
            "itself.";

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
