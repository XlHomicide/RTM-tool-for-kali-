using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AriseOutfitRtm.Core.Outfits
{
    /// <summary>A single local, offline vehicle note - never read from or written to a console.</summary>
    public sealed class VehicleNote
    {
        public string Name { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string PrimaryColor { get; set; } = string.Empty;
        public string SecondaryColor { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }

    /// <summary>
    /// Local-only library of vehicle notes, stored on disk as JSON files, one per
    /// note. This exists purely for the user's own organization: there are no
    /// verified GTA V vehicle memory offsets anywhere in this project, so unlike
    /// OutfitPresetStore this never reads from or writes to a console - it is
    /// plain local data, same as a notes app would keep.
    /// </summary>
    public sealed class VehicleNoteStore
    {
        private readonly string directory;

        public VehicleNoteStore(string directory)
        {
            this.directory = directory;
            Directory.CreateDirectory(directory);
        }

        public IReadOnlyList<string> ListNoteNames()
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

        private string PathFor(string name) => Path.Combine(directory, SanitizeFileName(name) + ".json");

        public void Save(VehicleNote note)
        {
            if (string.IsNullOrWhiteSpace(note.Name))
                throw new ArgumentException("Vehicle note name cannot be empty.", nameof(note));

            File.WriteAllText(PathFor(note.Name), JsonSerializer.Serialize(note));
        }

        public VehicleNote Load(string name)
        {
            string path = PathFor(name);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Vehicle note '{name}' not found.", path);

            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<VehicleNote>(json) ?? new VehicleNote { Name = name };
        }

        public void Delete(string name)
        {
            string path = PathFor(name);
            if (File.Exists(path))
                File.Delete(path);
        }

        public bool Exists(string name) => File.Exists(PathFor(name));

        /// <summary>Copies a note under a new name, auto-numbering ("X copy", "X copy 2", ...) until it finds one that isn't taken.</summary>
        public string Duplicate(string sourceName)
        {
            VehicleNote source = Load(sourceName);
            string baseName = sourceName + " copy";
            string candidate = baseName;
            int suffix = 2;
            while (Exists(candidate))
                candidate = $"{baseName} {suffix++}";

            Save(new VehicleNote
            {
                Name = candidate,
                Model = source.Model,
                PrimaryColor = source.PrimaryColor,
                SecondaryColor = source.SecondaryColor,
                Notes = source.Notes,
            });
            return candidate;
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray();
            string sanitized = new string(chars);
            return sanitized.Length == 0 ? "vehicle" : sanitized;
        }
    }
}
