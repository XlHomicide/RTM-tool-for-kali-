using System;
using System.IO;
using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class ModMenuProjectStoreTests : IDisposable
    {
        private readonly string tempDir;
        private readonly ModMenuProjectStore store;

        public ModMenuProjectStoreTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-modmenu-store-tests-" + Guid.NewGuid());
            store = new ModMenuProjectStore(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Save_ThenLoad_RoundTrips()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu", "A test menu");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "Toggle", Type = MenuOptionType.Toggle });

            store.Save(project);
            ModMenuProject loaded = store.Load("My Menu");

            Assert.Equal("My Menu", loaded.Name);
            Assert.Equal("A test menu", loaded.Description);
            Assert.Single(loaded.Menus[0].Options);
        }

        [Fact]
        public void Save_CreatesVersionSnapshot()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            store.Save(project);

            Assert.Single(store.ListVersionSnapshots("My Menu"));
        }

        [Fact]
        public void Save_TrimsOldVersionSnapshotsPastCap()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            for (int i = 0; i < 25; i++)
            {
                store.Save(project);
                System.Threading.Thread.Sleep(2);
            }

            Assert.True(store.ListVersionSnapshots("My Menu").Count <= 20);
        }

        [Fact]
        public void ListProjectNames_ReturnsSavedProjects()
        {
            store.Save(ModMenuProjectEditor.CreateNewProject("Alpha"));
            store.Save(ModMenuProjectEditor.CreateNewProject("Beta"));

            var names = store.ListProjectNames();
            Assert.Contains("Alpha", names);
            Assert.Contains("Beta", names);
        }

        [Fact]
        public void Duplicate_CreatesIndependentCopy()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("Original");
            store.Save(project);

            ModMenuProject copy = store.Duplicate(project, "Copy");

            Assert.True(store.Exists("Copy"));
            copy.Description = "changed";
            Assert.NotEqual(copy.Description, store.Load("Original").Description);
        }

        [Fact]
        public void Delete_RemovesProject()
        {
            store.Save(ModMenuProjectEditor.CreateNewProject("ToDelete"));
            store.Delete("ToDelete");
            Assert.False(store.Exists("ToDelete"));
        }

        [Fact]
        public void ExportThenImport_RoundTrips()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("Exported");
            string exportPath = Path.Combine(tempDir, "exported.json");

            store.Export(project, exportPath);
            ModMenuProject imported = store.Import(exportPath);

            Assert.Equal("Exported", imported.Name);
            Assert.True(store.Exists("Exported"));
        }

        [Fact]
        public void BuildHistoryFor_AppendsAndLoads()
        {
            store.Save(ModMenuProjectEditor.CreateNewProject("My Menu"));
            var history = store.BuildHistoryFor("My Menu");

            history.Append(new BuildHistoryEntry { Success = true, ErrorCount = 0, WarningCount = 1 });

            Assert.Single(history.LoadAll());
        }
    }
}
