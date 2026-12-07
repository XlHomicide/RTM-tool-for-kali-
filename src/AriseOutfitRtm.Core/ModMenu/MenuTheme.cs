using System.Collections.Generic;

namespace AriseOutfitRtm.Core.ModMenu
{
    /// <summary>A named, reusable colour/style preset for a project's MenuAppearance (section 10 of the brief).</summary>
    public sealed class MenuTheme
    {
        public string Name { get; set; } = string.Empty;
        public string BackgroundColorHex { get; set; } = "#1A1A1AFF";
        public string TextColorHex { get; set; } = "#FFFFFFFF";
        public string HighlightColorHex { get; set; } = "#C8102EFF";
        public string SelectedTextColorHex { get; set; } = "#FFFFFFFF";
        public string HeaderColorHex { get; set; } = "#1A1A1AFF";
        public string FooterColorHex { get; set; } = "#1A1A1AFF";
        public string BorderColorHex { get; set; } = "#C8102EFF";
    }

    public static class ThemePresets
    {
        /// <summary>Built-in presets kept available in every project. "ENKISH Default" matches this app's own branding.</summary>
        public static IReadOnlyList<MenuTheme> Defaults { get; } = new List<MenuTheme>
        {
            new()
            {
                Name = "ENKISH Default",
                BackgroundColorHex = "#1A1A1AFF",
                TextColorHex = "#FFFFFFFF",
                HighlightColorHex = "#C8102EFF",
                SelectedTextColorHex = "#FFFFFFFF",
                HeaderColorHex = "#1A1A1AFF",
                FooterColorHex = "#1A1A1AFF",
                BorderColorHex = "#C8102EFF",
            },
            new()
            {
                Name = "Crimson Steel",
                BackgroundColorHex = "#0D0D0DFF",
                TextColorHex = "#E6E6E6FF",
                HighlightColorHex = "#8B0000FF",
                SelectedTextColorHex = "#FFFFFFFF",
                HeaderColorHex = "#2A0000FF",
                FooterColorHex = "#0D0D0DFF",
                BorderColorHex = "#8B0000FF",
            },
            new()
            {
                Name = "Electric Blue",
                BackgroundColorHex = "#101418FF",
                TextColorHex = "#DCEBFFFF",
                HighlightColorHex = "#1E90FFFF",
                SelectedTextColorHex = "#FFFFFFFF",
                HeaderColorHex = "#101D2BFF",
                FooterColorHex = "#101418FF",
                BorderColorHex = "#1E90FFFF",
            },
            new()
            {
                Name = "Silver Steel",
                BackgroundColorHex = "#1C1C1CFF",
                TextColorHex = "#F2F2F2FF",
                HighlightColorHex = "#B0B0B0FF",
                SelectedTextColorHex = "#1A1A1AFF",
                HeaderColorHex = "#2B2B2BFF",
                FooterColorHex = "#1C1C1CFF",
                BorderColorHex = "#B0B0B0FF",
            },
        };
    }
}
