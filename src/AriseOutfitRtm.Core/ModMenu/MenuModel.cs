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
    public sealed class MenuAppearance
    {
        public string Title { get; set; } = "My Menu";
        public string Subtitle { get; set; } = string.Empty;
        public string BackgroundColorHex { get; set; } = "#1A1A1AFF";
        public string TextColorHex { get; set; } = "#FFFFFFFF";
        public string HighlightColorHex { get; set; } = "#C8102EFF";
        public string SelectedTextColorHex { get; set; } = "#FFFFFFFF";
        public string HeaderText { get; set; } = string.Empty;
        public string FooterText { get; set; } = string.Empty;
        public double PositionX { get; set; } = 0.05;
        public double PositionY { get; set; } = 0.05;
        public double Width { get; set; } = 420;
        public string FontFamily { get; set; } = "Default";
        public double FontSize { get; set; } = 14;
        public string TextAlignment { get; set; } = "Left";
        public double OptionSpacing { get; set; } = 4;
        public bool ScrollingEnabled { get; set; } = true;
        public int VisibleOptionCount { get; set; } = 10;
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
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
    }
}
