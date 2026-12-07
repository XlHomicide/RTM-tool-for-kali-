using System.IO;
using System.Text.Json;

namespace AriseOutfitRtm.Core.Onboarding
{
    /// <summary>
    /// Local, single-file JSON store for <see cref="UserPreferences"/>. Best-effort
    /// like the GUI's AppSettings: a missing or unreadable file just means defaults
    /// (first run not yet completed, no favourites/pins), never a crash.
    /// </summary>
    public sealed class UserPreferencesStore
    {
        private readonly string filePath;

        public UserPreferencesStore(string filePath)
        {
            this.filePath = filePath;
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
        }

        public UserPreferences Load()
        {
            try
            {
                if (!File.Exists(filePath))
                    return new UserPreferences();
                string json = File.ReadAllText(filePath);
                if (string.IsNullOrWhiteSpace(json))
                    return new UserPreferences();
                return JsonSerializer.Deserialize<UserPreferences>(json) ?? new UserPreferences();
            }
            catch
            {
                return new UserPreferences();
            }
        }

        public void Save(UserPreferences preferences)
        {
            File.WriteAllText(filePath, JsonSerializer.Serialize(preferences, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
