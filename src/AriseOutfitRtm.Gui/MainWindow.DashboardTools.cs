using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AriseOutfitRtm.Gui
{
    public partial class MainWindow
    {
        private readonly List<(TextBlock Label, Func<string> Availability)> dashboardAvailabilityLabels = new();

        private sealed record DashboardToolCard(
            string Title,
            string Description,
            Func<string> Availability,
            Action Open);

        private void BuildDashboardToolCards()
        {
            DashboardToolCardsPanel.Children.Clear();
            dashboardAvailabilityLabels.Clear();

            DashboardToolCard[] cards =
            {
                new("Outfit Studio", "Edit the active GTA V Online outfit and clothing components.",
                    () => attached ? "GTA V attached · v1.57 target" : "Needs PS4 and GTA V connection",
                    () => ShowStudioPage(OutfitStudioPage, OutfitStudioNavButton)),
                new("Vehicle Studio", "Keep local notes for vehicle names, models, plates and colours.",
                    () => "Available offline · local notes",
                    () => ShowStudioPage(VehicleStudioPage, VehicleStudioNavButton)),
                new("Arena Wars", "Draft and preview a vehicle name; no Arena memory writes are enabled.",
                    () => "Local preview · Arena reader unavailable",
                    () => ShowStudioPage(ArenaWarsPage, ArenaWarsNavButton)),
                new("Story Mode Studio", "Inspect and edit supported fields in local PS4 save files.",
                    () => "Available offline · local save files",
                    () => ShowStudioPage(StoryModeStudioPage, StoryModeStudioNavButton)),
                new("Memory Inspector", "Read process regions and investigate values without memory writes.",
                    () => attached ? "GTA V attached · read-only" : "Needs PS4 and GTA V connection",
                    () => ShowStudioPage(MemoryInspectorPage, MemoryInspectorNavButton)),
                new("Console Manager", "Manage local console profiles, connection checks and FTP browsing.",
                    () => session.Connection.IsConnected ? "PS4 connected" : "Profiles offline · console checks need PS4",
                    () => ShowStudioPage(ConsoleManagerPage, ConsoleManagerNavButton)),
                new("Payload Centre", "Inspect the bundled payload and manage local backups.",
                    () => "Available locally · console delivery needs PS4",
                    () => ShowStudioPage(PayloadCentrePage, PayloadCentreNavButton)),
                new("Mod Menu Creator", "Design and package this app's supported offline project format.",
                    () => "Available offline · JSON project packages",
                    () => ShowStudioPage(ModMenuCreatorPage, ModMenuCreatorNavButton)),
            };

            foreach (DashboardToolCard item in cards)
            {
                StackPanel contents = new()
                {
                    Spacing = 7,
                    VerticalAlignment = VerticalAlignment.Stretch,
                };
                contents.Children.Add(new TextBlock
                {
                    Text = item.Title,
                    FontWeight = FontWeight.Bold,
                    FontSize = 13,
                    Foreground = new SolidColorBrush(Color.Parse("#C9CFD6")),
                });
                contents.Children.Add(new TextBlock
                {
                    Text = item.Description,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 11,
                    MinHeight = 45,
                });

                TextBlock availability = new()
                {
                    Text = item.Availability(),
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.Parse("#7D838A")),
                };
                contents.Children.Add(availability);
                dashboardAvailabilityLabels.Add((availability, item.Availability));

                Button open = new()
                {
                    Content = "Open",
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(12, 5),
                };
                open.Click += (_, _) => item.Open();
                contents.Children.Add(open);

                Border card = new()
                {
                    Width = 235,
                    MinHeight = 142,
                    Padding = new Thickness(10),
                    Margin = new Thickness(0, 0, 8, 8),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Color.Parse("#7A1020")),
                    CornerRadius = new CornerRadius(4),
                    Child = contents,
                };
                card.Classes.Add("panel");
                DashboardToolCardsPanel.Children.Add(card);
            }
        }

        private void RefreshDashboardToolAvailability()
        {
            foreach ((TextBlock label, Func<string> availability) in dashboardAvailabilityLabels)
                label.Text = availability();
        }

        private void DashboardTutorialButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
            => OpenDashboardResource(Path.Combine(AppContext.BaseDirectory, "README.md"), "Tutorial / README");

        private void DashboardSupportButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
            => OpenDashboardResource("https://github.com/XlHomicide/RTM-tool-for-kali-/issues", "Support");

        private void OpenDashboardResource(string target, string label)
        {
            try
            {
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                DashboardUtilityStatusLabel.Text = $"Opened {label}.";
            }
            catch (Exception ex)
            {
                DashboardUtilityStatusLabel.Text = $"Could not open {label}: {ex.Message}";
            }
        }
    }
}
