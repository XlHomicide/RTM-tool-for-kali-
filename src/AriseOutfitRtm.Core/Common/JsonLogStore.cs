using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AriseOutfitRtm.Core.Common
{
    /// <summary>
    /// A small, append-only, capped log of local events, stored as one JSON array
    /// file. Used for things like connection history and payload upload history -
    /// plain diagnostic records, never anything read back to drive behaviour.
    /// </summary>
    public sealed class JsonLogStore<T>
    {
        private readonly string filePath;

        public JsonLogStore(string filePath)
        {
            this.filePath = filePath;
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
        }

        public void Append(T entry, int maxEntries = 200)
        {
            List<T> all = LoadAll();
            all.Add(entry);
            if (all.Count > maxEntries)
                all.RemoveRange(0, all.Count - maxEntries);
            File.WriteAllText(filePath, JsonSerializer.Serialize(all));
        }

        public List<T> LoadAll()
        {
            if (!File.Exists(filePath))
                return new List<T>();
            string json = File.ReadAllText(filePath);
            if (string.IsNullOrWhiteSpace(json))
                return new List<T>();
            return JsonSerializer.Deserialize<List<T>>(json) ?? new List<T>();
        }

        public void Clear()
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }
}
