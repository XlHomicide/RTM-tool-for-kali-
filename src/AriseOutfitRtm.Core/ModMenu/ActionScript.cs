using System;
using System.Collections.Generic;

namespace AriseOutfitRtm.Core.ModMenu
{
    public sealed class ActionScriptStep
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string FeatureActionId { get; set; } = string.Empty;
        public Dictionary<string, string> Parameters { get; set; } = new();
        public string Comment { get; set; } = string.Empty;
    }

    /// <summary>
    /// ENKISH RTM's own automation format: an ordered list of calls into this app's already-verified
    /// Story Mode save-editor / outfit live-memory backend (see FeatureLibrary). This is NOT a CSC,
    /// PRX or SPRX script, is never sent to or executed on the PS4, and does not run inside GTA V -
    /// every step runs inside ENKISH RTM itself, exactly like using the Story Mode Studio or Outfit
    /// Studio tabs by hand, just scripted as a sequence.
    /// </summary>
    public sealed class ActionScript
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = string.Empty;
        public List<ActionScriptStep> Steps { get; set; } = new();
    }

    public static class ActionScriptValidator
    {
        public static List<string> Validate(ActionScript script)
        {
            var issues = new List<string>();

            if (string.IsNullOrWhiteSpace(script.Name))
                issues.Add("Script has no name.");

            for (int i = 0; i < script.Steps.Count; i++)
            {
                ActionScriptStep step = script.Steps[i];
                FeatureActionDefinition? action = FeatureLibrary.Find(step.FeatureActionId);

                if (action == null)
                {
                    issues.Add($"Step {i + 1}: references unknown feature action '{step.FeatureActionId}'.");
                    continue;
                }

                if (action.Status != FeatureStatus.Verified)
                {
                    issues.Add($"Step {i + 1}: '{action.Label}' is not a verified feature and cannot be used in a script.");
                    continue;
                }

                foreach (string requiredParam in action.ParameterNames)
                {
                    if (!step.Parameters.ContainsKey(requiredParam) || string.IsNullOrWhiteSpace(step.Parameters[requiredParam]))
                        issues.Add($"Step {i + 1}: '{action.Label}' is missing required parameter '{requiredParam}'.");
                }
            }

            return issues;
        }
    }
}
