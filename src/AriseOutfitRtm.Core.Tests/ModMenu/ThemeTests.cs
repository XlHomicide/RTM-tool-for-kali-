using System.Linq;
using AriseOutfitRtm.Core.ModMenu;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.ModMenu
{
    public class ThemeTests
    {
        [Fact]
        public void ThemePresets_IncludesEnkishDefault()
        {
            Assert.Contains(ThemePresets.Defaults, t => t.Name == "ENKISH Default");
        }

        [Fact]
        public void ApplyTheme_CopiesColoursIntoAppearance()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            MenuTheme theme = ThemePresets.Defaults.First(t => t.Name == "Electric Blue");

            ModMenuProjectEditor.ApplyTheme(project, theme);

            Assert.Equal(theme.HighlightColorHex, project.Appearance.HighlightColorHex);
            Assert.Equal(theme.BackgroundColorHex, project.Appearance.BackgroundColorHex);
        }

        [Fact]
        public void SaveAppearanceAsTheme_AddsToSavedThemes()
        {
            ModMenuProject project = ModMenuProjectEditor.CreateNewProject("My Menu");
            project.Appearance.HighlightColorHex = "#123456FF";

            MenuTheme saved = ModMenuProjectEditor.SaveAppearanceAsTheme(project, "My Theme");

            Assert.Single(project.SavedThemes);
            Assert.Equal("#123456FF", saved.HighlightColorHex);
        }
    }
}
