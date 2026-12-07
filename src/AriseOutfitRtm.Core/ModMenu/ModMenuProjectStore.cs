using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AriseOutfitRtm.Core.Common;

namespace AriseOutfitRtm.Core.ModMenu
{
    public sealed class BuildHistoryEntry
    {
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
        public bool Success { get; set; }
        public int ErrorCount { get; set; }
        public int WarningCount { get; set; }

        public override string ToString()
        {
            string result = Success ? "succeeded" : "failed";
            return $"{TimestampUtc:yyyy-MM-dd HH:mm:ss} UTC — build {result} ({ErrorCount} error(s), {WarningCount} warning(s))";
        }
    }

    /// <summary>
    /// Local storage for mod-menu projects: one folder per project, containing project.json,
    /// a capped build-history log and a versions/ subfolder of numbered snapshots taken on save.
    /// Same JSON-on-disk approach used for every other local store in this project.
    /// </summary>
    public sealed class ModMenuProjectStore
    {
        private const int MaxVersionSnapshots = 20;

        private readonly string rootDirectory;

        public ModMenuProjectStore(string rootDirectory)
        {
            this.rootDirectory = rootDirectory;
            Directory.CreateDirectory(rootDirectory);
        }

        public IReadOnlyList<string> ListProjectNames()
        {
            if (!Directory.Exists(rootDirectory))
                return new List<string>();

            return Directory.GetDirectories(rootDirectory)
                .Select(Path.GetFileName)
                .Where(n => !string.IsNullOrEmpty(n))
                .Select(n => n!)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private string ProjectDirectory(string name) => Path.Combine(rootDirectory, SanitizeFileName(name));
        private string ProjectFile(string name) => Path.Combine(ProjectDirectory(name), "project.json");
        private string VersionsDirectory(string name) => Path.Combine(ProjectDirectory(name), "versions");

        public JsonLogStore<BuildHistoryEntry> BuildHistoryFor(string name)
            => new(Path.Combine(ProjectDirectory(name), "build-history.json"));

        /// <summary>Saves the project and takes a timestamped version snapshot, trimmed to the newest MaxVersionSnapshots.</summary>
        public void Save(ModMenuProject project)
        {
            if (string.IsNullOrWhiteSpace(project.Name))
                throw new ArgumentException("Project name cannot be empty.", nameof(project));

            ModMenuProjectEditor.Touch(project);
            Directory.CreateDirectory(ProjectDirectory(project.Name));
            string json = JsonSerializer.Serialize(project, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ProjectFile(project.Name), json);

            Directory.CreateDirectory(VersionsDirectory(project.Name));
            string snapshotPath = Path.Combine(VersionsDirectory(project.Name), $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.json");
            File.WriteAllText(snapshotPath, json);
            TrimVersions(project.Name);
        }

        private void TrimVersions(string name)
        {
            string dir = VersionsDirectory(name);
            if (!Directory.Exists(dir))
                return;

            var files = Directory.GetFiles(dir, "*.json").OrderBy(f => f).ToList();
            while (files.Count > MaxVersionSnapshots)
            {
                File.Delete(files[0]);
                files.RemoveAt(0);
            }
        }

        public ModMenuProject Load(string name)
        {
            string path = ProjectFile(name);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Mod menu project '{name}' not found.", path);

            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<ModMenuProject>(json) ?? ModMenuProjectEditor.CreateNewProject(name);
        }

        public List<ModMenuProject> LoadAll() => ListProjectNames().Select(Load).ToList();

        public bool Exists(string name) => File.Exists(ProjectFile(name));

        public void Delete(string name)
        {
            string dir = ProjectDirectory(name);
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }

        public ModMenuProject Duplicate(ModMenuProject project, string newName)
        {
            if (Exists(newName))
                throw new IOException($"A project named '{newName}' already exists.");

            string json = JsonSerializer.Serialize(project);
            ModMenuProject copy = JsonSerializer.Deserialize<ModMenuProject>(json)!;
            copy.Name = newName;
            copy.CreatedUtc = DateTime.UtcNow;
            Save(copy);
            return copy;
        }

        public IReadOnlyList<string> ListVersionSnapshots(string name)
        {
            string dir = VersionsDirectory(name);
            if (!Directory.Exists(dir))
                return new List<string>();

            return Directory.GetFiles(dir, "*.json")
                .OrderByDescending(f => f)
                .Select(Path.GetFileName)
                .Where(n => !string.IsNullOrEmpty(n))
                .Select(n => n!)
                .ToList();
        }

        public ModMenuProject LoadVersionSnapshot(string name, string snapshotFileName)
        {
            string path = Path.Combine(VersionsDirectory(name), snapshotFileName);
            if (!File.Exists(path))
                throw new FileNotFoundException("Version snapshot not found.", path);

            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<ModMenuProject>(json)!;
        }

        public void Export(ModMenuProject project, string destinationFilePath)
        {
            string json = JsonSerializer.Serialize(project, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(destinationFilePath, json);
        }

        public ModMenuProject Import(string sourceFilePath)
        {
            string json = File.ReadAllText(sourceFilePath);
            ModMenuProject project = JsonSerializer.Deserialize<ModMenuProject>(json)
                ?? throw new InvalidDataException("File did not contain a valid mod-menu project.");
            Save(project);
            return project;
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray();
            string sanitized = new string(chars);
            return sanitized.Length == 0 ? "project" : sanitized;
        }
    }
}
