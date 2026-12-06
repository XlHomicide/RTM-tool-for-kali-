using System;
using System.Collections.Generic;
using System.IO;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    /// <summary>
    /// A decrypted, editable GTA V PS4 Story Mode save. Combines the PS4 header/crypto
    /// (<see cref="Ps4SgtaFile"/>, <see cref="Ps4SaveCrypto"/>) with the block container and
    /// stat tables shared with the PC format (<see cref="BlockContainer"/>, <see cref="StatStore"/>).
    /// This project's own orchestration code; see the individual files for what is a direct
    /// port of third-party, publicly documented logic vs. new glue code.
    /// </summary>
    public sealed class GtaVPs4SaveDocument
    {
        private readonly Ps4SgtaFile file;

        private GtaVPs4SaveDocument(string path, Ps4SgtaFile file, BlockContainer body)
        {
            FilePath = path;
            this.file = file;
            Body = body;
            Integrity = body.Verify();
        }

        public string FilePath { get; private set; }
        public BlockContainer Body { get; }
        public IntegrityReport Integrity { get; }

        private StatStore? stats;

        /// <summary>Stat tables in PSIN (cash, abilities, totals); edits write straight into the block.</summary>
        public StatStore Stats => stats ??= StatStore.Load(Body);

        private PsoDocument? pso;

        /// <summary>The whole save as a PSO tree (script save data, missions, checklist, ...); shares PSIN with <see cref="Stats"/>.</summary>
        public PsoDocument Pso => pso ??= PsoDocument.Load(Body);

        private Checklist? checklist;

        /// <summary>The 100% checklist; ticking entries also updates the completion stats.</summary>
        public Checklist Checklist => checklist ??= Checklist.Load(Pso, Stats);

        private StoryMissions? missions;

        /// <summary>The story missions; completing one also updates its stat and checklist entry (when the save has one).</summary>
        public StoryMissions Missions => missions ??= StoryMissions.Load(Pso, Stats, ChecklistOrNull());

        private Checklist? ChecklistOrNull()
        {
            try { return Checklist; }
            catch (SaveFormatException) { return null; }
        }

        private WeaponInventory? weapons;

        /// <summary>Every catalogued weapon for every character, owned or not.</summary>
        public WeaponInventory Weapons => weapons ??= WeaponStore.Load(Pso);

        private IReadOnlyList<GarageSlot>? garageSlots;

        /// <summary>The six safehouse garages' twelve parking spaces.</summary>
        public IReadOnlyList<GarageSlot> GarageSlots => garageSlots ??= Garages.Load(Pso);

        private IReadOnlyList<PropertyVehicleSlot>? propertyVehicles;

        /// <summary>The hangar, boat dock and helipad vehicle slots.</summary>
        public IReadOnlyList<PropertyVehicleSlot> PropertyVehicles => propertyVehicles ??= PropertyVehicleSlot.Load(Pso);

        private IReadOnlyList<Property>? properties;

        /// <summary>The businesses the characters can own.</summary>
        public IReadOnlyList<Property> Properties => properties ??= Property.Load(Pso);

        private Collectibles? collectibles;

        /// <summary>Letter scraps, spaceship parts, stunt jumps and the save's other collectible sets.</summary>
        public Collectibles Collectibles => collectibles ??= Collectibles.Load(Pso, Stats, ChecklistOrNull());

        private IReadOnlyList<WeaponUnlock>? weaponUnlocks;

        /// <summary>Which catalogued weapons each character has unlocked for sale at Ammu-Nation.</summary>
        public IReadOnlyList<WeaponUnlock> WeaponUnlocks => weaponUnlocks ??= AriseOutfitRtm.Core.StoryMode.SaveFormat.WeaponUnlocks.Load(Stats);

        private IReadOnlyList<Wardrobe>? wardrobes;

        /// <summary>Each character's owned clothing items, by kind.</summary>
        public IReadOnlyList<Wardrobe> Wardrobes => wardrobes ??= Wardrobe.Load(Pso);

        private DirectorModeUnlocks? directorModeUnlocks;

        /// <summary>The Director Mode actor unlock groups (story, heist, special, animal).</summary>
        public DirectorModeUnlocks DirectorModeUnlocks => directorModeUnlocks ??= AriseOutfitRtm.Core.StoryMode.SaveFormat.DirectorModeUnlocks.Load(Pso);

        private IReadOnlyList<FlightLesson>? flightLessons;

        /// <summary>Franklin's Flight School lessons and medals.</summary>
        public IReadOnlyList<FlightLesson> FlightLessons => flightLessons ??= FlightSchool.Load(Pso, ChecklistOrNull());

        private StrangersAndFreaks? strangersAndFreaks;

        /// <summary>The 63 Strangers and Freaks (random character) missions.</summary>
        public StrangersAndFreaks StrangersAndFreaks => strangersAndFreaks ??=
            AriseOutfitRtm.Core.StoryMode.SaveFormat.StrangersAndFreaks.Load(Pso, ChecklistOrNull());

        public string Title
        {
            get => file.Title;
            set => file.Title = value;
        }

        /// <summary>
        /// Loads and decrypts a PS4 Story Mode save. <paramref name="path"/> must already be the
        /// GTA5-level save blob (post PS4-system-level decryption) - see the Story Mode Studio
        /// blocker panel for what that means and how to get one.
        /// </summary>
        public static GtaVPs4SaveDocument Load(string path)
        {
            Ps4SgtaFile sgta = Ps4SgtaFile.Read(Ps4SgtaFile.ReadAllBytesLimited(path));
            BlockContainer body = BlockContainer.Parse(Ps4SaveCrypto.Decrypt(sgta.EncryptedBody));
            return new GtaVPs4SaveDocument(path, sgta, body);
        }

        /// <summary>Rebuilds CHKS, re-encrypts, and returns the full file bytes - does not write to disk.</summary>
        public byte[] ToBytes()
        {
            file.EncryptedBody = Ps4SaveCrypto.Encrypt(Body.Build());
            return file.Write();
        }

        /// <summary>Writes the rebuilt save to <paramref name="path"/> via a temp file + atomic rename.</summary>
        public void Save(string path)
        {
            path = Path.GetFullPath(path);
            byte[] bytes = ToBytes();
            string tmp = path + $".{Guid.NewGuid():N}.tmp";
            bool created = false;
            try
            {
                using (FileStream stream = new(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    stream.Write(bytes);
                    stream.Flush(flushToDisk: true);
                }
                File.Move(tmp, path, overwrite: true);
            }
            finally
            {
                if (created && File.Exists(tmp))
                    File.Delete(tmp);
            }
            FilePath = Path.GetFullPath(path);
        }
    }
}
