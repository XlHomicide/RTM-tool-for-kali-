using System;
using System.Collections.Generic;
using AriseOutfitRtm.Core.Outfits;

namespace AriseOutfitRtm.Core.GameCompat
{
    /// <summary>
    /// The title-id/version safeguard, ported from Arise RTM's GameProfile.cs and
    /// MainForm's connect flow - but trimmed to only what outfit editing needs.
    /// The original GameProfile.cs also requires stat_set_int/stat_get_int/
    /// stat_save handler addresses (used by the K/D, fast-run and debug-tab stat
    /// engine) and runs a signature preflight against them; none of that applies
    /// here, because outfit reads/writes are plain process memory access against
    /// addresses from offsets.ini and never touch the stat engine at all. What is
    /// preserved is the actual safety check that matters for outfits: refuse to
    /// write unless the console reports one of the supported title IDs and the
    /// confirmed game patch matches the offsets this build was written for.
    /// </summary>
    public sealed class GameCompatibility
    {
        public string GameVersion { get; }
        public HashSet<string> AllowedTitleIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private GameCompatibility(string gameVersion)
        {
            GameVersion = gameVersion;
        }

        public static GameCompatibility Load(string path, string gameVersion)
        {
            Dictionary<string, string> section = IniFile.ReadSection(path, gameVersion);
            if (section.Count == 0)
                throw new InvalidOperationException($"Section [{gameVersion}] not found in game.ini.");

            GameCompatibility compat = new GameCompatibility(gameVersion);
            foreach (string titleId in IniFile.Require(section, "allowed_title_ids").Split(','))
            {
                string clean = titleId.Trim();
                if (clean.Length > 0)
                    compat.AllowedTitleIds.Add(clean);
            }

            return compat;
        }

        public bool IsTitleIdSupported(string titleId) => AllowedTitleIds.Contains(titleId);

        public bool IsPatchSupported(string patch) => string.Equals(patch, GameVersion, StringComparison.Ordinal);
    }
}
