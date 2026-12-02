using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AriseOutfitRtm.Core.Outfits
{
    /// <summary>
    /// Local library of named outfit presets, stored on disk as plain .txt files
    /// in the original Arise RTM text format (see OutfitImport). This is new -
    /// the original tool's only "storage" is the 20 in-game outfit slots plus
    /// ad-hoc copy/paste or .txt import/export - but it adds nothing to the wire
    /// protocol or the outfit memory layout, and keeps the exact same file
    /// format so presets saved here can be pasted into the original Windows tool
    /// (and vice versa) unchanged.
    /// </summary>
    public sealed class OutfitPresetStore
    {
        private readonly string directory;

        public OutfitPresetStore(string directory)
        {
            this.directory = directory;
            Directory.CreateDirectory(directory);
        }

        public IReadOnlyList<string> ListPresetNames()
        {
            return Directory.Exists(directory)
                ? Directory.GetFiles(directory, "*.txt")
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(n => !string.IsNullOrEmpty(n))
                    .Select(n => n!)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList()
                : new List<string>();
        }

        private string PathFor(string presetName) => Path.Combine(directory, SanitizeFileName(presetName) + ".txt");

        public void Save(string presetName, string outfitText)
        {
            if (string.IsNullOrWhiteSpace(presetName))
                throw new ArgumentException("Preset name cannot be empty.", nameof(presetName));

            File.WriteAllText(PathFor(presetName), outfitText);
        }

        public string Load(string presetName)
        {
            string path = PathFor(presetName);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Preset '{presetName}' not found.", path);
            return File.ReadAllText(path);
        }

        public void Delete(string presetName)
        {
            string path = PathFor(presetName);
            if (File.Exists(path))
                File.Delete(path);
        }

        public void Rename(string oldName, string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
                throw new ArgumentException("Preset name cannot be empty.", nameof(newName));

            string oldPath = PathFor(oldName);
            string newPath = PathFor(newName);
            if (!File.Exists(oldPath))
                throw new FileNotFoundException($"Preset '{oldName}' not found.", oldPath);
            if (File.Exists(newPath) && !string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"A preset named '{newName}' already exists.");

            File.Move(oldPath, newPath, overwrite: false);
        }

        public bool Exists(string presetName) => File.Exists(PathFor(presetName));

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray();
            string sanitized = new string(chars);
            return sanitized.Length == 0 ? "preset" : sanitized;
        }
    }
}
