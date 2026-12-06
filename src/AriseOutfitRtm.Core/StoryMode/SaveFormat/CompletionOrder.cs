using System;
using System.Linq;

namespace AriseOutfitRtm.Core.StoryMode.SaveFormat
{
    /// <summary>
    /// Locates the script save data root and works out the next free completion-order number.
    /// Adapted from nikankad/GtaVEditor's Features/StrangersAndFreaks.cs (Apache-2.0, the
    /// internal "CompletionOrder" helper) - see THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt.
    /// Shared by <see cref="StoryMissions"/>, <see cref="StrangersAndFreaks"/>, <see cref="Property"/>
    /// and <see cref="PropertyVehicleSlot"/> - the game adds both mission counters together, so the
    /// next free number depends on both record tables.
    /// </summary>
    internal static class CompletionOrder
    {
        private static readonly uint[] ScriptDataPath = [0x4B041FD7, 0x77714C97, 0x412DDFE6];
        internal const uint FlowField = 0x2FC0B451, StoryRecordsField = 0x739B7568;

        /// <summary>The script save data (g_savedGlobals).</summary>
        public static PsoNode ScriptData(PsoDocument pso)
        {
            PsoNode data = pso.Root;
            foreach (uint hash in ScriptDataPath)
                data = data.Children.FirstOrDefault(n => n.NameHash == hash)
                    ?? throw new SaveFormatException("This save has no story script data.");
            return data;
        }

        /// <summary>
        /// The next completion-order number: one past the highest order of any completed story mission
        /// or Strangers and Freaks record (whichever table exists in this save).
        /// </summary>
        public static int Next(PsoNode data)
        {
            int max = -1;
            PsoNode? story = data.Children.FirstOrDefault(n => n.NameHash == FlowField)?.Children
                .FirstOrDefault(n => n.NameHash == StoryRecordsField);
            foreach (PsoNode r in story?.Children ?? Array.Empty<PsoNode>())
                if (r.Children[0].GetInt32() != 0)
                    max = Math.Max(max, r.Children[3].GetInt32());
            PsoNode? strangers = data.Children.FirstOrDefault(n => n.NameHash == StrangersAndFreaks.RecordsField);
            foreach (PsoNode r in strangers?.Children ?? Array.Empty<PsoNode>())
                if (StrangerMission.IsCompleted(r.Children[0].GetInt32(), r.Children[1].GetInt32()))
                    max = Math.Max(max, r.Children[3].GetInt32());
            return max + 1;
        }
    }
}
