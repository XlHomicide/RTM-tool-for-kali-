using System.Linq;
using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class ModMenuProjectEditorTests
    {
        [Fact]
        public void CreateNewProject_HasOneRootMenu()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");

            Assert.Equal("My Menu", project.Name);
            Assert.Single(project.Menus);
            Assert.Equal(project.RootMenuId, project.Menus[0].Id);
        }

        [Fact]
        public void AddSubmenu_AddsMenuAndLinkingOption()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");

            MenuDefinition submenu = ModMenuProjectEditor.AddSubmenu(project, project.RootMenuId, "Weapons");

            Assert.Equal(2, project.Menus.Count);
            MenuOption link = ModMenuProjectEditor.FindMenu(project, project.RootMenuId)!.Options.Single();
            Assert.Equal(MenuOptionType.Submenu, link.Type);
            Assert.Equal(submenu.Id, link.SubmenuId);
        }

        [Fact]
        public void AddOption_AppendsToMenu()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");

            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "Toggle god mode", Type = MenuOptionType.Toggle });

            Assert.Single(ModMenuProjectEditor.FindMenu(project, project.RootMenuId)!.Options);
        }

        [Fact]
        public void RemoveOption_SubmenuType_AlsoRemovesChildMenu()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            MenuDefinition submenu = ModMenuProjectEditor.AddSubmenu(project, project.RootMenuId, "Weapons");
            string linkOptionId = ModMenuProjectEditor.FindMenu(project, project.RootMenuId)!.Options[0].Id;

            bool removed = ModMenuProjectEditor.RemoveOption(project, project.RootMenuId, linkOptionId);

            Assert.True(removed);
            Assert.Null(ModMenuProjectEditor.FindMenu(project, submenu.Id));
            Assert.Single(project.Menus);
        }

        [Fact]
        public void DuplicateOption_CreatesIndependentCopyNextToOriginal()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            MenuOption original = ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "Give weapon", Type = MenuOptionType.Button });

            MenuOption clone = ModMenuProjectEditor.DuplicateOption(project, project.RootMenuId, original.Id);

            var options = ModMenuProjectEditor.FindMenu(project, project.RootMenuId)!.Options;
            Assert.Equal(2, options.Count);
            Assert.Equal("Give weapon (copy)", clone.Label);
            Assert.NotEqual(original.Id, clone.Id);
        }

        [Fact]
        public void DuplicateOption_SubmenuType_BecomesButtonNotSharedSubmenu()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddSubmenu(project, project.RootMenuId, "Weapons");
            MenuOption original = ModMenuProjectEditor.FindMenu(project, project.RootMenuId)!.Options[0];

            MenuOption clone = ModMenuProjectEditor.DuplicateOption(project, project.RootMenuId, original.Id);

            Assert.Equal(MenuOptionType.Button, clone.Type);
            Assert.Null(clone.SubmenuId);
        }

        [Fact]
        public void ReorderOption_MovesToNewIndex()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            MenuOption a = ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "A" });
            MenuOption b = ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "B" });

            ModMenuProjectEditor.ReorderOption(project, project.RootMenuId, b.Id, 0);

            var options = ModMenuProjectEditor.FindMenu(project, project.RootMenuId)!.Options;
            Assert.Equal("B", options[0].Label);
            Assert.Equal("A", options[1].Label);
        }

        [Fact]
        public void FindParentMenu_ForSubmenu_ReturnsTheMenuThatLinksToIt()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            MenuDefinition submenu = ModMenuProjectEditor.AddSubmenu(project, project.RootMenuId, "Weapons");

            MenuDefinition? parent = ModMenuProjectEditor.FindParentMenu(project, submenu.Id);

            Assert.NotNull(parent);
            Assert.Equal(project.RootMenuId, parent!.Id);
        }

        [Fact]
        public void FindParentMenu_ForRootMenu_ReturnsNull()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");

            MenuDefinition? parent = ModMenuProjectEditor.FindParentMenu(project, project.RootMenuId);

            Assert.Null(parent);
        }

        [Fact]
        public void FindParentMenu_ForNestedSubmenu_ReturnsItsDirectParentNotTheRoot()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            MenuDefinition weapons = ModMenuProjectEditor.AddSubmenu(project, project.RootMenuId, "Weapons");
            MenuDefinition pistols = ModMenuProjectEditor.AddSubmenu(project, weapons.Id, "Pistols");

            MenuDefinition? parent = ModMenuProjectEditor.FindParentMenu(project, pistols.Id);

            Assert.NotNull(parent);
            Assert.Equal(weapons.Id, parent!.Id);
        }
    }
}
