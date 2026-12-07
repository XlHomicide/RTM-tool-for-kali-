using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    /// <summary>
    /// Local library of <see cref="AddressBookEntry"/> research notes, stored on disk as
    /// JSON files, one per entry - same pattern as <see cref="Outfits.VehicleNoteStore"/>.
    /// Local-only: never read from or written to a console.
    /// </summary>
    public sealed class AddressBookStore
    {
        private readonly string directory;

        public AddressBookStore(string directory)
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

        public void Save(AddressBookEntry entry)
        {
            if (string.IsNullOrWhiteSpace(entry.Label))
                throw new ArgumentException("Address book entry label cannot be empty.", nameof(entry));

            File.WriteAllText(PathFor(entry.Label), JsonSerializer.Serialize(entry));
        }

        public AddressBookEntry Load(string label)
        {
            string path = PathFor(label);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Address book entry '{label}' not found.", path);

            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<AddressBookEntry>(json) ?? new AddressBookEntry { Label = label };
        }

        public List<AddressBookEntry> LoadAll() => ListEntryNames().Select(Load).ToList();

        public void Delete(string label)
        {
            string path = PathFor(label);
            if (File.Exists(path))
                File.Delete(path);
        }

        public bool Exists(string label) => File.Exists(PathFor(label));

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray();
            string sanitized = new string(chars);
            return sanitized.Length == 0 ? "address" : sanitized;
        }
    }
}
