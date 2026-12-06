using System.Collections.Generic;
using System.Linq;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    /// <summary>A named stat this tool knows how to show/edit.</summary>
    public sealed record StatDefinition(
        string Name, string Character, string Label, StatKind Kind, long Min, long Max, bool Editable, string Unit = "",
        string Note = "");

    /// <summary>
    /// Per-character stat names (cash, abilities, totals). Adapted from nikankad/GtaVEditor's
    /// Features/StatCatalog.cs (Apache-2.0) - see THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt.
    /// That project notes the cash stat ("SP{n}_TOTAL_CASH") was confirmed in-game: a $180
    /// in-game haircut changed the stored value by exactly $180.
    /// </summary>
    public static class StatCatalog
    {
        public static readonly string[] Characters = ["Michael", "Franklin", "Trevor"];

        private const string HaircutConfirmed = "Confirmed in-game (by the source project): a $180 haircut changed this by exactly $180.";

        public static IReadOnlyList<StatDefinition> All { get; } = Build();

        private static List<StatDefinition> Build()
        {
            List<StatDefinition> list = new();
            for (int c = 0; c < Characters.Length; c++)
            {
                string p = $"SP{c}_", who = Characters[c];
                list.Add(new StatDefinition(p + "TOTAL_CASH", who, "Cash", StatKind.Int32, 0, int.MaxValue, true, "$", HaircutConfirmed));
                list.Add(new StatDefinition(p + "STAMINA", who, "Stamina", StatKind.Int32, 0, 100, true, "%"));
                list.Add(new StatDefinition(p + "SHOOTING_ABILITY", who, "Shooting", StatKind.Int32, 0, 100, true, "%"));
                list.Add(new StatDefinition(p + "STRENGTH", who, "Strength", StatKind.Int32, 0, 100, true, "%"));
                list.Add(new StatDefinition(p + "STEALTH_ABILITY", who, "Stealth", StatKind.Int32, 0, 100, true, "%"));
                list.Add(new StatDefinition(p + "FLYING_ABILITY", who, "Flying", StatKind.Int32, 0, 100, true, "%"));
                list.Add(new StatDefinition(p + "WHEELIE_ABILITY", who, "Driving", StatKind.Int32, 0, 100, true, "%"));
                list.Add(new StatDefinition(p + "LUNG_CAPACITY", who, "Lung capacity", StatKind.Int32, 0, 100, true, "%"));
                list.Add(new StatDefinition(p + "SPECIAL_ABILITY", who, "Special ability meter", StatKind.Int32, 0, int.MaxValue, false, "",
                    "Changes as the meter fills and drains; range not mapped yet."));
                list.Add(new StatDefinition(p + "KILLS", who, "Kills", StatKind.Int32, 0, int.MaxValue, false));
                list.Add(new StatDefinition(p + "DEATHS", who, "Deaths", StatKind.Int32, 0, int.MaxValue, false));
                list.Add(new StatDefinition(p + "BUSTED", who, "Times busted", StatKind.Int32, 0, int.MaxValue, false));
                list.Add(new StatDefinition(p + "NUMBER_STOLEN_CARS", who, "Cars stolen", StatKind.Int32, 0, int.MaxValue, false));
                list.Add(new StatDefinition(p + "TOTAL_CASH_EARNED", who, "Total cash earned", StatKind.Int32, 0, int.MaxValue, false, "$"));
                list.Add(new StatDefinition(p + "MONEY_TOTAL_SPENT", who, "Total money spent", StatKind.Int32, 0, int.MaxValue, false, "$", HaircutConfirmed));
                list.Add(new StatDefinition(p + "TOTAL_PLAYING_TIME", who, "Playing time", StatKind.UInt64, 0, long.MaxValue, false, "ms"));
            }
            // Story progress: shown read-only until mission data is mapped (changing counters alone won't complete missions).
            list.Add(new StatDefinition("NUM_MISSIONS_COMPLETED", "Story", "Missions completed", StatKind.Int32, 0, 1000, false));
            list.Add(new StatDefinition("NUM_MISSIONS_AVAILABLE", "Story", "Missions available", StatKind.Int32, 0, 1000, false));
            list.Add(new StatDefinition("NUM_RNDPEOPLE_COMPLETED", "Story", "Random characters completed", StatKind.Int32, 0, 1000, false));
            list.Add(new StatDefinition("NUM_RNDEVENTS_COMPLETED", "Story", "Random events completed", StatKind.Int32, 0, 1000, false));
            list.Add(new StatDefinition("TOTAL_PROGRESS_MADE", "Story", "Completion", StatKind.Float, 0, 100, false, "%"));
            return list;
        }

        private static readonly Dictionary<uint, (string Name, string Label)> ByHash = BuildNames();

        private static Dictionary<uint, (string, string)> BuildNames()
        {
            Dictionary<uint, (string, string)> names = new();
            foreach (StatDefinition d in All)
                names[GtaHash.Joaat(d.Name)] = (d.Name, d.Label);
            return names;
        }

        public static StatDefinition? Find(uint hash) =>
            ByHash.TryGetValue(hash, out (string Name, string Label) n) ? All.FirstOrDefault(d => d.Name == n.Name) : null;

        public static string? NameOf(uint hash) => ByHash.TryGetValue(hash, out (string Name, string Label) n) ? n.Name : null;

        public static string? LabelOf(uint hash) => ByHash.TryGetValue(hash, out (string Name, string Label) n) ? n.Label : null;
    }
}
