using System;
using System.IO;
using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class ModMenuPackagerTests : IDisposable
    {
        private readonly string tempDir;

        public ModMenuPackagerTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-modmenu-package-tests-" + Guid.NewGuid());
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Build_ValidProject_WritesProjectJsonAndReadme()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");

            (bool success, var issues) = ModMenuPackager.Build(project, tempDir);

            Assert.True(success);
            Assert.True(File.Exists(Path.Combine(tempDir, "project.json")));
            Assert.True(File.Exists(Path.Combine(tempDir, "README.txt")));
        }

        [Fact]
        public void Build_ReadmeDisclaimsPs4Executability()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuPackager.Build(project, tempDir);

            string readme = File.ReadAllText(Path.Combine(tempDir, "README.txt"));
            Assert.Contains("not a PS4-executable file", readme);
        }

        [Fact]
        public void Build_InvalidProject_DoesNotWriteFilesAndReturnsIssues()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            project.Appearance.Width = 0;

            (bool success, var issues) = ModMenuPackager.Build(project, tempDir);

            Assert.False(success);
            Assert.NotEmpty(issues);
            Assert.False(File.Exists(Path.Combine(tempDir, "project.json")));
        }
    }
}
