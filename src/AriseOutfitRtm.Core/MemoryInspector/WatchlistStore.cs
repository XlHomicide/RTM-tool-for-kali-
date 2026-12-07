using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    /// <summary>Local library of <see cref="WatchlistEntry"/> records, one JSON file each, plus combined export/import.</summary>
    public sealed class WatchlistStore
    {
        private readonly string directory;

        public WatchlistStore(string directory)
        {
            this.directory = directory;
            Directory.CreateDirectory(directory);
        }

        public IReadOnlyList<string> ListEntryNames()
        {
            return Directory.Exists(directory)
                ? Directory.GetFiles(directory, "*.json")
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(n => !string.IsNullOrEmpty(n))
                    .Select(n => n!)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList()
                : new List<string>();
        }

        private string PathFor(string label) => Path.Combine(directory, SanitizeFileName(label) + ".json");

        public void Save(WatchlistEntry entry)
        {
            if (string.IsNullOrWhiteSpace(entry.Label))
                throw new ArgumentException("Watchlist entry label cannot be empty.", nameof(entry));

            File.WriteAllText(PathFor(entry.Label), JsonSerializer.Serialize(entry));
        }

        public WatchlistEntry Load(string label)
        {
            string path = PathFor(label);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Watchlist entry '{label}' not found.", path);

            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<WatchlistEntry>(json) ?? new WatchlistEntry { Label = label };
        }

        public List<WatchlistEntry> LoadAll() => ListEntryNames().Select(Load).ToList();

        public void Delete(string label)
        {
            string path = PathFor(label);
            if (File.Exists(path))
                File.Delete(path);
        }

        public bool Exists(string label) => File.Exists(PathFor(label));

        public void ExportTo(string filePath)
        {
            File.WriteAllText(filePath, JsonSerializer.Serialize(LoadAll(), new JsonSerializerOptions { WriteIndented = true }));
        }

        /// <summary>Imports a combined export, overwriting any existing entries with matching labels.</summary>
        public int ImportFrom(string filePath)
        {
            string json = File.ReadAllText(filePath);
            List<WatchlistEntry> entries = JsonSerializer.Deserialize<List<WatchlistEntry>>(json)
                ?? throw new InvalidDataException("Watchlist import file did not contain a valid entry list.");

            foreach (WatchlistEntry entry in entries)
                Save(entry);

            return entries.Count;
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray();
            string sanitized = new string(chars);
            return sanitized.Length == 0 ? "watch" : sanitized;
        }
    }
}
