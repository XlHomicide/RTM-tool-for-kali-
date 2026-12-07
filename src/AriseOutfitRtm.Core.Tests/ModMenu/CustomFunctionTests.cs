using System.Linq;
using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class CustomFunctionTests
    {
        [Fact]
        public void AddCustomFunction_AddsToProject()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            CustomFunctionDefinition function = ModMenuProjectEditor.AddCustomFunction(project, "set_weather");

            Assert.Single(project.CustomFunctions);
            Assert.Equal("set_weather", function.Name);
        }

        [Fact]
        public void DuplicateCustomFunction_CreatesIndependentCopy()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            CustomFunctionDefinition original = ModMenuProjectEditor.AddCustomFunction(project, "give_cash");
            original.Parameters.Add(new FunctionParameterDefinition { Name = "amount", Type = "int" });

            CustomFunctionDefinition copy = ModMenuProjectEditor.DuplicateCustomFunction(project, original.Id);

            Assert.Equal(2, project.CustomFunctions.Count);
            Assert.Equal("give_cash (copy)", copy.Name);
            copy.Parameters.Clear();
            Assert.Single(original.Parameters);
        }

        [Fact]
        public void RemoveCustomFunction_RemovesIt()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            CustomFunctionDefinition function = ModMenuProjectEditor.AddCustomFunction(project, "temp");

            Assert.True(ModMenuProjectEditor.RemoveCustomFunction(project, function.Id));
            Assert.Empty(project.CustomFunctions);
        }

        [Fact]
        public void Validate_PlaceholderFunction_Warns()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddCustomFunction(project, "unimplemented");

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Warning" && i.Message.Contains("is a placeholder"));
        }

        [Fact]
        public void Validate_FunctionBoundToVerifiedFeature_NoError()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            CustomFunctionDefinition function = ModMenuProjectEditor.AddCustomFunction(project, "give_cash");
            function.BackendFeatureId = "player.setcash";

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.DoesNotContain(issues, i => i.Severity == "Error" && i.Message.Contains("give_cash"));
        }

        [Fact]
        public void Validate_FunctionBoundToUnfinishedFeature_Errors()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            CustomFunctionDefinition function = ModMenuProjectEditor.AddCustomFunction(project, "set_weather");
            function.BackendFeatureId = "world.weather";

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Error" && i.Message.Contains("not a verified feature"));
        }

        [Fact]
        public void Validate_CustomFunctionCallOption_RequiresValidFunctionId()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "Call", Type = MenuOptionType.CustomFunctionCall });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.Contains(issues, i => i.Severity == "Error" && i.Message.Contains("does not point to a valid custom function"));
        }

        [Fact]
        public void Validate_CustomFunctionCallOption_WithValidFunctionId_NoError()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            CustomFunctionDefinition function = ModMenuProjectEditor.AddCustomFunction(project, "my_func");
            ModMenuProjectEditor.AddOption(project, project.RootMenuId, new MenuOption { Label = "Call", Type = MenuOptionType.CustomFunctionCall, BoundCustomFunctionId = function.Id });

            var issues = ModMenuProjectValidator.Validate(project);
            Assert.DoesNotContain(issues, i => i.Severity == "Error" && i.Message.Contains("does not point to a valid custom function"));
        }
    }
}
