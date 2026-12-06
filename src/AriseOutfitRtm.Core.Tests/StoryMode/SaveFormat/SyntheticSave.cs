using System.Buffers.Binary;
using AriseOutfitRtm.Core.StoryMode.SaveFormat;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    /// <summary>
    /// Builds a small, structurally valid, entirely synthetic GTA V PS4 save for tests. This is
    /// NOT a real save and is not claimed to be one: it exists only to exercise this project's own
    /// parser/crypto code (BlockContainer, StatStore, Ps4SgtaFile, Ps4SaveCrypto) against data whose
    /// correct contents are known in advance. End-to-end testing against a genuine PS4 Story Mode
    /// save still needs to happen separately, with a real file.
    /// </summary>
    public static class SyntheticSave
    {
        /// <summary>Int32 stat names that must resolve for the money/stats editors this round implements.</summary>
        public static readonly string[] RequiredInt32Stats =
        [
            "SP0_TOTAL_CASH", "SP1_TOTAL_CASH", "SP2_TOTAL_CASH",
            "SP0_STAMINA", "SP1_STAMINA", "SP2_STAMINA",
            "SP0_SHOOTING_ABILITY", "SP1_SHOOTING_ABILITY", "SP2_SHOOTING_ABILITY",
            "FL_CO_ARM1", "FL_CO_ARM2", "FL_CO_ARM3",
        ];

        /// <summary>Builds a decrypted PSIN block containing Int32/Float/UInt64 stat tables StatStore can locate.</summary>
        public static byte[] BuildPsinBlock(IReadOnlyDictionary<string, int>? int32Overrides = null)
        {
            int32Overrides ??= new Dictionary<string, int>();

            // SP{c}_WEAP_UNLOCK_0..2 are the Ammu-Nation unlock bitsets WeaponUnlocks.cs reads (unlock numbers
            // 0-95 cover every catalogued weapon, max used number is 68).
            List<string> int32Names = new(RequiredInt32Stats) { "NUM_HIDDEN_PACKAGES_0" };
            for (int c = 0; c < 3; c++)
                for (int t = 0; t < 3; t++)
                    int32Names.Add($"SP{c}_WEAP_UNLOCK_{t}");
            for (int i = 0; i < 10; i++)
                int32Names.Add($"PADDING_INT_STAT_{i}");

            List<string> floatNames = new() { "TOTAL_PROGRESS_MADE" };
            for (int i = 0; i < 20; i++)
                floatNames.Add($"PADDING_FLOAT_STAT_{i}");

            // SP_PSTAT_BOOL0..2 cover packed-stat indexes 705-874 (PackedStatBools.First=705), which is every index
            // Collectibles.cs's 5 "Packed" kinds (LetterScraps..SubmarinePieces) use - adding just these 3 fields
            // makes all 5 resolve as available at once, since they share these same underlying 64-bit fields.
            List<string> uint64Names = new()
            {
                "SP0_TOTAL_PLAYING_TIME", "SP1_TOTAL_PLAYING_TIME", "SP2_TOTAL_PLAYING_TIME",
                "SP_PSTAT_BOOL0", "SP_PSTAT_BOOL1", "SP_PSTAT_BOOL2",
            };
            for (int i = 0; i < 15; i++)
                uint64Names.Add($"PADDING_U64_STAT_{i}");

            byte[] int32Table = BuildTable(int32Names, 8, (name, span) =>
                BinaryPrimitives.WriteInt32BigEndian(span, int32Overrides.TryGetValue(name, out int v) ? v :
                    // SP0_WEAP_UNLOCK_0 bit 1 = unlock number 1 = WEAPON_PISTOL, unlocked for Michael only.
                    name == "SP0_WEAP_UNLOCK_0" ? 0b10 :
                    name.StartsWith("SP") && name.Contains("_WEAP_UNLOCK_") ? 0 :
                    StableSeedInt(name)));

            byte[] floatTable = BuildTable(floatNames, 8, (name, span) =>
                BinaryPrimitives.WriteSingleBigEndian(span, name == "TOTAL_PROGRESS_MADE" ? 42.5f : StableSeedInt(name) % 100));

            byte[] uint64Table = BuildTable(uint64Names, 12, (name, span) =>
                BinaryPrimitives.WriteUInt64BigEndian(span, name switch
                {
                    // Bit 0 of BOOL0 is packed-stat index 705 - PackedFirst[LetterScraps] - i.e. letter scrap #1.
                    "SP_PSTAT_BOOL0" => 1UL,
                    "SP_PSTAT_BOOL1" or "SP_PSTAT_BOOL2" => 0UL,
                    _ => (ulong)(uint)StableSeedInt(name) * 1000UL,
                }));

            // A little non-matching padding between tables so the anchor-growing scan in StatStore
            // can't accidentally bleed from one table into the next.
            byte[] gap = new byte[16];
            return [.. int32Table, .. gap, .. floatTable, .. gap, .. uint64Table];
        }

        private static int StableSeedInt(string name) => (int)(GtaHash.Joaat(name) & 0x7FFFFFF);

        private static byte[] BuildTable(List<string> names, int stride, Action<string, byte[]> writeValue)
        {
            var sorted = names
                .Select(n => (Name: n, Hash: GtaHash.Joaat(n)))
                .OrderBy(e => e.Hash)
                .ToList();

            byte[] table = new byte[sorted.Count * stride];
            for (int i = 0; i < sorted.Count; i++)
            {
                Span<byte> entry = table.AsSpan(i * stride, stride);
                BinaryPrimitives.WriteUInt32BigEndian(entry, sorted[i].Hash);
                byte[] valueBuf = new byte[stride - 4];
                writeValue(sorted[i].Name, valueBuf);
                valueBuf.CopyTo(entry[4..]);
            }
            return table;
        }

        /// <summary>Wraps a PSIN payload in a minimal block container: PSIN, then CHKS with a correct checksum.</summary>
        public static byte[] BuildDecryptedBody(byte[] psinData)
        {
            byte[] psinBlock = WrapBlock("PSIN", psinData);
            byte[] chksPlaceholder = WrapBlock("CHKS", new byte[8]); // length + hash, filled in by BlockContainer.Build()
            byte[] body = [.. psinBlock, .. chksPlaceholder];

            BlockContainer container = BlockContainer.Parse(body);
            return container.Build();
        }

        private static byte[] WrapBlock(string id, byte[] data)
        {
            byte[] block = new byte[8 + data.Length];
            System.Text.Encoding.ASCII.GetBytes(id, block.AsSpan(0, 4));
            BinaryPrimitives.WriteInt32BigEndian(block.AsSpan(4), block.Length);
            data.CopyTo(block, 8);
            return block;
        }

        /// <summary>Builds a full, encrypted, on-disk PS4 save file (header + encrypted body).</summary>
        public static byte[] BuildPs4SaveFile(string title = "TEST_SAVE", IReadOnlyDictionary<string, int>? int32Overrides = null)
        {
            byte[] psin = BuildPsinBlock(int32Overrides);
            byte[] decryptedBody = BuildDecryptedBody(psin);

            Ps4SgtaFile sgta = new()
            {
                Version = 1,
                Title = title,
                Reserved = new byte[Ps4SgtaFile.ReservedBytes],
                EncryptedBody = Ps4SaveCrypto.Encrypt(decryptedBody),
            };
            return sgta.Write();
        }

        // --- PSO tree (mission records, 100% checklist) ---------------------------------------------------

        /// <summary>Checklist entries this synthetic save defines, 3 of them, mapped to ARM1/ARM2/ARM3's
        /// ChecklistIndex (0, 1, 2) via <see cref="MissionInfo"/> in StoryMissions.cs.</summary>
        public const int ChecklistEntryCount = 3, ChecklistEntryStride = 28;

        public const int MissionRecordCount = 100, MissionRecordStride = 24;

        private const int TableRegionOffset = 0;
        private static readonly int FlowRegionOffset = ChecklistEntryCount * ChecklistEntryStride;
        private static readonly int CounterRegionOffset = FlowRegionOffset + MissionRecordCount * MissionRecordStride;
        private static readonly int MissionsRegionLength = CounterRegionOffset + 4;

        // WEAPONS: 3 characters, each 2 flat slot tables (base game, DLC) of stride-5-int slots, wide enough
        // to hold every slot index WeaponCatalog.All actually uses (39 base slots, 21 DLC slots).
        public const int WeaponSlotStride = 5, BaseWeaponSlots = 39, DlcWeaponSlots = 21;
        private static readonly int BaseTableBytes = BaseWeaponSlots * WeaponSlotStride * 4;
        private static readonly int DlcTableBytes = DlcWeaponSlots * WeaponSlotStride * 4;
        private static readonly int CharacterWeaponsBytes = BaseTableBytes + DlcTableBytes;
        private static readonly int WeaponsRegionOffset = MissionsRegionLength;
        private static readonly int WeaponsRegionLength = 3 * CharacterWeaponsBytes;

        // PROPERTIES: 15 known businesses (Owner/State/Time each) plus a shared "now" timestamp - both live
        // inside g_savedGlobals (Properties.cs: CompletionOrder.ScriptData(pso)).
        public const int PropertyEntrySize = 12, PropertyCount = 15;
        private static readonly int PropertyListSize = PropertyCount * PropertyEntrySize;
        private static readonly int PropertyDataOffset = WeaponsRegionOffset + WeaponsRegionLength;
        private static readonly int PropertyDataSize = PropertyListSize + 4; // + Time field right after the list

        // Hangar/boat dock/helipad vehicle slots: the first 9 (Properties.cs: PropertyVehicleSlot), also inside
        // g_savedGlobals.
        public const int PropVehicleEntrySize = 40, PropVehicleSlotCount = 9;
        private static readonly int PropVehicleSlotsSize = PropVehicleSlotCount * PropVehicleEntrySize;
        private static readonly int VehicleDataOffset = PropertyDataOffset + PropertyDataSize;

        // COLLECTIBLES: the 5 "packed-stat" kinds (Collectibles.cs) come free once SP_PSTAT_BOOL0..2 exist in
        // PSIN (see BuildPsinBlock) - no extra g_savedGlobals space needed for those. This adds the two simplest
        // of the remaining mechanisms Collectibles.Load also reads directly out of g_savedGlobals: a single-field
        // "Flags" kind (FOR_SALE_SIGN_DESTROYED_FLAGS) and the "CountOnly" kind (STUNT_JUMPS_SAVED_STRUCT /
        // STUNT_JUMPS_iStuntJumpsCompleted). The remaining kinds (bridges/knife flights, monkey mosaics, peyote,
        // parachute jumps) use the same two mechanisms with more fields and are not separately synthesized here.
        private static readonly int CollectiblesRegionOffset = VehicleDataOffset + PropVehicleSlotsSize;
        private const int ForSaleSignsFieldSize = 4, StuntJumpsStructSize = 4;
        private static readonly int StuntJumpsOffset = CollectiblesRegionOffset + ForSaleSignsFieldSize;
        private static readonly int CollectiblesRegionLength = ForSaleSignsFieldSize + StuntJumpsStructSize;

        // WARDROBE: Unlocks.cs's Wardrobe.Load reads COMPONENTS_ARRAY -> SP0/SP1/SP2 -> one-or-more clothing-group
        // structs, each with an AVAILABLE/ACQUIRED SInt bitset. One group ("TORSO0") per character is enough to
        // exercise the real code; real saves have many more groups, all read the same way.
        private const int WardrobeGroupSize = 8, WardrobeCharacterSize = WardrobeGroupSize;
        private static readonly int ComponentsArraySize = 3 * WardrobeCharacterSize;
        private static readonly int WardrobeRegionOffset = CollectiblesRegionOffset + CollectiblesRegionLength;

        // DIRECTOR MODE: Unlocks.cs's DirectorModeUnlocks.Load reads DIRECTOR_SAVED_STRUCT's 4 bitset fields.
        private const int DirectorStructSize = 16;
        private static readonly int DirectorRegionOffset = WardrobeRegionOffset + ComponentsArraySize;

        // FLIGHT SCHOOL: Unlocks.cs's FlightSchool.Load reads PilotSchoolArray -> structPilotSchool_p1 -> 12
        // lesson structs, each with eMedal and HasPassedLesson SInt fields.
        private static readonly string[] FlightLessonFields =
        {
            "PSC_Takeoff", "PSC_Landing", "PSC_Inverted", "PSC_Knifing", "PSC_loopTheLoop", "PSC_FlyLow",
            "PSC_DaringLanding", "PSC_planeCourse", "PSC_heliCourse", "PSC_heliSpeedRun",
            "PSC_parachuteOntoTarget", "PSC_chuteOntoMovingTarg",
        };
        private const int LessonStructSize = 8;
        private static readonly int PilotSchoolP1Size = FlightLessonFields.Length * LessonStructSize;
        private static readonly int PilotSchoolArraySize = PilotSchoolP1Size;
        private static readonly int FlightRegionOffset = DirectorRegionOffset + DirectorStructSize;

        // STRANGERS AND FREAKS: StrangersAndFreaks.cs reads a 63-entry array of records (reusing the same
        // [state, done, _, order, _, score] 24-byte layout as story mission records - see RecordHash below)
        // directly off g_savedGlobals, plus a separate completed-count SInt.
        public const int StrangerRecordCount = 63;
        private static readonly int StrangersRegionOffset = FlightRegionOffset + PilotSchoolArraySize;
        private static readonly int StrangersRecordsSize = StrangerRecordCount * MissionRecordStride;
        private static readonly int StrangersCounterOffset = StrangersRegionOffset + StrangersRecordsSize;

        /// <summary>The true extent of g_savedGlobals (R3) this synthetic schema uses.</summary>
        public static readonly int ScriptDataRegionLength = StrangersCounterOffset + 4;

        // GARAGES: 6 safehouse garages x 2 parking spaces (Garages.cs). This hangs directly off the PSO root
        // (0x72194FCC), a sibling of g_savedGlobals, not inside it - so it is appended after g_savedGlobals in
        // the same underlying byte region (both ultimately sit at the same PMAP root offset; see BuildPsoSchema).
        public const int VehicleEntrySize = 110, GarageSlotCount = 2;
        private const int LookOffset = 50, LookSize = 44, PlateOffset = 98, PlateLength = 8;
        private static readonly int GarageEntrySize = 4 + GarageSlotCount * VehicleEntrySize; // id + 2 vehicle entries
        private static readonly int GarageListSize = 6 * GarageEntrySize;
        private static readonly int GarageRootOffset = ScriptDataRegionLength;

        /// <summary>Total bytes of the flat region this synthetic schema places at the PMAP root offset: it is
        /// shared, at the same base address, by R0 (the PSO root), the g_savedGlobals chain (R1/R2/R3) and the
        /// garage root - each is a different named "view" (struct type) over overlapping parts of it.</summary>
        public static readonly int TotalRegionLength = GarageRootOffset + GarageListSize;

        // Safehouse garages known to Garages.cs, in the same order as GarageSlot's own Known table, so each
        // garage entry's id below matches what Garages.Load() searches for.
        private static readonly uint[] KnownGarageIds = { 360562957, 2175093583, 3774828611, 1066626361, 4019785634, 2393745202 };

        // Arbitrary, internally-consistent schema/struct type hashes - not real game hashes, just unique ids
        // this synthetic schema uses to cross-reference its own struct definitions.
        private const uint R0Hash = 0x10000001, R1Hash = 0x10000002, R2Hash = 0x10000003, R3Hash = 0x10000004,
            TableHash = 0x10000005, EntryHash = 0x10000006, FlowHash = 0x10000007, RecordHash = 0x10000008,
            CounterHash = 0x10000009, WeaponsHash = 0x1000000A, CharacterHash = 0x1000000B,
            BaseWeaponTableHash = 0x1000000C, DlcWeaponTableHash = 0x1000000D, PropertyDataHash = 0x1000000E,
            PropertyListHash = 0x1000000F, PropertyEntryHash = 0x10000010, VehicleDataHash = 0x10000011,
            PropVehicleSlotsHash = 0x10000012, PropVehicleEntryHash = 0x10000013, GarageRootHash = 0x10000014,
            GarageListHash = 0x10000015, GarageEntryHash = 0x10000016, GarageSlotsHash = 0x10000017,
            VehicleEntryHash = 0x10000018, LookHash = 0x10000019, StuntJumpsStructHash = 0x1000001A,
            ComponentsArrayHash = 0x1000001B, WardrobeCharacterHash = 0x1000001C, WardrobeGroupHash = 0x1000001D,
            DirectorStructHash = 0x1000001E, PilotSchoolArrayHash = 0x1000001F, PilotSchoolP1Hash = 0x10000020,
            LessonHash = 0x10000021;

        // Collectibles.cs field name hashes (exact-case, computed at runtime like Properties.cs's PropertyFieldNames).
        private static readonly uint ForSaleSignsField = GtaHash.JoaatExactCase("FOR_SALE_SIGN_DESTROYED_FLAGS");
        private static readonly uint StuntJumpsStructField = GtaHash.JoaatExactCase("STUNT_JUMPS_SAVED_STRUCT");
        private static readonly uint StuntJumpsCountField = GtaHash.JoaatExactCase("STUNT_JUMPS_iStuntJumpsCompleted");

        // Unlocks.cs field name hashes (exact-case).
        private static readonly uint ComponentsArrayField = GtaHash.JoaatExactCase("COMPONENTS_ARRAY");
        private static readonly uint Torso0Field = GtaHash.JoaatExactCase("TORSO0");
        private static readonly uint AvailableField = GtaHash.JoaatExactCase("AVAILABLE");
        private static readonly uint AcquiredField = GtaHash.JoaatExactCase("ACQUIRED");
        private static readonly uint DirectorStructField = GtaHash.JoaatExactCase("DIRECTOR_SAVED_STRUCT");
        private static readonly uint StoryUnlockField = GtaHash.JoaatExactCase("BitsetCharacterStoryUnlock");
        private static readonly uint HeistUnlockField = GtaHash.JoaatExactCase("BitsetCharacterHeistUnlock");
        private static readonly uint SpecialUnlockField = GtaHash.JoaatExactCase("BitsetCharacterSpecialUnlock");
        private static readonly uint AnimalUnlockField = GtaHash.JoaatExactCase("BitsetCharacterAnimalUnlock");
        private const uint PilotSchoolArrayField = 0x93E8FC1E; // FlightSchool.cs
        private static readonly uint StructPilotSchoolP1Field = GtaHash.JoaatExactCase("structPilotSchool_p1");
        private static readonly uint EMedalField = GtaHash.JoaatExactCase("eMedal");
        private static readonly uint HasPassedLessonField = GtaHash.JoaatExactCase("HasPassedLesson");

        // StrangersAndFreaks.cs's own field hashes (literal there too, so literal here as well).
        private const uint StrangersRecordsField = 0xA2A52C6E, StrangersCounterField = 0x91D94BB8;

        // Field name hashes StoryMissions.cs / Checklist.cs look for; must match those exactly.
        private const uint G1 = 0x4B041FD7, G2 = 0x77714C97, G3 = 0x412DDFE6; // CompletionOrder.ScriptDataPath
        private const uint TableField = 0x1A341F71, LabelField = 0x2D4B9B3A, WeightField = 0x8EF72701,
            CompletedField = 0x11782F19, CategoryField = 0xEB5686E6; // Checklist.cs
        private const uint FlowField = 0x2FC0B451, RecordsField = 0x739B7568, CounterStructField = 0x83B9CA30,
            CounterField = 0xFAA57378; // StoryMissions.cs / CompletionOrder.cs
        private const uint ElementDescriptor = 0x100;
        private static readonly uint WeaponsField = GtaHash.JoaatExactCase("WEAPONS"); // WeaponStore.cs: pso.FindStruct("WEAPONS")
        private const uint Slot0WeaponField = 0x6DBFBC23, Slot1WeaponField = 0x7866D171; // WeaponStore.cs

        // Properties.cs field name hashes.
        private const uint PropertyDataField = 0x38301D26, PropertyListField = 0xD6B3AB33, PropertyOwner = 0xBE27B286,
            PropertyState = 0xAD21F043, PropertyTime = 0x9EECB4A5;
        private const uint VehicleDataField = 0x943A0A56, PropVehicleSlotsField = 0xC3630453;
        private const uint PropVehicleModel = 0x102CF7E5, PropVehiclePrimary = 0xC47A9511, PropVehicleSecondary = 0xF2CB71B2,
            PropVehiclePearl = 0x5C531690, PropVehicleWheels = 0x8EBD7B64, PropVehicleSmokeR = 0x5953387A,
            PropVehicleSmokeG = 0x419A88F1, PropVehicleSmokeB = 0xB04B6651, PropVehicleLivery = 0x2D1E0949,
            PropVehicleFlags = 0x58DC0971;

        // The 15 business field names Properties.cs looks up by exact-case hash.
        private static readonly string[] PropertyFieldNames =
        {
            "PROPERTY_TOWING_IMPOUND", "PROPERTY_TAXI_LOT", "PROPERTY_ARMS_TRAFFICKING", "PROPERTY_SONAR_COLLECTIONS",
            "PROPERTY_CAR_MOD_SHOP", "PROPERTY_CINEMA_VINEWOOD", "PROPERTY_CINEMA_DOWNTOWN", "PROPERTY_CINEMA_MORNINGWOOD",
            "PROPERTY_GOLF_CLUB", "PROPERTY_CAR_SCRAP_YARD", "PROPERTY_WEED_SHOP", "PROPERTY_BAR_TEQUILALA",
            "PROPERTY_BAR_PITCHERS", "PROPERTY_BAR_HEN_HOUSE", "PROPERTY_BAR_HOOKIES",
        };

        // Garages.cs field name hashes (vehicle entry + look).
        private const uint GarageRootField = 0x72194FCC, GarageList = 0x58DAF7C3, GarageSlots = 0x26533C8A;
        private const uint VPosX = 0xDC34682B, VPosY = 0x5D62EA92, VPosZ = 0x48A1C110, VModel = 0x55F7497A, VDirX = 0x084DB6A8,
            VDirY = 0xE86E76CE, VHealth1 = 0x4C2AA15F, VHealth2 = 0xA8F45122, VInUse = 0x6531DDC5, VInUse2 = 0x23D3A43F,
            VCount = 0x168E3FEC, VUnknown2EFC = 0x2EFCB9E1, VUnknownFB04 = 0xFB0454C0, VLook = 0xCFF74A31;
        private const uint LPrimary = 0x143A8221, LSecondary = 0x88466A37, LPearl = 0x7EEF5789, LWheels = 0x6BE0316B,
            LSmokeR = 0xE3114EBD, LSmokeG = 0xF822F8D8, LSmokeB = 0x90BCAA11, LE2E8 = 0xE2E82803, LA2E9 = 0xA2E90C68,
            L87A3 = 0x87A334CC, LTint = 0x8EA846D0;

        /// <summary>
        /// Builds the raw bytes of the "script save data" (g_savedGlobals) region this project's
        /// StoryMissions/Checklist code reads: 3 checklist entries (unused), 100 unplayed mission
        /// records, and a zeroed missions-completed counter. Laid out starting at offset 0 of the
        /// region this method returns; the caller places that region somewhere in PSIN and points
        /// the PSO root at it.
        /// </summary>
        private static byte[] BuildScriptDataRegion()
        {
            byte[] region = new byte[TotalRegionLength];

            // 3 checklist entries: label text, weight 1.0, completed=0, category=1 (Missions).
            string[] labels = ["M_ARM1", "M_ARM2", "M_ARM3"];
            for (int i = 0; i < ChecklistEntryCount; i++)
            {
                Span<byte> entry = region.AsSpan(TableRegionOffset + i * ChecklistEntryStride, ChecklistEntryStride);
                System.Text.Encoding.ASCII.GetBytes(labels[i], entry[..16]);
                BinaryPrimitives.WriteSingleBigEndian(entry[16..], 1.0f);
                BinaryPrimitives.WriteInt32BigEndian(entry[20..], 0);
                BinaryPrimitives.WriteInt32BigEndian(entry[24..], 1);
            }

            // 100 unplayed mission records: [done=0, _, _, order=-1, time=0, score=0.0].
            for (int i = 0; i < MissionRecordCount; i++)
            {
                Span<byte> rec = region.AsSpan(FlowRegionOffset + i * MissionRecordStride, MissionRecordStride);
                BinaryPrimitives.WriteInt32BigEndian(rec[0..], 0);
                BinaryPrimitives.WriteInt32BigEndian(rec[4..], 0);
                BinaryPrimitives.WriteInt32BigEndian(rec[8..], 0);
                BinaryPrimitives.WriteInt32BigEndian(rec[12..], -1);
                BinaryPrimitives.WriteInt32BigEndian(rec[16..], 0);
                BinaryPrimitives.WriteSingleBigEndian(rec[20..], 0.0f);
            }

            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(CounterRegionOffset), 0);

            // WEAPONS: all slots zeroed (not owned) except a couple of test weapons, so Owned/Give/Remove/
            // Ammo have real data to exercise. Slot layout: 5 ints [weapon hash, ammo, attachments, tint, -1].
            WriteWeaponSlot(region, WeaponsRegionOffset + 0 * CharacterWeaponsBytes, 8, "WEAPON_PISTOL", 250); // Michael, base
            WriteWeaponSlot(region, WeaponsRegionOffset + 1 * CharacterWeaponsBytes + BaseTableBytes, 1, "WEAPON_SNSPISTOL", 12); // Franklin, DLC

            // PROPERTIES: Towing Impound already bought by Franklin (its usual owner); everything else unowned.
            for (int i = 0; i < PropertyCount; i++)
            {
                int at = PropertyDataOffset + i * PropertyEntrySize;
                bool owned = i == 0;
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at), owned ? 1 : Property.NotOwned); // Owner
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 4), owned ? 5 : 0); // State
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 8), owned ? 12345 : 0); // Time
            }
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(PropertyDataOffset + PropertyListSize), 99999); // "now"

            // Hangar/dock/helipad: Trevor's Sandy Shores hangar (slot 2) already holds a Cuban 800; the rest are empty.
            for (int i = 0; i < PropVehicleSlotCount; i++)
            {
                int at = VehicleDataOffset + i * PropVehicleEntrySize;
                if (i != 2)
                    continue;
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at), unchecked((int)GtaHash.Joaat("cuban800"))); // Model
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 4), 4); // Primary
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 8), 4); // Secondary
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 12), 4); // Pearl
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 16), 156); // Wheels
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 20), 255); // SmokeR
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 24), 255); // SmokeG
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 28), 255); // SmokeB
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 32), -1); // Livery
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 36), 4194304); // Flags
            }

            // GARAGES: Michael's Rockford Hills garage, slot 1, already holds a Truffade Adder; everything else empty.
            for (int g = 0; g < KnownGarageIds.Length; g++)
            {
                int garageAt = GarageRootOffset + g * GarageEntrySize;
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(garageAt), unchecked((int)KnownGarageIds[g])); // id
                for (int s = 0; s < GarageSlotCount; s++)
                {
                    int vehicleAt = garageAt + 4 + s * VehicleEntrySize;
                    bool occupied = g == 0 && s == 0;
                    WriteVehicleEntry(region, vehicleAt, occupied);
                }
            }

            // COLLECTIBLES: For Sale signs 0 and 2 destroyed (bits 0 and 2 set); 3 of 50 stunt jumps done.
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(CollectiblesRegionOffset), 0b101);
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(StuntJumpsOffset), 3);

            // WARDROBE: one TORSO0 group per character - Michael owns 1 of 2 offered, Franklin owns both, Trevor owns none.
            WriteWardrobeGroup(region, WardrobeRegionOffset + 0 * WardrobeCharacterSize, available: 3, acquired: 1);
            WriteWardrobeGroup(region, WardrobeRegionOffset + 1 * WardrobeCharacterSize, available: 3, acquired: 3);
            WriteWardrobeGroup(region, WardrobeRegionOffset + 2 * WardrobeCharacterSize, available: 3, acquired: 0);

            // DIRECTOR MODE: nothing unlocked yet.
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(DirectorRegionOffset), 0);
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(DirectorRegionOffset + 4), 0);
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(DirectorRegionOffset + 8), 0);
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(DirectorRegionOffset + 12), 0);

            // FLIGHT SCHOOL: Takeoff already passed with a silver medal; the rest untouched.
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(FlightRegionOffset), 2); // eMedal
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(FlightRegionOffset + 4), 1); // HasPassedLesson

            // STRANGERS AND FREAKS: 63 unplayed records [state=UnplayedBits, done=0, _, order=-1, _, score=0.0];
            // none completed yet, so this does not shift the shared completion-order count story missions use.
            const int unplayedState = 0b010010;
            for (int i = 0; i < StrangerRecordCount; i++)
            {
                Span<byte> rec = region.AsSpan(StrangersRegionOffset + i * MissionRecordStride, MissionRecordStride);
                BinaryPrimitives.WriteInt32BigEndian(rec[0..], unplayedState);
                BinaryPrimitives.WriteInt32BigEndian(rec[4..], 0);
                BinaryPrimitives.WriteInt32BigEndian(rec[8..], 0);
                BinaryPrimitives.WriteInt32BigEndian(rec[12..], -1);
                BinaryPrimitives.WriteInt32BigEndian(rec[16..], 0);
                BinaryPrimitives.WriteSingleBigEndian(rec[20..], 0.0f);
            }
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(StrangersCounterOffset), 0);

            return region;
        }

        private static void WriteWardrobeGroup(byte[] region, int at, int available, int acquired)
        {
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at), available);
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 4), acquired);
        }

        private static void WriteVehicleEntry(byte[] region, int at, bool occupied)
        {
            if (occupied)
            {
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 20), unchecked((int)GtaHash.Joaat("adder"))); // Model
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 24), 1000); // Health1
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 28), 1000); // Health2
                region[at + 32] = 1; // InUse
                region[at + 33] = 1; // InUse2
                BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 38), -1); // Unknown2EFC
                System.Text.Encoding.ASCII.GetBytes("12ABC345").CopyTo(region, at + PlateOffset);
            }
            BinaryPrimitives.WriteInt32BigEndian(region.AsSpan(at + 42), -1); // UnknownFB04 (set even when cleared/empty)

            int lookAt = at + LookOffset;
            region[lookAt + 40] = 255; // window tint: factory/stock, in every slot
            BinaryPrimitives.WriteUInt16BigEndian(region.AsSpan(lookAt + 42), 65535); // mod kit: none, in every slot
            if (occupied)
            {
                region[lookAt + 27] = 4; // Primary
                region[lookAt + 28] = 4; // Secondary
                region[lookAt + 29] = 4; // Pearl
                region[lookAt + 30] = 156; // Wheels (colour)
                region[lookAt + 33] = 255; region[lookAt + 34] = 255; region[lookAt + 35] = 255; // tyre smoke
                region[lookAt + 36] = 255; // free byte Place() also sets
                region[lookAt + 41] = 7; // wheel type: Super
            }
        }

        private static void WriteWeaponSlot(byte[] region, int tableOffset, int slot, string weaponId, int ammo)
        {
            Span<byte> s = region.AsSpan(tableOffset + slot * WeaponSlotStride * 4, WeaponSlotStride * 4);
            BinaryPrimitives.WriteUInt32BigEndian(s, GtaHash.Joaat(weaponId));
            BinaryPrimitives.WriteInt32BigEndian(s[4..], ammo);
            BinaryPrimitives.WriteInt32BigEndian(s[8..], 0); // attachments
            BinaryPrimitives.WriteInt32BigEndian(s[12..], 0); // tint
            BinaryPrimitives.WriteInt32BigEndian(s[16..], -1);
        }

        /// <summary>The 12-byte PSCH field descriptors for one flat weapon slot table (a run of SInt fields, stride 5,
        /// with the two name hashes WeaponStore.cs's SlotStride scan looks for at field index 0 and 5).</summary>
        private static byte[][] BuildWeaponTableFields(int slots)
        {
            int count = slots * WeaponSlotStride;
            byte[][] fields = new byte[count][];
            for (int i = 0; i < count; i++)
            {
                uint hash = i == 0 ? Slot0WeaponField : i == WeaponSlotStride ? Slot1WeaponField : (uint)(0xD0000000 + i);
                fields[i] = EncodeSchemaField(hash, PsoType.SInt, 0, i * 4, 0);
            }
            return fields;
        }

        private static byte[] EncodeSchemaField(uint nameHash, PsoType type, byte subtype, int offset, uint reference)
        {
            byte[] f = new byte[12];
            BinaryPrimitives.WriteUInt32BigEndian(f, nameHash);
            f[4] = (byte)type;
            f[5] = (byte)((subtype & 0x3F) | (((offset >> 16) & 0x3) << 6));
            BinaryPrimitives.WriteUInt16BigEndian(f.AsSpan(6), (ushort)(offset & 0xFFFF));
            BinaryPrimitives.WriteUInt32BigEndian(f.AsSpan(8), reference);
            return f;
        }

        private static byte[] EncodeStructBody(int length, params byte[][] fields)
        {
            // Header is head(4) + length(4) + an unused word(4) = 12 bytes, then the 12-byte fields.
            byte[] body = new byte[12 + fields.Length * 12];
            BinaryPrimitives.WriteUInt32BigEndian(body, (uint)fields.Length); // head: struct marker (top byte 0) + field count
            BinaryPrimitives.WriteInt32BigEndian(body.AsSpan(4), length);
            for (int i = 0; i < fields.Length; i++)
                fields[i].CopyTo(body, 12 + i * 12);
            return body;
        }

        /// <summary>Builds the PMAP and PSCH blocks describing the script-data region at <paramref name="scriptDataBase"/>.</summary>
        private static (byte[] Pmap, byte[] Psch) BuildPsoSchema(int scriptDataBase)
        {
            byte[] pmap = new byte[8 + 16];
            BinaryPrimitives.WriteInt32BigEndian(pmap, 1); // root block id
            BinaryPrimitives.WriteUInt16BigEndian(pmap.AsSpan(4), 1); // block count
            BinaryPrimitives.WriteUInt16BigEndian(pmap.AsSpan(6), 0x7070);
            BinaryPrimitives.WriteUInt32BigEndian(pmap.AsSpan(8), R0Hash);
            BinaryPrimitives.WriteInt32BigEndian(pmap.AsSpan(12), scriptDataBase + SaveBlock.HeaderSize);
            BinaryPrimitives.WriteInt32BigEndian(pmap.AsSpan(16), 0); // unused
            BinaryPrimitives.WriteInt32BigEndian(pmap.AsSpan(20), TotalRegionLength);

            (uint Hash, byte[] Body)[] structs =
            [
                (R0Hash, EncodeStructBody(4,
                    EncodeSchemaField(G1, PsoType.Structure, 0, 0, R1Hash),
                    EncodeSchemaField(GarageRootField, PsoType.Structure, 0, GarageRootOffset, GarageRootHash))),
                (R1Hash, EncodeStructBody(4, EncodeSchemaField(G2, PsoType.Structure, 0, 0, R2Hash))),
                (R2Hash, EncodeStructBody(4, EncodeSchemaField(G3, PsoType.Structure, 0, 0, R3Hash))),
                (R3Hash, EncodeStructBody(ScriptDataRegionLength,
                    EncodeSchemaField(TableField, PsoType.Structure, 0, TableRegionOffset, TableHash),
                    EncodeSchemaField(FlowField, PsoType.Structure, 0, FlowRegionOffset, FlowHash),
                    EncodeSchemaField(CounterStructField, PsoType.Structure, 0, CounterRegionOffset, CounterHash),
                    EncodeSchemaField(WeaponsField, PsoType.Structure, 0, WeaponsRegionOffset, WeaponsHash),
                    EncodeSchemaField(PropertyDataField, PsoType.Structure, 0, PropertyDataOffset, PropertyDataHash),
                    EncodeSchemaField(VehicleDataField, PsoType.Structure, 0, VehicleDataOffset, VehicleDataHash),
                    EncodeSchemaField(ForSaleSignsField, PsoType.SInt, 0, CollectiblesRegionOffset, 0),
                    EncodeSchemaField(StuntJumpsStructField, PsoType.Structure, 0, StuntJumpsOffset, StuntJumpsStructHash),
                    EncodeSchemaField(ComponentsArrayField, PsoType.Structure, 0, WardrobeRegionOffset, ComponentsArrayHash),
                    EncodeSchemaField(DirectorStructField, PsoType.Structure, 0, DirectorRegionOffset, DirectorStructHash),
                    EncodeSchemaField(PilotSchoolArrayField, PsoType.Structure, 0, FlightRegionOffset, PilotSchoolArrayHash),
                    // Array field (fixed-size inline, reusing RecordHash's layout): reference packs the element
                    // count and the index of the element-descriptor field within this same (R3) field list - 12,
                    // since it is the field right after this one.
                    EncodeSchemaField(StrangersRecordsField, PsoType.Array, 1, StrangersRegionOffset, ((uint)StrangerRecordCount << 16) | 12),
                    EncodeSchemaField(ElementDescriptor, PsoType.Structure, 0, 0, RecordHash),
                    EncodeSchemaField(StrangersCounterField, PsoType.SInt, 0, StrangersCounterOffset, 0))),
                (TableHash, EncodeStructBody(ChecklistEntryCount * ChecklistEntryStride, Enumerable.Range(0, ChecklistEntryCount)
                    .Select(i => EncodeSchemaField((uint)(0xAAAA0000 + i), PsoType.Structure, 0, i * ChecklistEntryStride, EntryHash))
                    .ToArray())),
                (EntryHash, EncodeStructBody(ChecklistEntryStride,
                    EncodeSchemaField(LabelField, PsoType.UByte, 0, 0, 0),
                    EncodeSchemaField(WeightField, PsoType.Float, 0, 16, 0),
                    EncodeSchemaField(CompletedField, PsoType.SInt, 0, 20, 0),
                    EncodeSchemaField(CategoryField, PsoType.SInt, 0, 24, 0))),
                // Array field (fixed-size inline): reference packs (element count << 16 | index of the
                // element-descriptor field within this struct's own field list, which is 1 here).
                (FlowHash, EncodeStructBody(MissionRecordCount * MissionRecordStride,
                    EncodeSchemaField(RecordsField, PsoType.Array, 1, 0, ((uint)MissionRecordCount << 16) | 1),
                    EncodeSchemaField(ElementDescriptor, PsoType.Structure, 0, 0, RecordHash))),
                (RecordHash, EncodeStructBody(MissionRecordStride,
                    EncodeSchemaField(0xBBBB0000, PsoType.SInt, 0, 0, 0),
                    EncodeSchemaField(0xBBBB0001, PsoType.SInt, 0, 4, 0),
                    EncodeSchemaField(0xBBBB0002, PsoType.SInt, 0, 8, 0),
                    EncodeSchemaField(0xBBBB0003, PsoType.SInt, 0, 12, 0),
                    EncodeSchemaField(0xBBBB0004, PsoType.SInt, 0, 16, 0),
                    EncodeSchemaField(0xBBBB0005, PsoType.Float, 0, 20, 0))),
                (CounterHash, EncodeStructBody(4, EncodeSchemaField(CounterField, PsoType.SInt, 0, 0, 0))),
                (WeaponsHash, EncodeStructBody(3 * CharacterWeaponsBytes, Enumerable.Range(0, 3)
                    .Select(c => EncodeSchemaField((uint)(0xCCCC0000 + c), PsoType.Structure, 0, c * CharacterWeaponsBytes, CharacterHash))
                    .ToArray())),
                (CharacterHash, EncodeStructBody(CharacterWeaponsBytes,
                    EncodeSchemaField(0xCCCC1000, PsoType.Structure, 0, 0, BaseWeaponTableHash),
                    EncodeSchemaField(0xCCCC1001, PsoType.Structure, 0, BaseTableBytes, DlcWeaponTableHash))),
                (BaseWeaponTableHash, EncodeStructBody(BaseTableBytes, BuildWeaponTableFields(BaseWeaponSlots))),
                (DlcWeaponTableHash, EncodeStructBody(DlcTableBytes, BuildWeaponTableFields(DlcWeaponSlots))),

                (PropertyDataHash, EncodeStructBody(PropertyDataSize,
                    EncodeSchemaField(PropertyListField, PsoType.Structure, 0, 0, PropertyListHash),
                    EncodeSchemaField(PropertyTime, PsoType.SInt, 0, PropertyListSize, 0))),
                (PropertyListHash, EncodeStructBody(PropertyListSize, Enumerable.Range(0, PropertyCount)
                    .Select(i => EncodeSchemaField(GtaHash.JoaatExactCase(PropertyFieldNames[i]), PsoType.Structure, 0,
                        i * PropertyEntrySize, PropertyEntryHash))
                    .ToArray())),
                (PropertyEntryHash, EncodeStructBody(PropertyEntrySize,
                    EncodeSchemaField(PropertyOwner, PsoType.SInt, 0, 0, 0),
                    EncodeSchemaField(PropertyState, PsoType.SInt, 0, 4, 0),
                    EncodeSchemaField(PropertyTime, PsoType.SInt, 0, 8, 0))),

                (VehicleDataHash, EncodeStructBody(PropVehicleSlotsSize,
                    EncodeSchemaField(PropVehicleSlotsField, PsoType.Structure, 0, 0, PropVehicleSlotsHash))),
                (PropVehicleSlotsHash, EncodeStructBody(PropVehicleSlotsSize, Enumerable.Range(0, PropVehicleSlotCount)
                    .Select(i => EncodeSchemaField((uint)(0xE0000000 + i), PsoType.Structure, 0, i * PropVehicleEntrySize, PropVehicleEntryHash))
                    .ToArray())),
                (PropVehicleEntryHash, EncodeStructBody(PropVehicleEntrySize,
                    EncodeSchemaField(PropVehicleModel, PsoType.SInt, 0, 0, 0),
                    EncodeSchemaField(PropVehiclePrimary, PsoType.SInt, 0, 4, 0),
                    EncodeSchemaField(PropVehicleSecondary, PsoType.SInt, 0, 8, 0),
                    EncodeSchemaField(PropVehiclePearl, PsoType.SInt, 0, 12, 0),
                    EncodeSchemaField(PropVehicleWheels, PsoType.SInt, 0, 16, 0),
                    EncodeSchemaField(PropVehicleSmokeR, PsoType.SInt, 0, 20, 0),
                    EncodeSchemaField(PropVehicleSmokeG, PsoType.SInt, 0, 24, 0),
                    EncodeSchemaField(PropVehicleSmokeB, PsoType.SInt, 0, 28, 0),
                    EncodeSchemaField(PropVehicleLivery, PsoType.SInt, 0, 32, 0),
                    EncodeSchemaField(PropVehicleFlags, PsoType.SInt, 0, 36, 0))),

                (GarageRootHash, EncodeStructBody(GarageListSize, EncodeSchemaField(GarageList, PsoType.Structure, 0, 0, GarageListHash))),
                (GarageListHash, EncodeStructBody(GarageListSize, Enumerable.Range(0, KnownGarageIds.Length)
                    .Select(i => EncodeSchemaField((uint)(0xE1000000 + i), PsoType.Structure, 0, i * GarageEntrySize, GarageEntryHash))
                    .ToArray())),
                (GarageEntryHash, EncodeStructBody(GarageEntrySize,
                    EncodeSchemaField(0xE2000000, PsoType.SInt, 0, 0, 0),
                    EncodeSchemaField(GarageSlots, PsoType.Structure, 0, 4, GarageSlotsHash))),
                (GarageSlotsHash, EncodeStructBody(GarageSlotCount * VehicleEntrySize,
                    EncodeSchemaField(0xE3000000, PsoType.Structure, 0, 0, VehicleEntryHash),
                    EncodeSchemaField(0xE3000001, PsoType.Structure, 0, VehicleEntrySize, VehicleEntryHash))),
                (VehicleEntryHash, EncodeStructBody(VehicleEntrySize,
                    EncodeSchemaField(VPosX, PsoType.Float, 0, 0, 0),
                    EncodeSchemaField(VPosY, PsoType.Float, 0, 4, 0),
                    EncodeSchemaField(VPosZ, PsoType.Float, 0, 8, 0),
                    EncodeSchemaField(VDirX, PsoType.SInt, 0, 12, 0),
                    EncodeSchemaField(VDirY, PsoType.SInt, 0, 16, 0),
                    EncodeSchemaField(VModel, PsoType.SInt, 0, 20, 0),
                    EncodeSchemaField(VHealth1, PsoType.SInt, 0, 24, 0),
                    EncodeSchemaField(VHealth2, PsoType.SInt, 0, 28, 0),
                    EncodeSchemaField(VInUse, PsoType.Bool, 0, 32, 0),
                    EncodeSchemaField(VInUse2, PsoType.Bool, 0, 33, 0),
                    EncodeSchemaField(VCount, PsoType.SInt, 0, 34, 0),
                    EncodeSchemaField(VUnknown2EFC, PsoType.SInt, 0, 38, 0),
                    EncodeSchemaField(VUnknownFB04, PsoType.SInt, 0, 42, 0),
                    EncodeSchemaField(VLook, PsoType.Structure, 0, LookOffset, LookHash))),
                (LookHash, EncodeStructBody(LookSize,
                    EncodeSchemaField(LPrimary, PsoType.UByte, 0, 27, 0),
                    EncodeSchemaField(LSecondary, PsoType.UByte, 0, 28, 0),
                    EncodeSchemaField(LPearl, PsoType.UByte, 0, 29, 0),
                    EncodeSchemaField(LWheels, PsoType.UByte, 0, 30, 0),
                    EncodeSchemaField(LSmokeR, PsoType.UByte, 0, 33, 0),
                    EncodeSchemaField(LSmokeG, PsoType.UByte, 0, 34, 0),
                    EncodeSchemaField(LSmokeB, PsoType.UByte, 0, 35, 0),
                    EncodeSchemaField(LE2E8, PsoType.UByte, 0, 36, 0),
                    EncodeSchemaField(LTint, PsoType.UByte, 0, 40, 0),
                    EncodeSchemaField(LA2E9, PsoType.UByte, 0, 41, 0),
                    EncodeSchemaField(L87A3, PsoType.UShort, 0, 42, 0))),
                (StuntJumpsStructHash, EncodeStructBody(StuntJumpsStructSize,
                    EncodeSchemaField(StuntJumpsCountField, PsoType.SInt, 0, 0, 0))),
                (ComponentsArrayHash, EncodeStructBody(ComponentsArraySize,
                    EncodeSchemaField(GtaHash.JoaatExactCase("SP0"), PsoType.Structure, 0, 0 * WardrobeCharacterSize, WardrobeCharacterHash),
                    EncodeSchemaField(GtaHash.JoaatExactCase("SP1"), PsoType.Structure, 0, 1 * WardrobeCharacterSize, WardrobeCharacterHash),
                    EncodeSchemaField(GtaHash.JoaatExactCase("SP2"), PsoType.Structure, 0, 2 * WardrobeCharacterSize, WardrobeCharacterHash))),
                (WardrobeCharacterHash, EncodeStructBody(WardrobeCharacterSize,
                    EncodeSchemaField(Torso0Field, PsoType.Structure, 0, 0, WardrobeGroupHash))),
                (WardrobeGroupHash, EncodeStructBody(WardrobeGroupSize,
                    EncodeSchemaField(AvailableField, PsoType.SInt, 0, 0, 0),
                    EncodeSchemaField(AcquiredField, PsoType.SInt, 0, 4, 0))),
                (DirectorStructHash, EncodeStructBody(DirectorStructSize,
                    EncodeSchemaField(StoryUnlockField, PsoType.SInt, 0, 0, 0),
                    EncodeSchemaField(HeistUnlockField, PsoType.SInt, 0, 4, 0),
                    EncodeSchemaField(SpecialUnlockField, PsoType.SInt, 0, 8, 0),
                    EncodeSchemaField(AnimalUnlockField, PsoType.SInt, 0, 12, 0))),
                (PilotSchoolArrayHash, EncodeStructBody(PilotSchoolArraySize,
                    EncodeSchemaField(StructPilotSchoolP1Field, PsoType.Structure, 0, 0, PilotSchoolP1Hash))),
                (PilotSchoolP1Hash, EncodeStructBody(PilotSchoolP1Size, Enumerable.Range(0, FlightLessonFields.Length)
                    .Select(i => EncodeSchemaField(GtaHash.JoaatExactCase(FlightLessonFields[i]), PsoType.Structure, 0, i * LessonStructSize, LessonHash))
                    .ToArray())),
                (LessonHash, EncodeStructBody(LessonStructSize,
                    EncodeSchemaField(EMedalField, PsoType.SInt, 0, 0, 0),
                    EncodeSchemaField(HasPassedLessonField, PsoType.SInt, 0, 4, 0))),
            ];

            int indexSize = 4 + structs.Length * 8;
            int cursor = indexSize;
            int[] bodyOffsets = new int[structs.Length];
            for (int i = 0; i < structs.Length; i++)
            {
                bodyOffsets[i] = cursor;
                cursor += structs[i].Body.Length;
            }
            byte[] psch = new byte[cursor];
            BinaryPrimitives.WriteInt32BigEndian(psch, structs.Length);
            for (int i = 0; i < structs.Length; i++)
            {
                BinaryPrimitives.WriteUInt32BigEndian(psch.AsSpan(4 + i * 8), structs[i].Hash);
                BinaryPrimitives.WriteInt32BigEndian(psch.AsSpan(8 + i * 8), bodyOffsets[i] + SaveBlock.HeaderSize);
                structs[i].Body.CopyTo(psch, bodyOffsets[i]);
            }
            return (pmap, psch);
        }

        /// <summary>
        /// Builds a decrypted body with PSIN (stat tables + the script-data region), PMAP and PSCH
        /// (so <see cref="PsoDocument.Load"/>, <see cref="StoryMissions"/> and <see cref="Checklist"/>
        /// can be exercised), and CHKS.
        /// </summary>
        public static byte[] BuildDecryptedBodyWithScriptData(IReadOnlyDictionary<string, int>? int32Overrides = null)
        {
            byte[] statsPart = BuildPsinBlock(int32Overrides);
            byte[] gap = new byte[16];
            int scriptDataBase = statsPart.Length + gap.Length;
            byte[] scriptData = BuildScriptDataRegion();
            byte[] psin = [.. statsPart, .. gap, .. scriptData];

            (byte[] pmap, byte[] psch) = BuildPsoSchema(scriptDataBase);

            byte[] body = [.. WrapBlock("PSIN", psin), .. WrapBlock("PMAP", pmap), .. WrapBlock("PSCH", psch),
                .. WrapBlock("CHKS", new byte[8])];
            return BlockContainer.Parse(body).Build();
        }

        /// <summary>Builds a full, encrypted, on-disk PS4 save file whose PSO tree includes mission
        /// records and a 3-entry 100% checklist, in addition to the stat tables <see cref="BuildPs4SaveFile"/> has.</summary>
        public static byte[] BuildPs4SaveFileWithMissions(string title = "TEST_SAVE", IReadOnlyDictionary<string, int>? int32Overrides = null)
        {
            byte[] decryptedBody = BuildDecryptedBodyWithScriptData(int32Overrides);
            Ps4SgtaFile sgta = new()
            {
                Version = 1,
                Title = title,
                Reserved = new byte[Ps4SgtaFile.ReservedBytes],
                EncryptedBody = Ps4SaveCrypto.Encrypt(decryptedBody),
            };
            return sgta.Write();
        }
    }
}
