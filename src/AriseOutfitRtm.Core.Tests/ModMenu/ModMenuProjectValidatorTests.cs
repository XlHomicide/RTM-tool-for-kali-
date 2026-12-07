using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class ModMenuProjectValidatorTests
    {
        [Fact]
        public void Validate_FreshProject_HasNoErrors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            var issues = ModMenuProjectValidator.Validate(project);
            Assert.DoesNotContain(issues, i => i.Severity == "Error");
        }

        [Fact]
        public void Validate_UnreachableMenu_Warns()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            project.Menus.Add(new MenuDefinition { Title = "Orphan" });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Warning" && i.Message.Contains("not reachable"));
        }

        [Fact]
        public void Validate_SubmenuOptionWithMissingTarget_Errors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "Broken", Type = MenuOptionType.Submenu, SubmenuId = "missing-id" });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Error" && i.Message.Contains("missing submenu"));
        }

        [Fact]
        public void Validate_IntSliderMinNotLessThanMax_Errors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "Bad slider", Type = MenuOptionType.IntSlider, MinInt = 10, MaxInt = 10 });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Error" && i.Message.Contains("minimum must be less than maximum"));
        }

        [Fact]
        public void Validate_ListWithNoItems_Errors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "Empty list", Type = MenuOptionType.List });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Error" && i.Message.Contains("no items"));
        }

        [Fact]
        public void Validate_BoundToUnfinishedFeature_Errors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "Weather", Type = MenuOptionType.Button, BoundFeatureActionId = "world.weather" });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Error" && i.Message.Contains("not a verified feature"));
        }

        [Fact]
        public void Validate_BoundToVerifiedFeature_NoErrors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "Cash", Type = MenuOptionType.Button, BoundFeatureActionId = "player.setcash" });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.DoesNotContain(issues, i => i.Severity == "Error");
        }

        [Fact]
        public void Validate_ZeroWidthAppearance_Errors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            project.Appearance.Width = 0;

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Error" && i.Message.Contains("width"));
        }
    }
}
