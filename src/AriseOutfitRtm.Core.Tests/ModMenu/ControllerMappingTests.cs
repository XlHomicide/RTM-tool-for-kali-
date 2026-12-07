using System;
using System.IO;
using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class ControllerMappingTests : IDisposable
    {
        private readonly string tempDir;
        private readonly ModMenuProjectStore store;

        public ControllerMappingTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-modmenu-controller-tests-" + Guid.NewGuid());
            store = new ModMenuProjectStore(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void ControllerMapping_DefaultsToNotSet()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            Assert.Equal("Not set", project.Controller.OpenMenu);
        }

        [Fact]
        public void ControllerMapping_PersistsThroughSaveAndLoad()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            project.Controller.OpenMenu = "D-Pad Up + Options";
            project.Controller.Select = "Cross";

            store.Save(project);
            ModMenuProject loaded = store.Load("My Menu");

            Assert.Equal("D-Pad Up + Options", loaded.Controller.OpenMenu);
            Assert.Equal("Cross", loaded.Controller.Select);
        }
    }
}
