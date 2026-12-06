using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    public enum CollectibleKind
    {
        LetterScraps, SpaceshipParts, EpsilonTracts, NuclearWaste, SubmarinePieces, UnderTheBridge, KnifeFlights,
        ForSaleSigns, MonkeyMosaics, Peyote, ParachuteJumps, StuntJumps,
    }

    /// <summary>
    /// One collectible (a letter scrap, a bridge, ...). Ticking it marks it found in the save. Adapted from
    /// nikankad/GtaVEditor's Features/Collectibles.cs (Apache-2.0) - see
    /// THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt.
    /// </summary>
    public sealed class CollectibleItem
    {
        private readonly CollectibleSet set;
        private readonly int bit;

        internal CollectibleItem(CollectibleSet set, int number, int bit, (float X, float Y, float Z)? location)
        {
            this.set = set;
            Number = number;
            this.bit = bit;
            Location = location;
        }

        /// <summary>1-based, in the game's own order.</summary>
        public int Number { get; }

        /// <summary>Where it is in the world (game metres), when known.</summary>
        public (float X, float Y, float Z)? Location { get; }

        public bool Collected
        {
            get => set.Bits.Get(bit);
            set => set.SetCollected(new[] { this }, value);
        }

        internal void Write(bool on) => set.Bits.Set(bit, on);
    }

    /// <summary>
    /// One kind of collectible with its found/not-found state per item. Changing items also updates the kind's count stat
    /// and checklist entry, as the game does when you pick one up. Stunt jumps only have a count (<see cref="CountOnly"/>).
    /// </summary>
    public sealed class CollectibleSet
    {
        private readonly StatStore stats;
        private readonly Checklist? checklist;
        private readonly PsoNode? countNode;

        internal CollectibleSet(CollectibleKind kind, string name, IBits bits, IReadOnlyList<int> itemBits, StatStore stats,
            Checklist? checklist, Info info, PsoNode? countNode = null, int countOnlyTotal = 0)
        {
            Kind = kind;
            Name = name;
            Bits = bits;
            this.stats = stats;
            this.checklist = checklist;
            this.countNode = countNode;
            CountStat = info.CountStat;
            ChecklistLabel = info.Checklist;
            ChecklistNeeded = info.Needed;
            IReadOnlyDictionary<int, (float, float, float)> locations = CollectibleLocations.Of(kind);
            Items = itemBits.Select((b, i) => new CollectibleItem(this, i + 1, b,
                locations.TryGetValue(b, out (float, float, float) l) ? l : null)).ToList();
            Total = countNode != null ? countOnlyTotal : Items.Count;
        }

        internal sealed record Info(string? CountStat = null, string? Checklist = null, int Needed = 0);

        public CollectibleKind Kind { get; }
        public string Name { get; }
        public IReadOnlyList<CollectibleItem> Items { get; }
        public int Total { get; }

        /// <summary>True when the save only keeps how many were done, not which ones.</summary>
        public bool CountOnly => countNode != null;

        public int Collected => CountOnly ? countNode!.GetInt32() : Items.Count(i => i.Collected);

        public string? CountStat { get; }
        public string? ChecklistLabel { get; }
        public int ChecklistNeeded { get; }

        internal IBits Bits { get; }

        public void SetCollected(IEnumerable<CollectibleItem> items, bool collected)
        {
            foreach (CollectibleItem item in items)
                item.Write(collected);
            Sync();
        }

        public void SetAll(bool collected)
        {
            if (CountOnly)
                SetCount(collected ? Total : 0);
            else
                SetCollected(Items, collected);
        }

        /// <summary>For <see cref="CountOnly"/> kinds: how many are done.</summary>
        public void SetCount(int count)
        {
            if (!CountOnly)
                throw new InvalidOperationException($"{Name} are set one by one.");
            if (count < 0 || count > Total)
                throw new ArgumentOutOfRangeException(nameof(count), $"{Name}: between 0 and {Total}.");
            countNode!.SetInt32(count);
            Sync();
        }

        private void Sync()
        {
            int n = Collected;
            if (CountStat != null && stats.Has(StatKind.Int32, CountStat))
                stats.SetInt(CountStat, n);
            if (checklist?.FirstOrDefault(i => i.Label == ChecklistLabel) is { } entry && entry.Completed != n >= ChecklistNeeded)
                checklist.SetCompleted(entry, n >= ChecklistNeeded);
        }
    }

    internal interface IBits
    {
        bool Get(int bit);
        void Set(int bit, bool on);
    }

    /// <summary>Bits spread over consecutive 32-bit save fields, bit 0 = lowest bit of the first field.</summary>
    internal sealed class NodeBits : IBits
    {
        private readonly IReadOnlyList<PsoNode> ints;

        public NodeBits(IReadOnlyList<PsoNode> ints) => this.ints = ints;

        public bool Get(int bit) => (ints[bit / 32].GetInt32() >> (bit % 32) & 1) != 0;

        public void Set(int bit, bool on)
        {
            PsoNode n = ints[bit / 32];
            int mask = 1 << (bit % 32), v = n.GetInt32();
            n.SetInt32(on ? v | mask : v & ~mask);
        }
    }

    /// <summary>
    /// The game's single-player "packed stat" bools: index i is bit (i - 705) of the 64-bit stats SP_PSTAT_BOOL0..8,
    /// lowest bit first.
    /// </summary>
    internal sealed class PackedStatBools : IBits
    {
        public const int First = 705;

        private readonly StatStore stats;

        public PackedStatBools(StatStore stats) => this.stats = stats;

        private static string Stat(int index) => $"SP_PSTAT_BOOL{(index - First) / 64}";

        public static bool Available(StatStore stats, int index) => stats.Has(StatKind.UInt64, Stat(index));

        public bool Get(int index) => (stats.GetUInt64(Stat(index)) >> ((index - First) % 64) & 1) != 0;

        public void Set(int index, bool on)
        {
            ulong mask = 1UL << ((index - First) % 64), v = stats.GetUInt64(Stat(index));
            stats.SetUInt64(Stat(index), on ? v | mask : v & ~mask);
        }
    }

    /// <summary>
    /// Every collectible kind the save tracks. Where each is stored was worked out from the game's collectible scripts and
    /// checked against real saves. Kinds whose data is missing from a save are left out.
    /// </summary>
    public sealed class Collectibles : ReadOnlyCollection<CollectibleSet>
    {
        // Bits of BRIDGES_FLOWN_UNDER_FLAGS* the flyunderbridges script marks as knife flights; 2, 8, 37, 65 and 66 are unused.
        private static readonly int[] KnifeBits = { 33, 34, 35, 36, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60 };
        private static readonly int[] UnusedBridgeBits = { 2, 8, 37, 65, 66 };
        private const int BridgeBits = 70;

        private const uint FirstBridgeField = 0xF144B45F, BaseJumpsDoneField = 0x6EC087BF;

        // First packed-stat index of each kind stored as packed stat bools (from the collectible scripts).
        internal static readonly Dictionary<CollectibleKind, int> PackedFirst = new()
        {
            [CollectibleKind.LetterScraps] = 705, [CollectibleKind.SpaceshipParts] = 755, [CollectibleKind.EpsilonTracts] = 805,
            [CollectibleKind.NuclearWaste] = 815, [CollectibleKind.SubmarinePieces] = 845,
        };

        private Collectibles(IList<CollectibleSet> sets) : base(sets)
        {
        }

        public static Collectibles Load(PsoDocument pso, StatStore stats, Checklist? checklist)
        {
            PsoNode data = CompletionOrder.ScriptData(pso);
            PsoNode? Child(PsoNode? parent, string name) => parent?.Children.FirstOrDefault(n => n.NameHash == PsoNames.Hash(name));
            PsoNode? Int(PsoNode? n) => n?.Type == PsoType.SInt ? n : null;
            List<CollectibleSet> sets = new();

            void Packed(CollectibleKind kind, string name, int count, CollectibleSet.Info info)
            {
                int first = PackedFirst[kind];
                if (!PackedStatBools.Available(stats, first) || !PackedStatBools.Available(stats, first + count - 1))
                    return;
                sets.Add(new CollectibleSet(kind, name, new PackedStatBools(stats), Enumerable.Range(first, count).ToList(), stats, checklist, info));
            }

            void Flags(CollectibleKind kind, string name, PsoNode?[] fields, IEnumerable<int> bits, CollectibleSet.Info info)
            {
                if (fields.Any(f => f == null))
                    return;
                sets.Add(new CollectibleSet(kind, name, new NodeBits(fields.Select(f => f!).ToList()), bits.ToList(), stats, checklist, info));
            }

            Packed(CollectibleKind.LetterScraps, "Letter Scraps", 50, new CollectibleSet.Info("NUM_HIDDEN_PACKAGES_0", "SC_CO_DLS1", 50));
            Packed(CollectibleKind.SpaceshipParts, "Spaceship Parts", 50, new CollectibleSet.Info("NUM_HIDDEN_PACKAGES_1", "SC_CO_UFOP1", 50));
            Packed(CollectibleKind.EpsilonTracts, "Epsilon Tracts", 10, new CollectibleSet.Info("NUM_HIDDEN_PACKAGES_2"));
            Packed(CollectibleKind.NuclearWaste, "Nuclear Waste", 30, new CollectibleSet.Info("NUM_HIDDEN_PACKAGES_3", "SC_MSC_SON", 30));
            Packed(CollectibleKind.SubmarinePieces, "Submarine Pieces", 30, new CollectibleSet.Info("NUM_HIDDEN_PACKAGES_4", "SC_MSC_DIV", 30));

            // The game recounts bridges and knife flights from these bits whenever the save loads.
            PsoNode? firstBridge = data.Children.FirstOrDefault(n => n.NameHash == FirstBridgeField && n.Type == PsoType.SInt);
            PsoNode?[] bridges = { firstBridge, Int(Child(data, "BRIDGES_FLOWN_UNDER_FLAGS_2")), Int(Child(data, "BRIDGES_FLOWN_UNDER_FLAGS_3")) };
            Flags(CollectibleKind.UnderTheBridge, "Under the Bridge", bridges,
                Enumerable.Range(0, BridgeBits).Except(KnifeBits).Except(UnusedBridgeBits), new CollectibleSet.Info("SP_UNDER_THE_BRIDGE_COUNT", "SC_MSC_BRG", 25));
            Flags(CollectibleKind.KnifeFlights, "Knife Flights", bridges, KnifeBits, new CollectibleSet.Info("SP_KNIFE_FLIGHTS_COUNT", "SC_MSC_KFT", 8));

            Flags(CollectibleKind.ForSaleSigns, "For Sale Signs", new[] { Int(Child(data, "FOR_SALE_SIGN_DESTROYED_FLAGS")) },
                Enumerable.Range(0, 15), new CollectibleSet.Info());
            PsoNode? monkeys = Child(data, "PHOTOGRAPHY_MONKEY_FLAGS");
            Flags(CollectibleKind.MonkeyMosaics, "Monkey Mosaics",
                new[] { Int(Child(monkeys, "PHOTOGRAPHY_MONKEY_FLAGS_1")), Int(Child(monkeys, "PHOTOGRAPHY_MONKEY_FLAGS_2")) },
                Enumerable.Range(0, 50), new CollectibleSet.Info("NUM_HIDDEN_PACKAGES_6"));

            // Peyote plants: found bits per plant type (land 15, then 6 and 6; the fourth type has none in story mode).
            List<PsoNode>? peyote = Child(data, "PEYOTE_PICKUP_OF_TYPE_FOUND")?.Children.Where(n => n.Type == PsoType.SInt).ToList();
            if (peyote is { Count: >= 3 })
                Flags(CollectibleKind.Peyote, "Peyote Plants", peyote.Select(p => (PsoNode?)p).ToArray(),
                    Enumerable.Range(0, 15).Concat(Enumerable.Range(32, 6)).Concat(Enumerable.Range(64, 6)), new CollectibleSet.Info("NUM_HIDDEN_PACKAGES_5"));

            PsoNode? baseJumps = Child(data, "BASEJUMP_SAVED_STRUCT")?.Children.FirstOrDefault(n => n.NameHash == BaseJumpsDoneField && n.Type == PsoType.SInt);
            Flags(CollectibleKind.ParachuteJumps, "Parachute Jumps", new[] { baseJumps }, Enumerable.Range(0, 13), new CollectibleSet.Info(null, "SC_MG_BJUM", 13));

            if (Int(Child(Child(data, "STUNT_JUMPS_SAVED_STRUCT"), "STUNT_JUMPS_iStuntJumpsCompleted")) is { } stunts)
                sets.Add(new CollectibleSet(CollectibleKind.StuntJumps, "Stunt Jumps", new NodeBits(new[] { stunts }), Array.Empty<int>(), stats, checklist,
                    new CollectibleSet.Info(null, "SC_MSC_STJ", 25), stunts, 50));

            if (sets.Count == 0)
                throw new SaveFormatException("This save has no collectible data.");
            return new Collectibles(sets);
        }
    }

    /// <summary>Positions from the embedded collectible-location list, keyed by kind and storage bit.</summary>
    internal static class CollectibleLocations
    {
        private static readonly Dictionary<CollectibleKind, Dictionary<int, (float, float, float)>> All = Load();

        public static IReadOnlyDictionary<int, (float X, float Y, float Z)> Of(CollectibleKind kind) =>
            All.TryGetValue(kind, out Dictionary<int, (float, float, float)>? d)
                ? d
                : new Dictionary<int, (float, float, float)>();

        // kind,index,x,y,z - from nikankad/GtaVEditor's Data/CollectibleLocations.txt (Apache-2.0), taken from the
        // decompiled collectible scripts. Bridge and knife-flight indexes are bit numbers in BRIDGES_FLOWN_UNDER_FLAGS*.
        private const string LocationsTxt = """
            LetterScraps,0,1026.705,-3026.052,13.3323
            LetterScraps,1,-1048.604,-2734.218,12.8895
            LetterScraps,2,-81.1199,-2726.511,7.74
            LetterScraps,3,-917.6909,-2527.384,22.3218
            LetterScraps,4,748.922,-2298.114,19.624
            LetterScraps,5,1509.099,-2120.551,75.61
            LetterScraps,6,76.0032,-1970.475,20.1302
            LetterScraps,7,0.067,-1734.027,30.606
            LetterScraps,8,-1380.491,-1404.374,1.7273
            LetterScraps,9,2864.808,-1372.84,1.3151
            LetterScraps,10,-1035.812,-1273.077,0.8919
            LetterScraps,11,-1821.136,-1201.36,18.1698
            LetterScraps,12,643.0116,-1035.65,35.8891
            LetterScraps,13,-119.0616,-977.2228,303.23
            LetterScraps,14,-1238.766,-506.7138,37.6019
            LetterScraps,15,86.4,-433.9,36
            LetterScraps,16,1095.953,-210.4642,54.9477
            LetterScraps,17,-1724.522,-196,57.2387
            LetterScraps,18,265.374,-199.546,60.795
            LetterScraps,19,-3021.4,38,10.2945
            LetterScraps,20,-347.3,54.865,53.921
            LetterScraps,21,1052.248,167.611,87.7406
            LetterScraps,22,-2303.798,217.4301,166.6017
            LetterScraps,23,-138.9423,868.3885,231.6956
            LetterScraps,24,682.4505,1204.928,344.3322
            LetterScraps,25,-1548.763,1380.173,125.3728
            LetterScraps,26,-432.0034,1597.129,356.613
            LetterScraps,27,3081.93,1648.29,2.42
            LetterScraps,28,-594.38,2092,130.57
            LetterScraps,29,3063.583,2212.63,2.5863
            LetterScraps,30,180.21,2263.83,91.87
            LetterScraps,31,929.6946,2444.115,48.43
            LetterScraps,32,-2379.948,2656.953,1.4906
            LetterScraps,33,-861.38,2753.3,12.867
            LetterScraps,34,-289.0195,2848.853,53.331
            LetterScraps,35,265.7415,2866.416,73.19
            LetterScraps,36,1294.2,3001.9,57.7
            LetterScraps,37,1568.65,3572.8,32.294
            LetterScraps,38,-1608.62,4274.25,102.95
            LetterScraps,39,-1.9585,4334.787,32.3702
            LetterScraps,40,1336.737,4307.2,37.1325
            LetterScraps,41,-1001.48,4851.322,273.6112
            LetterScraps,42,1877.09,5078.98,50.49
            LetterScraps,43,3436.453,5176.911,6.386
            LetterScraps,44,-578.8057,5470.164,59.0295
            LetterScraps,45,444.6518,5571.781,780.1888
            LetterScraps,46,-402.9948,6319.279,31.2256
            LetterScraps,47,1439.599,6335.208,22.9485
            LetterScraps,48,1469.632,6552.174,13.6854
            LetterScraps,49,0,0,0
            SpaceshipParts,0,-1219,-3495.9,12.9448
            SpaceshipParts,1,634.5865,-3232.79,-16.5774
            SpaceshipParts,2,1590.6,-2810.174,3.4494
            SpaceshipParts,3,338.4039,-2762.106,42.6543
            SpaceshipParts,4,1133.688,-2605.073,14.9729
            SpaceshipParts,5,369.945,-2116.756,16.1688
            SpaceshipParts,6,1742.024,-1618.777,111.8313
            SpaceshipParts,7,287.7294,-1444.4,45.5095
            SpaceshipParts,8,17.5926,-1213.207,28.3678
            SpaceshipParts,9,-900.3597,-1165.551,31.8047
            SpaceshipParts,10,1231.973,-1102.308,34.4289
            SpaceshipParts,11,81.2213,814.0283,213.2917
            SpaceshipParts,12,-1907.515,1388.69,217.9728
            SpaceshipParts,13,469.8529,-730.8,26.3985
            SpaceshipParts,14,202.1081,-569.7198,128.18
            SpaceshipParts,15,159.39,-563.82,21
            SpaceshipParts,16,-1182.538,-525.5859,39.9114
            SpaceshipParts,17,-228.0476,-236.4184,49.1361
            SpaceshipParts,18,-407.7026,-151.7918,63.5505
            SpaceshipParts,19,-1175.488,-65.4649,44.6563
            SpaceshipParts,20,1684.664,40.7142,153.4074
            SpaceshipParts,21,1965.58,555.99,160.79
            SpaceshipParts,22,22.4492,638.8155,189.6085
            SpaceshipParts,23,2901.204,796.1192,3.3556
            SpaceshipParts,24,-1529.722,871.4257,180.6421
            SpaceshipParts,25,-404.3191,1100.889,331.535
            SpaceshipParts,26,-2809.354,1449.643,99.928
            SpaceshipParts,27,3144.045,2184.413,-5.2961
            SpaceshipParts,28,815.7574,1850.879,120.1796
            SpaceshipParts,29,-1944.24,1941.07,162.8
            SpaceshipParts,30,-1436.87,2130.22,26.78
            SpaceshipParts,31,1367.413,2180.632,96.6914
            SpaceshipParts,32,172.1426,2220.131,89.7842
            SpaceshipParts,33,889.3209,2870.052,55.2834
            SpaceshipParts,34,1963.55,2922.81,57.76
            SpaceshipParts,35,-390.384,2963.26,18.2713
            SpaceshipParts,36,71.6642,3279.368,30.3918
            SpaceshipParts,37,1924.186,3471.256,50.3238
            SpaceshipParts,38,-583.1569,3580.375,266.2471
            SpaceshipParts,39,2516.98,3789.35,53.79
            SpaceshipParts,40,1486.047,3857.217,22.2905
            SpaceshipParts,41,-528.8246,4440.644,31.7384
            SpaceshipParts,42,3820.813,4441.683,1.8007
            SpaceshipParts,43,-1943.055,4585.194,46.6362
            SpaceshipParts,44,2437.545,4779.959,33.5101
            SpaceshipParts,45,-1441.495,5414.888,23.3
            SpaceshipParts,46,2196.251,5599.034,52.7129
            SpaceshipParts,47,-503.2193,5665.61,48.8487
            SpaceshipParts,48,-381.291,6086.949,38.6147
            SpaceshipParts,49,0,0,0
            EpsilonTracts,0,501.9415,5604.429,796.9146
            EpsilonTracts,1,2658.18,-1361.14,-21.63
            EpsilonTracts,2,24.7139,7644.334,18.0792
            EpsilonTracts,3,-263.55,4729.6,137.37
            EpsilonTracts,4,-771.98,-685.22,28.86
            EpsilonTracts,5,-1605.03,5256.55,1.08
            EpsilonTracts,6,-1804.546,403.9298,112.1966
            EpsilonTracts,7,484.2701,5617.175,787.4708
            EpsilonTracts,8,-75.1004,-819.0673,325.3656
            EpsilonTracts,9,-1725.34,-189.95,57.52
            NuclearWaste,0,-1435.61,5781.12,-29.87
            NuclearWaste,1,-1956.54,-1125.07,-37.21
            NuclearWaste,2,2752.88,-1212.78,-22.41
            NuclearWaste,3,3188.04,-1668.19,-146.88
            NuclearWaste,4,2555.04,-2372.47,-112.01
            NuclearWaste,5,2945.9,6537.41,-27.36
            NuclearWaste,6,-1266.69,6261.75,-34.17
            NuclearWaste,7,3034.72,6550.42,-35.2
            NuclearWaste,8,1694.53,6991.69,-137.62
            NuclearWaste,9,1233.43,7081.15,-141.72
            NuclearWaste,10,-3413.73,830.23,-12.95
            NuclearWaste,11,1422.5,6854.67,-38.2
            NuclearWaste,12,-3345.1,3547.8,-59.1
            NuclearWaste,13,-3437.93,3069.57,-54.85
            NuclearWaste,14,-2909.28,4204.32,-111.62
            NuclearWaste,15,-3179.12,2151.28,-31.86
            NuclearWaste,16,4146.09,3825.86,-40.96
            NuclearWaste,17,2716.61,6956.91,-157.17
            NuclearWaste,18,2487.5,7001.69,-143.56
            NuclearWaste,19,-3043.23,-212.16,-23.48
            NuclearWaste,20,-2871.1,4268.19,-152.47
            NuclearWaste,21,-777.21,6726.71,-30.89
            NuclearWaste,22,-3008.33,2877.73,-27.76
            NuclearWaste,23,-1843.12,-1260.67,-22.17
            NuclearWaste,24,-2591.62,-470.34,-30.4
            NuclearWaste,25,3824.99,3729.17,-16.17
            NuclearWaste,26,3885.44,3797.19,-24.26
            NuclearWaste,27,2153.9,-2826.37,-50.76
            NuclearWaste,28,1873.5,-3012.6,-47
            NuclearWaste,29,0,0,0
            SubmarinePieces,0,-1036.73,6735.72,-100.52
            SubmarinePieces,1,-908.86,6655.98,-34.35
            SubmarinePieces,2,-985.14,6697.71,-41.57
            SubmarinePieces,3,1825.73,-2920.67,-36.82
            SubmarinePieces,4,1772.11,-2967.72,-46.81
            SubmarinePieces,5,3198.59,-385.05,-31.49
            SubmarinePieces,6,3170.43,-302.21,-25.99
            SubmarinePieces,7,3157.44,-268.54,-28.07
            SubmarinePieces,8,-3180.2,3010.9,-37.6
            SubmarinePieces,9,-3178.3,3044.86,-39.96
            SubmarinePieces,10,910.48,-3471.21,-17.57
            SubmarinePieces,11,1338.76,-3041.59,-19.23
            SubmarinePieces,12,1153.38,-2864.51,-18.96
            SubmarinePieces,13,958.56,-2847.78,-22.05
            SubmarinePieces,14,782.28,-2872.81,-9.577
            SubmarinePieces,15,581.28,-2471.5,-9.44
            SubmarinePieces,16,636.56,-2214.49,-7.87
            SubmarinePieces,17,371.06,-3226.67,-19.6
            SubmarinePieces,18,689.69,-3451.07,-27.85
            SubmarinePieces,19,180.17,-2255.91,-2.54
            SubmarinePieces,20,-691.64,-2836.86,-15.67
            SubmarinePieces,21,-3397.5,3717.52,-86.14
            SubmarinePieces,22,-3357.11,3710.79,-96.14
            SubmarinePieces,23,-3282.21,3682.6,-82.87
            SubmarinePieces,24,-3256.66,3672.29,-35.06
            SubmarinePieces,25,-3142.19,3625.95,-26.31
            SubmarinePieces,26,3271.34,6420.78,-50.78
            SubmarinePieces,27,3237.83,6487.44,-43.9
            SubmarinePieces,28,1772.1,-2997.12,-50.44
            SubmarinePieces,29,0,0,0
            UnderTheBridge,0,1083,-231,60
            UnderTheBridge,1,1024,-325,60
            UnderTheBridge,3,721,-457,26
            UnderTheBridge,4,643,-579,26
            UnderTheBridge,5,590,-851,26
            UnderTheBridge,6,590,-1023,16
            UnderTheBridge,7,582,-1205,24
            UnderTheBridge,9,640,-1434,16
            UnderTheBridge,10,671,-1742,20
            UnderTheBridge,11,651,-2046,16
            UnderTheBridge,12,603,-2505,9
            UnderTheBridge,13,673,-2582,4
            UnderTheBridge,14,728,-2594,10
            UnderTheBridge,15,794,-2624,27
            UnderTheBridge,16,-2663,2594,7.5
            UnderTheBridge,17,-1902,4617,30
            UnderTheBridge,18,-513,4427,40
            UnderTheBridge,19,126,3366,40
            UnderTheBridge,20,143,3418,36
            UnderTheBridge,21,2822,4978,40
            UnderTheBridge,22,-162,4249,40
            UnderTheBridge,23,-408,2964,20
            UnderTheBridge,24,-181,2862,38
            UnderTheBridge,25,2558,2201,24
            UnderTheBridge,26,2950,803,8
            UnderTheBridge,27,2369,-409,80
            UnderTheBridge,28,1906,-755,84
            UnderTheBridge,29,-403,-2333,40
            UnderTheBridge,30,-1429,2649,10
            UnderTheBridge,31,219,-2315,5
            UnderTheBridge,32,350,-2315,5
            KnifeFlights,33,-1848,-333,75
            KnifeFlights,34,-693,-608,69
            KnifeFlights,35,-1461,-582,53
            KnifeFlights,36,-1553,-546,59
            UnderTheBridge,38,1985,6201,53
            UnderTheBridge,39,-713,-1538,13
            UnderTheBridge,40,-659,-1518,13
            UnderTheBridge,41,-620,-1502,16
            UnderTheBridge,42,-445,-1575,26
            UnderTheBridge,43,-373,-1680,19
            UnderTheBridge,44,-212,-1805,29
            UnderTheBridge,45,47,-2040,18
            UnderTheBridge,46,-3080,766,25
            UnderTheBridge,47,-1478,2400,20
            UnderTheBridge,48,2308,1124,78
            UnderTheBridge,49,2349,1174,79
            KnifeFlights,50,-1186,-365,46
            KnifeFlights,51,-916,-407,93
            KnifeFlights,52,-726,235,105
            KnifeFlights,53,-774,286,112
            KnifeFlights,54,271,134,125
            KnifeFlights,55,377,-28,125
            KnifeFlights,56,121,-703,150
            KnifeFlights,57,-204,-784,74
            KnifeFlights,58,-287,-774,72
            KnifeFlights,59,-272,-824,71
            KnifeFlights,60,-230,-723,80
            UnderTheBridge,61,1822,2044,62
            UnderTheBridge,62,2410,2907,44
            UnderTheBridge,63,2686,4858,36
            UnderTheBridge,64,-1046,4751,244
            UnderTheBridge,67,1036,-980,41
            UnderTheBridge,68,980,-837,42
            UnderTheBridge,69,1208,-1173,38
            """;

        private static Dictionary<CollectibleKind, Dictionary<int, (float, float, float)>> Load()
        {
            Dictionary<CollectibleKind, Dictionary<int, (float, float, float)>> result = new();
            CultureInfo inv = CultureInfo.InvariantCulture;
            foreach (string line in LocationsTxt.Split('\n'))
            {
                string[] p = line.Trim().Split(',');
                if (line.StartsWith('#') || p.Length != 5 || !Enum.TryParse<CollectibleKind>(p[0], out CollectibleKind kind))
                    continue;
                int index = int.Parse(p[1], inv);
                // Packed-stat kinds are keyed by stat index; the list's indexes are 0-based item numbers.
                int key = Collectibles.PackedFirst.GetValueOrDefault(kind) + index;
                (float X, float Y, float Z) at = (float.Parse(p[2], inv), float.Parse(p[3], inv), float.Parse(p[4], inv));
                if (at is { X: 0, Y: 0, Z: 0 })
                    continue; // the script's placeholder: position not known
                if (!result.TryGetValue(kind, out Dictionary<int, (float, float, float)>? d))
                    result[kind] = d = new();
                d[key] = at;
            }
            return result;
        }
    }
}
