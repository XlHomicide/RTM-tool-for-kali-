using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AriseOutfitRtm.Gui
{
    public partial class MainWindow
    {
        private void ArenaWarsNavButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
            => ShowStudioPage(ArenaWarsPage, ArenaWarsNavButton);

        private void DashboardArenaWarsButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
            => ShowStudioPage(ArenaWarsPage, ArenaWarsNavButton);

        private void RefreshArenaConnectionStatus()
        {
            if (!windowInitialized)
                return;

            bool ps4Connected = session.Connection.IsConnected;
            ArenaConnectionStatusLabel.Text = ps4Connected
                ? $"PS4: connected ({IpTextBox.Text})"
                : "PS4: not connected";
            ArenaGameStatusLabel.Text = attached
                ? $"GTA V: attached ({PatchLabel.Text})"
                : "GTA V: not attached";
        }

        private void ArenaWorkshopCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized || ArenaWorkshopCombo.SelectedItem is not ComboBoxItem item)
                return;

            ArenaSelectedSlotLabel.Text = $"Workshop filter: {item.Content}    Bay: —";
            // Keep any local draft intact when switching workshop filters.
            ArenaEditorStatusLabel.Text = $"Workshop filter set to {item.Content}. No Arena slot data is available to display.";
        }

        private void ArenaReloadButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            RefreshArenaConnectionStatus();
            ArenaSlotCountLabel.Text = "No verified slot data loaded (this does not mean the workshop is empty).";

            if (!session.Connection.IsConnected)
                ArenaEditorStatusLabel.Text = "Connect to the PS4 using the main RTM toolbar. Arena slot reading remains unavailable until a verified reader is added.";
            else if (!attached)
                ArenaEditorStatusLabel.Text = "The PS4 is connected, but GTA V is not attached. No Arena memory read was attempted.";
            else
                ArenaEditorStatusLabel.Text = "GTA V is attached. This project has no verified Arena Workshop slot map or vehicle-name reader, so no memory read was attempted.";

            Log("Arena Wars: reload requested; no Arena memory read was made because its slot mapping is not verified.");
        }

        private void ArenaNewNameTextBox_TextChanged(object? sender, TextChangedEventArgs e)
        {
            if (windowInitialized)
                RefreshArenaNamePreview();
        }

        private void RefreshArenaNamePreview()
        {
            string draft = ArenaNewNameTextBox.Text ?? string.Empty;
            ArenaNamePreviewText.Text = string.IsNullOrWhiteSpace(draft) ? "Name preview" : draft;

            if (string.IsNullOrWhiteSpace(draft))
            {
                ArenaValidationLabel.Text = "Enter a draft name. Game encoding and limits are not verified.";
                ArenaValidationLabel.Foreground = Brushes.Gray;
                ArenaApplyButton.IsEnabled = false;
                return;
            }

            if (draft.Any(char.IsControl))
            {
                ArenaValidationLabel.Text = "Draft contains a control character and cannot be previewed as a valid name.";
                ArenaValidationLabel.Foreground = Brushes.OrangeRed;
                ArenaApplyButton.IsEnabled = false;
                return;
            }

            ArenaValidationLabel.Text = "Draft is valid for local preview only. Arena encoding, length limits and a safe write target are unverified.";
            ArenaValidationLabel.Foreground = Brushes.Gray;
            ArenaApplyButton.IsEnabled = false;
        }

        private void ArenaResetButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ArenaNewNameTextBox.Text = string.Empty;
            ArenaClearColorButton_Click(null, e);
            ArenaPreviewSizeCombo.SelectedIndex = 1;
            ArenaEditorStatusLabel.Text = "Local draft reset. Current Arena name cannot be read until a verified slot reader is available.";
        }

        private async void ArenaCopyButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string draft = ArenaNewNameTextBox.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(draft))
            {
                ArenaEditorStatusLabel.Text = "Enter a name before copying it.";
                return;
            }
            if (draft.Any(char.IsControl))
            {
                ArenaEditorStatusLabel.Text = "Remove control characters before copying this draft.";
                return;
            }

            try
            {
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                if (clipboard == null)
                {
                    ArenaEditorStatusLabel.Text = "Clipboard is unavailable in this desktop session.";
                    return;
                }

                await clipboard.SetTextAsync(draft);
                ArenaEditorStatusLabel.Text = "Draft copied to the clipboard. It has not been written to the console.";
            }
            catch (Exception ex)
            {
                ArenaEditorStatusLabel.Text = "Could not copy draft: " + ex.Message;
            }
        }

        private void ArenaBasicColorButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (sender is not Button button || button.Tag is not string hex)
                return;

            ArenaNamePreviewText.Foreground = new SolidColorBrush(Color.Parse(hex));
            ArenaColorPreviewLabel.Text = $"Preview colour: {button.Content} ({hex}) — local preview only";
        }

        private void ArenaClearColorButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ArenaNamePreviewText.Foreground = new SolidColorBrush(Color.Parse("#C9CFD6"));
            ArenaColorPreviewLabel.Text = "Preview colour: Silver — local preview only";
        }

        private void ArenaHudColorSearchBox_TextChanged(object? sender, TextChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            string query = ArenaHudColorSearchBox.Text?.Trim() ?? string.Empty;
            ArenaHudColorStatusLabel.Text = string.IsNullOrEmpty(query)
                ? "No verified 235-entry HUD colour catalog is present; results are intentionally empty."
                : $"Cannot search for ‘{query}’: no verified HUD colour definitions are present.";
        }

        private void ArenaPreviewSizeCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized || ArenaPreviewSizeCombo.SelectedItem is not ComboBoxItem item ||
                !double.TryParse(item.Tag?.ToString(), out double size))
                return;

            ArenaNamePreviewText.FontSize = size;
        }
    }
}
