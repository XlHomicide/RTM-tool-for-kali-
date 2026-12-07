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
            File.WriteAllText(Path.Combine(outputDirectory, "README.txt"), ReadmeText + BuildCompatibilitySection(project));

            return (true, issues);
        }

        private static string BuildCompatibilitySection(ModMenuProject project)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("\r\nTARGET\r\n");
            sb.Append($"  Game: {project.TargetGame}\r\n");
            sb.Append($"  Platform: {project.Platform}\r\n");
            sb.Append($"  Game version: {project.GameVersion}\r\n");
            sb.Append($"  Scripting environment: {project.ScriptingEnvironment}\r\n");

            sb.Append("\r\nCOMPATIBILITY FINDINGS\r\n");
            foreach (CompatibilityFinding finding in CompatibilityManager.Evaluate(project))
                sb.Append($"  [{finding.Severity}] {finding.Message}\r\n");

            sb.Append("\r\nCONTROLLER MAPPING (documentation only - not a live input binding)\r\n");
            sb.Append($"  Open menu: {project.Controller.OpenMenu}\r\n");
            sb.Append($"  Close menu: {project.Controller.CloseMenu}\r\n");
            sb.Append($"  Navigate up/down/left/right: {project.Controller.NavigateUp} / {project.Controller.NavigateDown} / {project.Controller.NavigateLeft} / {project.Controller.NavigateRight}\r\n");
            sb.Append($"  Select / Back: {project.Controller.Select} / {project.Controller.Back}\r\n");
            sb.Append($"  Previous/Next page: {project.Controller.PreviousPage} / {project.Controller.NextPage}\r\n");
            sb.Append($"  Increase/Decrease value: {project.Controller.IncreaseValue} / {project.Controller.DecreaseValue}\r\n");

            return sb.ToString();
        }
    }
}
