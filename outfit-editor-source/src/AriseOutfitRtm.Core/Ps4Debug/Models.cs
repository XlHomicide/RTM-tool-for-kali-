using System.Runtime.InteropServices;

namespace AriseOutfitRtm.Core.Ps4Debug
{
    // Ported from jogolden/ps4debug (libdebug), Process.cs. Layout and field
    // order must match the ps4debug/ps4debug-NG wire protocol exactly.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]
    public struct ProcessInfo
    {
        public int pid;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 40)]
        public string name;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string path;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 16)]
        public string titleid;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string contentid;
    }

    public sealed class MemoryEntry
    {
        public string name = string.Empty;
        public ulong start;
        public ulong end;
        public ulong offset;
        public uint prot;
    }

    public sealed class ProcessEntry
    {
        public string Name { get; }
        public int Pid { get; }

        public ProcessEntry(string name, int pid)
        {
            Name = name;
            Pid = pid;
        }

        public override string ToString() => $"[{Pid}] {Name}";
    }

    public sealed class ProcessList
    {
        private readonly ProcessEntry[] processes;

        public ProcessList(int count, string[] names, int[] pids)
        {
            processes = new ProcessEntry[count];
            for (int i = 0; i < count; i++)
                processes[i] = new ProcessEntry(names[i], pids[i]);
        }

        public ProcessEntry[] All => processes;

        public ProcessEntry? FindProcess(string name)
        {
            foreach (ProcessEntry p in processes)
            {
                if (p.Name == name)
                    return p;
            }
            return null;
        }
    }

    public sealed class ProcessMap
    {
        public int Pid { get; }
        public MemoryEntry[] Entries { get; }

        public ProcessMap(int pid, MemoryEntry[] entries)
        {
            Pid = pid;
            Entries = entries;
        }
    }
}
