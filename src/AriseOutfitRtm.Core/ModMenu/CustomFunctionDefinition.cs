using System;
using System.Collections.Generic;

namespace AriseOutfitRtm.Core.ModMenu
{
    public sealed class FunctionParameterDefinition
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = "string";
        public string DefaultValue { get; set; } = string.Empty;
    }

    /// <summary>
    /// A project-defined function a menu option can call (section 5/8 of the brief: the Feature
    /// Builder and the function/action system). A function is only ever actually "connected to a
    /// real implementation" when BackendFeatureId names a Verified FeatureLibrary entry - the
    /// validator enforces that distinction. With BackendFeatureId left empty, the function is a
    /// documented placeholder: visible and reusable across the project, but never executable.
    /// </summary>
    public sealed class CustomFunctionDefinition
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<FunctionParameterDefinition> Parameters { get; set; } = new();
        public string ReturnType { get; set; } = "void";

        /// <summary>Ids of other CustomFunctionDefinitions or FeatureActionDefinitions this function depends on.</summary>
        public List<string> DependencyIds { get; set; } = new();

        /// <summary>Optional: id of a Verified FeatureLibrary entry this function actually calls. Empty = placeholder only.</summary>
        public string? BackendFeatureId { get; set; }

        public string Documentation { get; set; } = string.Empty;
    }
}
