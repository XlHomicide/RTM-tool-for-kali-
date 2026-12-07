using System.Collections.Generic;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    public static class ByteDiff
    {
        /// <summary>Offsets where the two byte arrays differ, up to the shorter array's length.</summary>
        public static HashSet<int> ChangedOffsets(byte[] before, byte[] after)
        {
            HashSet<int> changed = new();
            int length = before.Length < after.Length ? before.Length : after.Length;
            for (int i = 0; i < length; i++)
            {
                if (before[i] != after[i])
                    changed.Add(i);
            }
            return changed;
        }
    }
}
