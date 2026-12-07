using System.Linq;
using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class CompatibilityManagerTests
    {
        [Fact]
        public void Evaluate_DefaultProject_ReportsVerifiedTargetMatch()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            var findings = CompatibilityManager.Evaluate(project);
            Assert.Contains(findings, f => f.Severity == "Info" && f.Message.Contains("only combination this project has investigated"));
        }

        [Fact]
        public void Evaluate_UnverifiedTarget_Warns()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            project.Platform = "Xbox One";

            var findings = CompatibilityManager.Evaluate(project);
            Assert.Contains(findings, f => f.Severity == "Warning" && f.Message.Contains("has not been investigated"));
        }

        [Fact]
        public void Evaluate_AlwaysReportsNoPs4SdkWarning()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            var findings = CompatibilityManager.Evaluate(project);
            Assert.Contains(findings, f => f.Message.Contains("No PS4 homebrew SDK"));
        }

        [Fact]
        public void Evaluate_AlwaysReportsCscFormatWarning()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            var findings = CompatibilityManager.Evaluate(project);
            Assert.Contains(findings, f => f.Message.Contains(".csc script format"));
        }
    }
}
