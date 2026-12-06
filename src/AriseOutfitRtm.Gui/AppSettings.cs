using System;
using System.IO;

namespace AriseOutfitRtm.Gui
{
    /// <summary>
    /// A single persisted setting (the last-used PS4 IP), stored next to the
    /// outfit presets directory. Best-effort: any failure to read or write just
    /// means the IP box starts empty, same as before this existed.
    /// </summary>
    internal static class AppSettings
    {
        private static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
            "arise-outfit-rtm", "settings.ini");

        public static string? LoadLastIp()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return null;

                foreach (string line in File.ReadAllLines(FilePath))
                {
                    if (line.StartsWith("last_ip=", StringComparison.OrdinalIgnoreCase))
                        return line.Substring("last_ip=".Length).Trim();
                }
            }
            catch
            {
                // best-effort
            }
            return null;
        }

        public static void SaveLastIp(string ip)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, $"last_ip={ip}\n");
            }
            catch
            {
                // best-effort
            }
        }
    }
}
