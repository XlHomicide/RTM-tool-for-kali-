using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AriseOutfitRtm.Core.Connection
{
    /// <summary>Local library of saved console profiles, one JSON file each - same pattern as the other local stores in this project.</summary>
    public sealed class ConsoleProfileStore
    {
        private readonly string directory;

        public ConsoleProfileStore(string directory)
        {
            this.directory = directory;
            Directory.CreateDirectory(directory);
        }

        public IReadOnlyList<string> ListProfileNames()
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

        public void Save(ConsoleProfile profile)
        {
            if (string.IsNullOrWhiteSpace(profile.Label))
                throw new ArgumentException("Console profile label cannot be empty.", nameof(profile));

            File.WriteAllText(PathFor(profile.Label), JsonSerializer.Serialize(profile));
        }

        public ConsoleProfile Load(string label)
        {
            string path = PathFor(label);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Console profile '{label}' not found.", path);

            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<ConsoleProfile>(json) ?? new ConsoleProfile { Label = label };
        }

        public List<ConsoleProfile> LoadAll() => ListProfileNames().Select(Load).ToList();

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
            return sanitized.Length == 0 ? "console" : sanitized;
        }
    }
}
