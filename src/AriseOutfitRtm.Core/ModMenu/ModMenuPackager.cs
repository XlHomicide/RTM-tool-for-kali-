using System.IO;
using System.Linq;
using System.Text.Json;

namespace AriseOutfitRtm.Core.ModMenu
{
    /// <summary>
    /// "Builds" a mod-menu project into a portable ENKISH RTM project package. This is
    /// deliberately NOT a PS4-executable artifact: there is no verified CSC/PRX/SPRX build
    /// toolchain in this project (no PS4 homebrew SDK is available to compile against), so
    /// nothing here is produced pretending to be one. The package is only a validated,
    /// reopenable copy of the project's own JSON data, for backup/sharing between installs
    /// of ENKISH RTM itself.
    /// </summary>
    public static class ModMenuPackager
    {
        public const string ReadmeText =
            "This is an ENKISH GTA RTM mod-menu PROJECT package, not a PS4-executable file.\r\n" +
            "There is no verified CSC/PRX/SPRX build process in this project, so nothing in\r\n" +
            "this package runs natively on a PS4 or inside GTA V. Open project.json back in\r\n" +
            "ENKISH GTA RTM's Mod Menu Creator to continue working on it.\r\n";

        public static (bool Success, System.Collections.Generic.List<ProjectValidationIssue> Issues) Build(ModMenuProject project, string outputDirectory)
        {
            System.Collections.Generic.List<ProjectValidationIssue> issues = ModMenuProjectValidator.Validate(project);
            bool hasErrors = issues.Any(i => i.Severity == "Error");
            if (hasErrors)
                return (false, issues);

            Directory.CreateDirectory(outputDirectory);
            string json = JsonSerializer.Serialize(project, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Path.Combine(outputDirectory, "project.json"), json);
            File.WriteAllText(Path.Combine(outputDirectory, "README.txt"), ReadmeText);

            return (true, issues);
        }
    }
}
