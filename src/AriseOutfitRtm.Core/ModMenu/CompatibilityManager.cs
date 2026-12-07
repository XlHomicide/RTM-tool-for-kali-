using System.Collections.Generic;

namespace AriseOutfitRtm.Core.ModMenu
{
    public sealed class CompatibilityFinding
    {
        public string Severity { get; init; } = "Info";
        public string Message { get; init; } = string.Empty;
        public override string ToString() => $"[{Severity}] {Message}";
    }

    /// <summary>
    /// Section 13 of the brief: a compatibility database for the one target this project has
    /// actually investigated (GTA V PS4, title id CUSA00411, game version 1.57), plus the fixed,
    /// already-established facts about what this environment can and cannot build. These findings
    /// are informational/warning only - they never block Build on their own (ModMenuProjectValidator
    /// still blocks on real structural errors); they exist so a project is never silently treated as
    /// "verified" for a target or output format nobody has actually checked.
    /// </summary>
    public static class CompatibilityManager
    {
        public const string VerifiedGame = "Grand Theft Auto V";
        public const string VerifiedGameVersion = "1.57";
        public const string VerifiedPlatform = "PS4";
        public const string VerifiedTitleId = "CUSA00411";
        public const string VerifiedScriptingEnvironment = "ENKISH Action Script (non-native, runs only inside ENKISH RTM)";

        public static List<CompatibilityFinding> Evaluate(ModMenuProject project)
        {
            var findings = new List<CompatibilityFinding>();

            bool matchesVerifiedTarget =
                project.Platform.Trim().Equals(VerifiedPlatform, System.StringComparison.OrdinalIgnoreCase) &&
                project.TargetGame.Trim().Equals(VerifiedGame, System.StringComparison.OrdinalIgnoreCase) &&
                project.GameVersion.Trim() == VerifiedGameVersion;

            if (matchesVerifiedTarget)
            {
                findings.Add(new CompatibilityFinding
                {
                    Severity = "Info",
                    Message = $"Target matches the only combination this project has investigated: {VerifiedGame} ({VerifiedTitleId}), PS4, game version {VerifiedGameVersion}.",
                });
            }
            else
            {
                findings.Add(new CompatibilityFinding
                {
                    Severity = "Warning",
                    Message = $"Target '{project.TargetGame}' / platform '{project.Platform}' / version '{project.GameVersion}' has not been investigated by this project. Only {VerifiedGame} ({VerifiedTitleId}) on PS4 at version {VerifiedGameVersion} has any verified finding below.",
                });
            }

            if (!project.ScriptingEnvironment.Trim().Equals(VerifiedScriptingEnvironment, System.StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new CompatibilityFinding
                {
                    Severity = "Warning",
                    Message = $"Scripting environment '{project.ScriptingEnvironment}' is not one this project implements. Only '{VerifiedScriptingEnvironment}' is actually supported here.",
                });
            }

            findings.Add(new CompatibilityFinding
            {
                Severity = "Warning",
                Message = "No PS4 homebrew SDK (e.g. OpenOrbis) is available in this environment, so Build never produces a PRX, SPRX or CSC file - only this app's own JSON project package.",
            });

            findings.Add(new CompatibilityFinding
            {
                Severity = "Warning",
                Message = "Crystalis's .csc script format has no public specification or known PS4 loader verified by this project, so action scripts never run natively on PS4 or inside GTA V - they stay inside ENKISH RTM as its own automation format.",
            });

            findings.Add(new CompatibilityFinding
            {
                Severity = "Info",
                Message = "Velora.sprx's loadable PS4 plugin format (SELF-signed ELF, magic 0x1D3D154F) is structurally verified by this app, but no compiler/toolchain exists here to produce new files in that format - it can only be inspected, not built.",
            });

            findings.Add(new CompatibilityFinding
            {
                Severity = "Warning",
                Message = "ENKISH RTM has no verified Story Mode live-memory address table for world state (weather, time, teleport) or live character appearance - menu options bound to those remain Unfinished and cannot be built.",
            });

            findings.Add(new CompatibilityFinding
            {
                Severity = "Warning",
                Message = "The Controller tab records intended button labels as project documentation only - ENKISH RTM has no live PS4 controller-input API, so no binding here is wired to a real input device.",
            });

            return findings;
        }
    }
}
