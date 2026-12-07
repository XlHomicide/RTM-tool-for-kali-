using System.Collections.Generic;
using System.Linq;

namespace AriseOutfitRtm.Core.ModMenu
{
    public sealed class ProjectValidationIssue
    {
        public string Severity { get; init; } = "Error";
        public string Message { get; init; } = string.Empty;
        public override string ToString() => $"[{Severity}] {Message}";
    }

    /// <summary>
    /// Checks a ModMenuProject's own structural consistency. This never contacts a PS4 or touches
    /// a save file - it only checks that the designed menu tree, option bindings and appearance
    /// values are internally coherent.
    /// </summary>
    public static class ModMenuProjectValidator
    {
        public static List<ProjectValidationIssue> Validate(ModMenuProject project)
        {
            var issues = new List<ProjectValidationIssue>();

            if (string.IsNullOrWhiteSpace(project.Name))
                issues.Add(new ProjectValidationIssue { Severity = "Error", Message = "Project has no name." });

            MenuDefinition? root = ModMenuProjectEditor.FindMenu(project, project.RootMenuId);
            if (root == null)
            {
                issues.Add(new ProjectValidationIssue { Severity = "Error", Message = "Project has no valid root menu." });
                return issues;
            }

            var reachable = new HashSet<string>();
            CollectReachable(project, root.Id, reachable);

            foreach (MenuDefinition menu in project.Menus)
            {
                if (!reachable.Contains(menu.Id))
                    issues.Add(new ProjectValidationIssue { Severity = "Warning", Message = $"Menu '{menu.Title}' is not reachable from the root menu." });

                var seenOptionIds = new HashSet<string>();
                foreach (MenuOption option in menu.Options)
                {
                    if (!seenOptionIds.Add(option.Id))
                        issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Menu '{menu.Title}' has a duplicate option id." });

                    ValidateOption(project, menu, option, issues);
                }
            }

            if (project.Appearance.Width <= 0)
                issues.Add(new ProjectValidationIssue { Severity = "Error", Message = "Appearance width must be greater than zero." });

            foreach (ActionScript script in project.ActionScripts)
            {
                foreach (string message in ActionScriptValidator.Validate(script))
                    issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Action script '{script.Name}': {message}" });
            }

            foreach (CustomFunctionDefinition function in project.CustomFunctions)
                ValidateCustomFunction(function, issues);

            foreach (CompatibilityFinding finding in CompatibilityManager.Evaluate(project))
                issues.Add(new ProjectValidationIssue { Severity = finding.Severity, Message = finding.Message });

            return issues;
        }

        private static void ValidateCustomFunction(CustomFunctionDefinition function, List<ProjectValidationIssue> issues)
        {
            if (string.IsNullOrWhiteSpace(function.Name))
                issues.Add(new ProjectValidationIssue { Severity = "Error", Message = "A custom function has no name." });

            if (string.IsNullOrEmpty(function.BackendFeatureId))
            {
                issues.Add(new ProjectValidationIssue { Severity = "Warning", Message = $"Function '{function.Name}' is a placeholder: it has no backend feature, so it cannot actually run anything yet." });
                return;
            }

            FeatureActionDefinition? backend = FeatureLibrary.Find(function.BackendFeatureId);
            if (backend == null)
                issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Function '{function.Name}' references an unknown backend feature." });
            else if (backend.Status != FeatureStatus.Verified)
                issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Function '{function.Name}' is bound to '{backend.Label}', which is not a verified feature." });
        }

        private static void ValidateOption(ModMenuProject project, MenuDefinition menu, MenuOption option, List<ProjectValidationIssue> issues)
        {
            if (string.IsNullOrWhiteSpace(option.Label))
                issues.Add(new ProjectValidationIssue { Severity = "Warning", Message = $"An option in menu '{menu.Title}' has no label." });

            switch (option.Type)
            {
                case MenuOptionType.Submenu:
                    if (string.IsNullOrEmpty(option.SubmenuId) || ModMenuProjectEditor.FindMenu(project, option.SubmenuId) == null)
                        issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Option '{option.Label}' in menu '{menu.Title}' points to a missing submenu." });
                    break;
                case MenuOptionType.IntSlider:
                    if (option.MinInt >= option.MaxInt)
                        issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Option '{option.Label}': minimum must be less than maximum." });
                    break;
                case MenuOptionType.FloatSlider:
                    if (option.MinFloat >= option.MaxFloat)
                        issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Option '{option.Label}': minimum must be less than maximum." });
                    break;
                case MenuOptionType.List:
                case MenuOptionType.MultiSelect:
                    if (option.ListItems.Count == 0)
                        issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Option '{option.Label}' is a list with no items." });
                    break;
                case MenuOptionType.Confirm:
                    if (string.IsNullOrWhiteSpace(option.ConfirmPrompt))
                        issues.Add(new ProjectValidationIssue { Severity = "Warning", Message = $"Option '{option.Label}' has no confirmation prompt text." });
                    break;
                case MenuOptionType.ManualNumberInput:
                    if (option.MinFloat >= option.MaxFloat)
                        issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Option '{option.Label}': minimum must be less than maximum." });
                    break;
                case MenuOptionType.Timer:
                    if (option.TimerSeconds <= 0)
                        issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Option '{option.Label}': timer duration must be greater than zero." });
                    break;
                case MenuOptionType.CustomFunctionCall:
                    if (string.IsNullOrEmpty(option.BoundCustomFunctionId) || !project.CustomFunctions.Any(f => f.Id == option.BoundCustomFunctionId))
                        issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Option '{option.Label}' does not point to a valid custom function." });
                    break;
            }

            if (!string.IsNullOrEmpty(option.BoundFeatureActionId))
            {
                FeatureActionDefinition? action = FeatureLibrary.Find(option.BoundFeatureActionId);
                if (action == null)
                    issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Option '{option.Label}' is bound to an unknown feature action." });
                else if (action.Status != FeatureStatus.Verified)
                    issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Option '{option.Label}' is bound to '{action.Label}', which is not a verified feature." });
            }

            if (!string.IsNullOrEmpty(option.BoundActionScriptId) && !project.ActionScripts.Any(s => s.Id == option.BoundActionScriptId))
                issues.Add(new ProjectValidationIssue { Severity = "Error", Message = $"Option '{option.Label}' is bound to an unknown action script." });
        }

        private static void CollectReachable(ModMenuProject project, string menuId, HashSet<string> reachable)
        {
            if (!reachable.Add(menuId))
                return;

            MenuDefinition? menu = ModMenuProjectEditor.FindMenu(project, menuId);
            if (menu == null)
                return;

            foreach (MenuOption option in menu.Options)
            {
                if (option.Type == MenuOptionType.Submenu && option.SubmenuId != null)
                    CollectReachable(project, option.SubmenuId, reachable);
            }
        }
    }
}
