using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class ExtendedOptionTypeTests
    {
        [Fact]
        public void Validate_ManualNumberInput_MinNotLessThanMax_Errors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption
            {
                Label = "Speed",
                Type = MenuOptionType.ManualNumberInput,
                MinFloat = 5,
                MaxFloat = 5,
            });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Error" && i.Message.Contains("minimum must be less than maximum"));
        }

        [Fact]
        public void Validate_Timer_ZeroDuration_Errors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption
            {
                Label = "Countdown",
                Type = MenuOptionType.Timer,
                TimerSeconds = 0,
            });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Error" && i.Message.Contains("timer duration must be greater than zero"));
        }

        [Fact]
        public void Validate_MultiSelect_NoItems_Errors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption
            {
                Label = "Flags",
                Type = MenuOptionType.MultiSelect,
            });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Error" && i.Message.Contains("no items"));
        }

        [Fact]
        public void DuplicateOption_CarriesNewMetadataFields()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            MenuOption original = ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption
            {
                Label = "Speed",
                Prefix = ">",
                Suffix = "x",
                DecimalPlaces = 2,
                AllowManualEntry = false,
            });

            MenuOption clone = ModMenuProjectEditor.DuplicateOption(project, project.RootMenuId, original.Id);

            Assert.Equal(">", clone.Prefix);
            Assert.Equal("x", clone.Suffix);
            Assert.Equal(2, clone.DecimalPlaces);
            Assert.False(clone.AllowManualEntry);
        }
    }
}
