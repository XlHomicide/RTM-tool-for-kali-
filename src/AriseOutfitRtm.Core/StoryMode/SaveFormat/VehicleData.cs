using System.Collections.Generic;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    /// <summary>One mod-shop part with its own list of options, such as a car's spoilers.
    /// Adapted from nikankad/GtaVEditor's Features/VehicleData.cs (Apache-2.0) - see
    /// THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt.</summary>
    public sealed record PartOptions(int Type, string Label, int First, IReadOnlyList<string> Names)
    {
        public int IndexOf(int value) => value >= First && value < First + Names.Count ? value - First : -1;
    }

    /// <summary>What is known about a vehicle model: its name, its mod kit and where its upgrades start in that kit.</summary>
    public sealed class VehicleInfo
    {
        internal VehicleInfo(uint hash, string name, string cls, int kit, int engine, int brakes, int transmission,
            int armour, int suspension, int horn) =>
            (Hash, Name, Class, Kit, EngineStart, BrakesStart, TransmissionStart, ArmourStart, SuspensionStart, HornStart) =
                (hash, name, cls, kit, engine, brakes, transmission, armour, suspension, horn);

        public uint Hash { get; }
        public string Name { get; }
        public string Class { get; }
        public int Kit { get; }
        public int EngineStart { get; }
        public int BrakesStart { get; }
        public int TransmissionStart { get; }
        public int ArmourStart { get; }
        public int SuspensionStart { get; }
        public int HornStart { get; }
        public IReadOnlyList<PartOptions> Parts { get; internal set; } = System.Array.Empty<PartOptions>();
        public bool PartsNumbered { get; internal set; }
        public IReadOnlyList<string> Liveries { get; internal set; } = System.Array.Empty<string>();
        public int LiveryStart { get; internal set; }
        public bool IsBike => Class == "Motorcycles";
    }

    /// <summary>
    /// Per-model vehicle facts (mod kit layout, named body parts, liveries). The upstream source reads these from a
    /// ~700 KB embedded data file (one line per model/part/livery) that this project has not ported - that table is
    /// not needed to verify the save-format work itself (placing/clearing a vehicle, its paint, plate, window tint,
    /// neon and wheels all work from the verified byte layout in <see cref="VehicleLook"/> and <see cref="Garages"/>
    /// without it). Until it is ported, <see cref="Find"/> always returns null, so: engine/brakes/gearbox/armour
    /// upgrade levels still work (<see cref="VehicleLook"/> falls back to the positions most mod kits share), but
    /// suspension, horns, named body parts and liveries - which only the per-model table can place correctly inside
    /// a kit - stay unavailable rather than guessed.
    /// </summary>
    public static class VehicleData
    {
        public static VehicleInfo? Find(uint hash) => null;
    }
}
