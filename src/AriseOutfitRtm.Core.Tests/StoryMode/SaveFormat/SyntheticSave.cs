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

            List<string> int32Names = new(RequiredInt32Stats);
            for (int i = 0; i < 10; i++)
                int32Names.Add($"PADDING_INT_STAT_{i}");

            List<string> floatNames = new() { "TOTAL_PROGRESS_MADE" };
            for (int i = 0; i < 20; i++)
                floatNames.Add($"PADDING_FLOAT_STAT_{i}");

            List<string> uint64Names = new() { "SP0_TOTAL_PLAYING_TIME", "SP1_TOTAL_PLAYING_TIME", "SP2_TOTAL_PLAYING_TIME" };
            for (int i = 0; i < 15; i++)
                uint64Names.Add($"PADDING_U64_STAT_{i}");

            byte[] int32Table = BuildTable(int32Names, 8, (name, span) =>
                BinaryPrimitives.WriteInt32BigEndian(span, int32Overrides.TryGetValue(name, out int v) ? v : StableSeedInt(name)));

            byte[] floatTable = BuildTable(floatNames, 8, (name, span) =>
                BinaryPrimitives.WriteSingleBigEndian(span, name == "TOTAL_PROGRESS_MADE" ? 42.5f : StableSeedInt(name) % 100));

            byte[] uint64Table = BuildTable(uint64Names, 12, (name, span) =>
                BinaryPrimitives.WriteUInt64BigEndian(span, (ulong)(uint)StableSeedInt(name) * 1000UL));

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
        public static readonly int ScriptDataRegionLength = WeaponsRegionOffset + WeaponsRegionLength;

        // Arbitrary, internally-consistent schema/struct type hashes - not real game hashes, just unique ids
        // this synthetic schema uses to cross-reference its own struct definitions.
        private const uint R0Hash = 0x10000001, R1Hash = 0x10000002, R2Hash = 0x10000003, R3Hash = 0x10000004,
            TableHash = 0x10000005, EntryHash = 0x10000006, FlowHash = 0x10000007, RecordHash = 0x10000008,
            CounterHash = 0x10000009, WeaponsHash = 0x1000000A, CharacterHash = 0x1000000B,
            BaseWeaponTableHash = 0x1000000C, DlcWeaponTableHash = 0x1000000D;

        // Field name hashes StoryMissions.cs / Checklist.cs look for; must match those exactly.
        private const uint G1 = 0x4B041FD7, G2 = 0x77714C97, G3 = 0x412DDFE6; // CompletionOrder.ScriptDataPath
        private const uint TableField = 0x1A341F71, LabelField = 0x2D4B9B3A, WeightField = 0x8EF72701,
            CompletedField = 0x11782F19, CategoryField = 0xEB5686E6; // Checklist.cs
        private const uint FlowField = 0x2FC0B451, RecordsField = 0x739B7568, CounterStructField = 0x83B9CA30,
            CounterField = 0xFAA57378; // StoryMissions.cs / CompletionOrder.cs
        private const uint ElementDescriptor = 0x100;
        private static readonly uint WeaponsField = GtaHash.JoaatExactCase("WEAPONS"); // WeaponStore.cs: pso.FindStruct("WEAPONS")
        private const uint Slot0WeaponField = 0x6DBFBC23, Slot1WeaponField = 0x7866D171; // WeaponStore.cs

        /// <summary>
        /// Builds the raw bytes of the "script save data" (g_savedGlobals) region this project's
        /// StoryMissions/Checklist code reads: 3 checklist entries (unused), 100 unplayed mission
        /// records, and a zeroed missions-completed counter. Laid out starting at offset 0 of the
        /// region this method returns; the caller places that region somewhere in PSIN and points
        /// the PSO root at it.
        /// </summary>
        private static byte[] BuildScriptDataRegion()
        {
            byte[] region = new byte[ScriptDataRegionLength];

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

            return region;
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
            BinaryPrimitives.WriteInt32BigEndian(pmap.AsSpan(20), ScriptDataRegionLength);

            (uint Hash, byte[] Body)[] structs =
            [
                (R0Hash, EncodeStructBody(4, EncodeSchemaField(G1, PsoType.Structure, 0, 0, R1Hash))),
                (R1Hash, EncodeStructBody(4, EncodeSchemaField(G2, PsoType.Structure, 0, 0, R2Hash))),
                (R2Hash, EncodeStructBody(4, EncodeSchemaField(G3, PsoType.Structure, 0, 0, R3Hash))),
                (R3Hash, EncodeStructBody(ScriptDataRegionLength,
                    EncodeSchemaField(TableField, PsoType.Structure, 0, TableRegionOffset, TableHash),
                    EncodeSchemaField(FlowField, PsoType.Structure, 0, FlowRegionOffset, FlowHash),
                    EncodeSchemaField(CounterStructField, PsoType.Structure, 0, CounterRegionOffset, CounterHash),
                    EncodeSchemaField(WeaponsField, PsoType.Structure, 0, WeaponsRegionOffset, WeaponsHash))),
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
