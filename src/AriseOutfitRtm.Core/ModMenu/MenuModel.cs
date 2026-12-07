using System;
using System.Collections.Generic;

namespace AriseOutfitRtm.Core.ModMenu
{
    public enum MenuOptionType
    {
        Button,
        Toggle,
        IntSlider,
        FloatSlider,
        List,
        Confirm,
        Submenu,
        ManualNumberInput,
        TextDisplay,
        InfoDisplay,
        Timer,
        MultiSelect,
        CustomFunctionCall,
    }

    public sealed class MenuOption
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Label { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public MenuOptionType Type { get; set; } = MenuOptionType.Button;
        public bool Enabled { get; set; } = true;

        public bool DefaultBool { get; set; }

        public int MinInt { get; set; }
        public int MaxInt { get; set; } = 100;
        public int DefaultInt { get; set; }

        public float MinFloat { get; set; }
        public float MaxFloat { get; set; } = 1f;
        public float DefaultFloat { get; set; }

        public List<string> ListItems { get; set; } = new();
        public int DefaultListIndex { get; set; }

        public string ConfirmPrompt { get; set; } = string.Empty;

        /// <summary>Set when Type == Submenu: the id of the MenuDefinition this option opens.</summary>
        public string? SubmenuId { get; set; }

        /// <summary>Optional: id of a FeatureActionDefinition this option is bound to (see FeatureLibrary).</summary>
        public string? BoundFeatureActionId { get; set; }

        /// <summary>Optional: id of an ActionScript this option runs instead of/alongside a single feature.</summary>
        public string? BoundActionScriptId { get; set; }

        /// <summary>Set when Type == CustomFunctionCall: the id of a CustomFunctionDefinition in the project's function library.</summary>
        public string? BoundCustomFunctionId { get; set; }

        /// <summary>Seconds for Type == Timer. Must be greater than zero.</summary>
        public double TimerSeconds { get; set; } = 1;

        // ---- Numerical display/behaviour metadata (section 3 of the brief). These only affect how
        // the Menu Designer's own preview formats a value and what it records as intended behaviour -
        // they are not evidence that manual entry or controller adjustment is wired to a live PS4 input.
        public string Prefix { get; set; } = string.Empty;
        public string Suffix { get; set; } = string.Empty;
        public int DecimalPlaces { get; set; }
        public bool AllowManualEntry { get; set; } = true;
        public bool AllowControllerAdjustment { get; set; } = true;
        public bool Persistent { get; set; } = true;
        public bool ResetOnExit { get; set; }
    }

    public sealed class MenuDefinition
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = string.Empty;
        public List<MenuOption> Options { get; set; } = new();
    }

    /// <summary>
    /// Design-time visual settings for a project's menu(s). This only controls how the
    /// Menu Designer's own live preview panel draws the menu inside ENKISH RTM - it is not
    /// a claim about how (or whether) the menu would be rendered on PS4, since this project
    /// has no verified in-game rendering path.
    /// </summary>
    public enum MenuLayoutKind
    {
        Vertical,
        Horizontal,
        Compact,
        Expanded,
        Custom,
    }

    public sealed class MenuAppearance
    {
        public string Title { get; set; } = "My Menu";
        public string Subtitle { get; set; } = string.Empty;
        public string BackgroundColorHex { get; set; } = "#1A1A1AFF";
        public string TextColorHex { get; set; } = "#FFFFFFFF";
        public string HighlightColorHex { get; set; } = "#C8102EFF";
        public string SelectedTextColorHex { get; set; } = "#FFFFFFFF";
        public string HeaderColorHex { get; set; } = "#1A1A1AFF";
        public string FooterColorHex { get; set; } = "#1A1A1AFF";
        public string BorderColorHex { get; set; } = "#C8102EFF";
        public string HeaderText { get; set; } = string.Empty;
        public string FooterText { get; set; } = string.Empty;
        public double PositionX { get; set; } = 0.05;
        public double PositionY { get; set; } = 0.05;
        public double Width { get; set; } = 420;
        public double HeaderHeight { get; set; } = 48;
        public double FooterHeight { get; set; } = 28;
        public double OptionHeight { get; set; } = 32;
        public string FontFamily { get; set; } = "Default";
        public double FontSize { get; set; } = 14;
        public string TextAlignment { get; set; } = "Left";
        public string HeaderAlignment { get; set; } = "Left";
        public double OptionSpacing { get; set; } = 4;
        public bool ScrollingEnabled { get; set; } = true;
        public int VisibleOptionCount { get; set; } = 10;
        public MenuLayoutKind Layout { get; set; } = MenuLayoutKind.Vertical;
        public bool ShowPageIndicators { get; set; } = true;
        public bool ShowOptionCounters { get; set; } = true;
        public bool FooterShowsVersion { get; set; } = true;
        public bool FooterShowsCurrentSubmenu { get; set; } = true;
        public bool FooterShowsSelectedDescription { get; set; } = true;
    }

    /// <summary>
    /// Project-level documentation of intended controller bindings. ENKISH RTM has no live PS4
    /// controller-input API; these are plain text labels recorded in the project and written into
    /// the build output as documentation only - nothing here is wired to a real input device.
    /// </summary>
    public sealed class ControllerMapping
    {
        public string OpenMenu { get; set; } = "Not set";
        public string CloseMenu { get; set; } = "Not set";
        public string NavigateUp { get; set; } = "Not set";
        public string NavigateDown { get; set; } = "Not set";
        public string NavigateLeft { get; set; } = "Not set";
        public string NavigateRight { get; set; } = "Not set";
        public string Select { get; set; } = "Not set";
        public string Back { get; set; } = "Not set";
        public string PreviousPage { get; set; } = "Not set";
        public string NextPage { get; set; } = "Not set";
        public string IncreaseValue { get; set; } = "Not set";
        public string DecreaseValue { get; set; } = "Not set";
    }

    public sealed class ModMenuProject
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public string RootMenuId { get; set; } = string.Empty;
        public List<MenuDefinition> Menus { get; set; } = new();
        public MenuAppearance Appearance { get; set; } = new();
        public List<ActionScript> ActionScripts { get; set; } = new();
        public List<CustomFunctionDefinition> CustomFunctions { get; set; } = new();
        public ControllerMapping Controller { get; set; } = new();
        public List<MenuTheme> SavedThemes { get; set; } = new();
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;

        // ---- Target metadata (section 1/13 of the brief). Only one combination is backed by any
        // verified finding in this project (see CompatibilityManager); these fields are free text so
        // a project *can* record a different target, but CompatibilityManager.Evaluate will warn that
        // it is unverified rather than silently treating it as supported.
        public string TargetGame { get; set; } = CompatibilityManager.VerifiedGame;
        public string GameVersion { get; set; } = CompatibilityManager.VerifiedGameVersion;
        public string Platform { get; set; } = CompatibilityManager.VerifiedPlatform;
        public string ScriptingEnvironment { get; set; } = CompatibilityManager.VerifiedScriptingEnvironment;
    }
}
