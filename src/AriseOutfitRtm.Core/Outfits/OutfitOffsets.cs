using System;
using System.Collections.Generic;
using System.IO;

namespace AriseOutfitRtm.Core.Outfits
{
    /// <summary>
    /// Memory layout of the outfit slots for a given game version, loaded from
    /// offsets.ini. Ported from Arise RTM's OutfitOffsets.cs - same file format,
    /// same keys, same meaning. Values are not invented: they come from the
    /// original project's offsets.ini for GTA V 1.57.
    /// </summary>
    public sealed class OutfitOffsets
    {
        public ulong NamesBase { get; private set; }
        public ulong ClothesDrawDelta { get; private set; }
        public ulong ClothesTexDelta { get; private set; }
        public int ClothesSlotStride { get; private set; }
        public ulong PropsDrawDelta { get; private set; }
        public ulong PropsTexDelta { get; private set; }
        public int PropsSlotStride { get; private set; }
        public int SlotSize { get; private set; }
        public int SlotCount { get; private set; }

        public static OutfitOffsets Load(string path, string gameVersion)
        {
            Dictionary<string, string> offsets = IniFile.ReadSection(path, gameVersion);
            if (offsets.Count == 0)
                throw new InvalidOperationException($"Section [{gameVersion}] not found in {Path.GetFileName(path)}.");

            return new OutfitOffsets
            {
                NamesBase = IniFile.Number(offsets, "vanilla_base"),
                ClothesDrawDelta = IniFile.Number(offsets, "clothes_draw_delta"),
                ClothesTexDelta = IniFile.Number(offsets, "clothes_tex_delta"),
                ClothesSlotStride = (int)IniFile.Number(offsets, "clothes_slot_stride"),
                PropsDrawDelta = IniFile.Number(offsets, "props_draw_delta"),
                PropsTexDelta = IniFile.Number(offsets, "props_tex_delta"),
                PropsSlotStride = (int)IniFile.Number(offsets, "props_slot_stride"),
                SlotSize = (int)IniFile.Number(offsets, "slot_size"),
                SlotCount = (int)IniFile.Number(offsets, "slot_count"),
            };
        }
    }

    /// <summary>Tiny shared .ini reader, ported from the parsing logic in OutfitOffsets.cs/GameProfile.cs.</summary>
    internal static class IniFile
    {
        public static Dictionary<string, string> ReadSection(string path, string sectionName)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path))
                throw new FileNotFoundException($"{Path.GetFileName(path)} not found.", path);

            bool inSection = false;
            foreach (string rawLine in File.ReadAllLines(path))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#"))
                    continue;

                if (line.StartsWith("["))
                {
                    inSection = string.Equals(line.Trim('[', ']').Trim(), sectionName, StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                int separator = line.IndexOf('=');
                if (!inSection || separator < 1)
                    continue;

                string key = line.Substring(0, separator).Trim();
                string value = line.Substring(separator + 1).Trim();
                int comment = value.IndexOf('#');
                if (comment >= 0)
                    value = value.Substring(0, comment).Trim();

                values[key] = value;
            }

            return values;
        }

        public static ulong Number(Dictionary<string, string> values, string key)
        {
            if (!values.TryGetValue(key, out string? raw) || string.IsNullOrWhiteSpace(raw))
                throw new InvalidOperationException($"Key '{key}' is missing.");

            raw = raw.Trim();
            return raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? Convert.ToUInt64(raw.Substring(2), 16)
                : ulong.Parse(raw);
        }

        public static string Require(Dictionary<string, string> values, string key)
        {
            if (!values.TryGetValue(key, out string? value) || string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException($"Key '{key}' is missing.");
            return value;
        }
    }
}
