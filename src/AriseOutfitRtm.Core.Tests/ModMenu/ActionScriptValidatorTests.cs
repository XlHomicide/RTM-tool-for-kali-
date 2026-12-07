using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class ActionScriptValidatorTests
    {
        [Fact]
        public void Validate_EmptyNamelessScript_NoStepsStillFlagsName()
        {
            var script = new ActionScript { Name = "" };
            var issues = ActionScriptValidator.Validate(script);
            Assert.Contains(issues, i => i.Contains("no name"));
        }

        [Fact]
        public void Validate_UnknownFeatureAction_ReportsIssue()
        {
            var script = new ActionScript
            {
                Name = "Test",
                Steps = { new ActionScriptStep { FeatureActionId = "does.not.exist" } },
            };

            var issues = ActionScriptValidator.Validate(script);
            Assert.Contains(issues, i => i.Contains("unknown feature action"));
        }

        [Fact]
        public void Validate_UnfinishedFeatureAction_ReportsIssue()
        {
            var script = new ActionScript
            {
                Name = "Test",
                Steps = { new ActionScriptStep { FeatureActionId = "world.weather" } },
            };

            var issues = ActionScriptValidator.Validate(script);
            Assert.Contains(issues, i => i.Contains("not a verified feature"));
        }

        [Fact]
        public void Validate_MissingRequiredParameter_ReportsIssue()
        {
            var script = new ActionScript
            {
                Name = "Test",
                Steps = { new ActionScriptStep { FeatureActionId = "player.setcash" } },
            };

            var issues = ActionScriptValidator.Validate(script);
            Assert.Contains(issues, i => i.Contains("missing required parameter"));
        }

        [Fact]
        public void Validate_ValidStepWithAllParameters_NoIssues()
        {
            var script = new ActionScript
            {
                Name = "Test",
                Steps =
                {
                    new ActionScriptStep
                    {
                        FeatureActionId = "player.setcash",
                        Parameters = { ["character"] = "Michael", ["amount"] = "1000000" },
                    },
                },
            };

            var issues = ActionScriptValidator.Validate(script);
            Assert.Empty(issues);
        }
    }
}
