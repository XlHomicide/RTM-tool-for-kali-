using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using AriseOutfitRtm.Core;
using AriseOutfitRtm.Core.Common;
using AriseOutfitRtm.Core.Connection;
using AriseOutfitRtm.Core.MemoryInspector;
using AriseOutfitRtm.Core.ModMenu;
using AriseOutfitRtm.Core.Onboarding;
using AriseOutfitRtm.Core.Outfits;
using AriseOutfitRtm.Core.Ps4Debug;
using AriseOutfitRtm.Core.StoryMode;
using AriseOutfitRtm.Core.StoryMode.SaveFormat;

namespace AriseOutfitRtm.Gui
{
    public partial class MainWindow : Window
    {
        private static readonly (string Label, string Key)[] ClothesParts =
        {
            ("Mask", "Mask"), ("Hair", "Hair"), ("Gloves", "Gloves"), ("Legs", "Legs"),
            ("Bag", "Bag"), ("Shoes", "Shoes"), ("Misc", "Misc"), ("Undershirt", "Undershirt"),
            ("Armor", "Armor"), ("Decals", "Decals"), ("Top", "Top"),
        };

        private static readonly (string Label, string Key)[] PropParts =
        {
            ("Hat", "Hat"), ("Glasses", "Glasses"), ("Earring", "Earring"),
            ("Watches", "Watches"), ("Bracelets", "Bracelets"),
        };

        private readonly Dictionary<string, NumericUpDown> drawBoxes = new();
        private readonly Dictionary<string, NumericUpDown> texBoxes = new();
        private readonly Dictionary<string, Control> componentCards = new();
        private readonly List<(string Title, Control Header, (string Label, string Key)[] Parts)> componentSections = new();

        private readonly OutfitRtmSession session;
        private readonly OutfitPresetStore presetStore;
        private readonly VehicleNoteStore vehicleNoteStore;
        private readonly SaveBackupManager storyModeBackupManager;
        private readonly AddressBookStore addressBookStore;
        private readonly WatchlistStore watchlistStore;
        private readonly string payloadPath;

        // ---- Memory Inspector state ---------------------------------------------
        // Local to this running session only (not persisted) - the investigation
        // journal (addressBookStore) and watchlist (watchlistStore) are the only
        // parts of this that survive a restart, and neither is ever read back to
        // write memory automatically.
        private IReadOnlyList<MemoryEntry> memoryRegions = new List<MemoryEntry>();
        private readonly List<MemorySnapshot> memorySnapshots = new();
        private IReadOnlyList<MemoryResultRow> memoryResults = new List<MemoryResultRow>();
        private IReadOnlyList<AddressBookEntry> memoryAddressBook = new List<AddressBookEntry>();
        private IReadOnlyList<WatchlistEntry> watchlist = new List<WatchlistEntry>();

        private byte[]? lastMemoryReadBytes;
        private ulong lastMemoryReadAddress;
        private DispatcherTimer? memoryAutoRefreshTimer;

        private List<MemoryScanHit>? lastScanHits;
        private List<MemoryDiffHit>? lastDiffHits;
        private MemoryValueType lastResultsValueType;
        private SnapshotCompareMode lastDiffMode;

        private List<PointerHop>? lastPointerChain;

        // ---- Console Manager / Payload Centre state -----------------------------
        private readonly ConsoleProfileStore consoleProfileStore;
        private readonly JsonLogStore<ConnectionHistoryEntry> connectionHistoryLog;
        private readonly PayloadBackupManager payloadBackupManager;
        private readonly JsonLogStore<PayloadUploadLogEntry> payloadUploadLog;
        private readonly string payloadDirectory;

        private IReadOnlyList<ConsoleProfile> consoleProfiles = new List<ConsoleProfile>();
        private IReadOnlyList<PayloadInfo> payloadLibrary = new List<PayloadInfo>();
        private IReadOnlyList<PayloadBackupInfo> payloadBackups = new List<PayloadBackupInfo>();
        private IReadOnlyList<FtpEntry> ftpListing = new List<FtpEntry>();
        private string? selectedPayloadFileNameForBackups;

        // ---- Mod Menu Creator state ----------------------------------------------
        private readonly ModMenuProjectStore modMenuProjectStore;

        // ---- Dashboard / first-time setup wizard state ---------------------------
        private readonly UserPreferencesStore userPreferencesStore;
        private readonly UserPreferences userPreferences;
        private IReadOnlyList<string> modMenuProjectNames = new List<string>();
        private ModMenuProject? modMenuCurrentProject;
        private string? modMenuCurrentMenuId;
        private List<ProjectValidationIssue> modMenuLastValidationIssues = new();
        private List<FeatureActionDefinition> modMenuFeatureListItems = new();

        private sealed class ModMenuMenuComboItem
        {
            public string Id = string.Empty;
            public string Title = string.Empty;
            public override string ToString() => Title;
        }

        private sealed class ModMenuFeatureComboItem
        {
            public string? Id;
            public string Display = string.Empty;
            public override string ToString() => Display;
        }

        private sealed class ModMenuScriptComboItem
        {
            public string? Id;
            public string Display = string.Empty;
            public override string ToString() => Display;
        }

        private sealed class ModMenuFunctionComboItem
        {
            public string? Id;
            public string Display = string.Empty;
            public override string ToString() => Display;
        }

        private sealed class MemoryResultRow
        {
            public ulong Address;
            public decimal Value;
            public decimal? OldValue;
            public decimal? NewValue;

            public override string ToString() => OldValue.HasValue
                ? $"0x{Address:X} — {OldValue} → {NewValue}"
                : $"0x{Address:X} — {Value}";
        }

        // A ComboBox with a XAML-declared SelectedIndex fires its SelectionChanged handler
        // synchronously while InitializeComponent() is still populating the window, before
        // later-declared controls exist (see RefreshPresetList's own such guard, discovered
        // first). False here (the default) until InitializeComponent() returns; every handler
        // reachable from one of those XAML-declared selections must check it before touching
        // any control.
        private bool windowInitialized;

        private bool attached;

        // ---- Story Mode Studio state -------------------------------------------
        private IReadOnlyList<SaveFileInfo> storyModeScannedSaves = new List<SaveFileInfo>();
        private IReadOnlyList<SaveBackupInfo> storyModeBackups = new List<SaveBackupInfo>();
        private GtaVPs4SaveDocument? storyModeEditableDocument;

        private static readonly (string Label, string StatNameSuffix)[] StoryModeEditableAbilityStats =
        {
            ("Stamina", "STAMINA"), ("Shooting", "SHOOTING_ABILITY"), ("Strength", "STRENGTH"),
            ("Stealth", "STEALTH_ABILITY"), ("Flying", "FLYING_ABILITY"), ("Driving", "WHEELIE_ABILITY"),
            ("Lung capacity", "LUNG_CAPACITY"),
        };

        // ---- undo/redo history -------------------------------------------------
        // Every (name, components) state the build area has actually been in,
        // most recent last. historyIndex is "where we are" in that list; Undo/Redo
        // just move it and re-render. suppressHistory is true while code is
        // programmatically filling the grid (slot load, undo/redo, import, new
        // outfit) so those bulk updates don't themselves get recorded as edits.
        private readonly List<(string Name, GTAOutfits.OutfitComponents Components)> history = new();
        private int historyIndex = -1;
        private bool suppressHistory = true;
        private DateTime lastHistoryPushUtc;
        private const int MaxHistoryEntries = 100;

        public MainWindow()
        {
            InitializeComponent();
            windowInitialized = true;

            string baseDirectory = AppContext.BaseDirectory;
            payloadPath = Path.Combine(baseDirectory, "payload", "ps4debug.bin");

            session = new OutfitRtmSession(Path.Combine(baseDirectory, "profile"));

            string presetsDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
                "arise-outfit-rtm", "presets");
            presetStore = new OutfitPresetStore(presetsDirectory);

            string vehicleNotesDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
                "arise-outfit-rtm", "vehicle-notes");
            vehicleNoteStore = new VehicleNoteStore(vehicleNotesDirectory);

            string storyModeBackupsDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
                "arise-outfit-rtm", "story-mode-backups");
            storyModeBackupManager = new SaveBackupManager(storyModeBackupsDirectory);

            string addressBookDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
                "arise-outfit-rtm", "memory-address-book");
            addressBookStore = new AddressBookStore(addressBookDirectory);

            string watchlistDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
                "arise-outfit-rtm", "memory-watchlist");
            watchlistStore = new WatchlistStore(watchlistDirectory);

            string appDataRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
                "arise-outfit-rtm");
            consoleProfileStore = new ConsoleProfileStore(Path.Combine(appDataRoot, "console-profiles"));
            connectionHistoryLog = new JsonLogStore<ConnectionHistoryEntry>(Path.Combine(appDataRoot, "connection-history.json"));
            payloadBackupManager = new PayloadBackupManager(Path.Combine(appDataRoot, "payload-backups"));
            payloadUploadLog = new JsonLogStore<PayloadUploadLogEntry>(Path.Combine(appDataRoot, "payload-upload-history.json"));
            payloadDirectory = Path.Combine(baseDirectory, "payload");
            modMenuProjectStore = new ModMenuProjectStore(Path.Combine(appDataRoot, "mod-menu-projects"));

            userPreferencesStore = new UserPreferencesStore(Path.Combine(appDataRoot, "preferences.json"));
            userPreferences = userPreferencesStore.Load();

            BuildComponentRows();
            ReapplyComponentSearch();
            RefreshPresetList();
            RefreshVehicleNoteList();
            RefreshStoryModeBackupList();
            RefreshMemoryAddressBookList();
            RefreshWatchlistList();
            RefreshConsoleProfileList();
            RefreshConnectionHistoryList();
            RefreshPayloadLibraryList();
            RefreshPayloadUploadHistoryList();
            RefreshModMenuProjectList();
            ModMenuOptionTypeComboBox.ItemsSource = Enum.GetValues<MenuOptionType>();
            ModMenuStepFeatureCombo.ItemsSource = FeatureLibrary.All
                .Where(f => f.Status == FeatureStatus.Verified)
                .Select(f => new ModMenuFeatureComboItem { Id = f.Id, Display = f.Label })
                .ToList();
            ModMenuFeatureCategoryFilterCombo.ItemsSource = new List<string> { "All" }.Concat(Enum.GetNames<FeatureCategory>()).ToList();
            ModMenuFeatureCategoryFilterCombo.SelectedIndex = 0;
            RefreshModMenuThemeLists();
            MemoryScanModeCombo_SelectionChanged(null, null!); // XAML SelectedIndex="0" skipped this during InitializeComponent; run it now
            StoryModeBlockerLabel.Text = SaveContentInspector.Inspect(new SaveFileInfo()).BlockerReason;
            UpdatePreview(recordHistory: false);
            ResetHistory(NameBox.Text ?? string.Empty, ReadComponentsFromGrid());
            suppressHistory = false;

            string? lastIp = AppSettings.LoadLastIp();
            if (!string.IsNullOrWhiteSpace(lastIp))
                IpTextBox.Text = lastIp;

            try
            {
                session.LoadProfile();
                Log($"Profile 1.57 loaded ({session.Outfits!.SlotCount} outfit slots).");
            }
            catch (Exception ex)
            {
                ConnectPs4Button.IsEnabled = false;
                SetStatus("Configuration error", Brushes.OrangeRed);
                Log("Configuration error: " + ex.Message);
            }

            NameBox.TextChanged += (_, _) => { UpdateNameCounter(); UpdatePreview(); };
            PresetSearchBox.TextChanged += (_, _) => RefreshPresetList();

            RefreshDashboard();
            if (!userPreferences.FirstRunCompleted)
            {
                UpdateWizardStepVisibility();
                SetupWizardOverlay.IsVisible = true;
            }
        }

        // ---- logging / status --------------------------------------------------

        private void Log(string message)
        {
            LogText.Text += $"[{DateTime.Now:HH:mm:ss}] {message}\n";
            LogScroll.ScrollToEnd();
        }

        private void SetStatus(string text, IBrush brush)
        {
            StatusLabel.Text = text;
            StatusLabel.Foreground = brush;
        }

        /// <summary>Shows/hides the indeterminate progress bar during any network round trip.</summary>
        private void SetBusy(bool busy) => BusyIndicator.IsVisible = busy;

        // ---- connection ---------------------------------------------------------

        private async void ConnectPs4Button_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string ip = IpTextBox.Text?.Trim() ?? string.Empty;
            if (ip.Length == 0)
            {
                Log("Enter the PS4 IP address first.");
                return;
            }
            if (!System.Net.IPAddress.TryParse(ip, out _))
            {
                Log($"'{ip}' is not a valid IP address (expected e.g. 192.168.1.50).");
                SetStatus("Invalid IP address", Brushes.OrangeRed);
                return;
            }

            ConnectPs4Button.IsEnabled = false;
            SetBusy(true);
            try
            {
                (bool success, string _) = await ConnectPs4CoreAsync(ip);
                if (success)
                {
                    ConnectGameButton.IsEnabled = true;
                    DisconnectButton.IsEnabled = true;
                    CheckRunningPayloadVersionButton.IsEnabled = true;
                }
                else
                {
                    ConnectPs4Button.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                Log("ERROR: " + ex.Message);
                SetStatus("PS4 connection error", Brushes.OrangeRed);
                ConnectPs4Button.IsEnabled = true;
            }
            finally
            {
                SetBusy(false);
            }
        }

        // Shared by the toolbar's "1. Connect PS4" button and the setup wizard's
        // "Connect now" step - one real connection path, not two.
        private async Task<(bool Success, string Message)> ConnectPs4CoreAsync(string ip)
        {
            SetStatus("Connecting to PS4...", Brushes.Orange);
            (bool success, string message) = await session.ConnectToPs4Async(ip, payloadPath);
            Log(message);
            LogConnectionHistory(ip, "PS4 connect", success, message);
            payloadUploadLog.Append(new PayloadUploadLogEntry
            {
                Ip = ip,
                PayloadFileName = Path.GetFileName(payloadPath),
                Success = success,
                Message = message,
            });
            RefreshPayloadUploadHistoryList();
            if (success)
            {
                SetStatus("Connected to PS4 - now connect to GTA V", Brushes.LightGreen);
                FirmwareLabel.Text = $"FW: {session.Connection.GetConsoleFirmwareText()}";
                AppSettings.SaveLastIp(ip);
            }
            else
            {
                SetStatus("PS4 connection failed", Brushes.OrangeRed);
            }
            RefreshDashboard();
            return (success, message);
        }

        private async void ConnectGameButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string ip = IpTextBox.Text?.Trim() ?? string.Empty;
            ConnectGameButton.IsEnabled = false;
            SetBusy(true);
            try
            {
                ConnectGameResult result = await ConnectGameCoreAsync(ip);
                if (!result.Success)
                    ConnectGameButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Log("ERROR: " + ex.Message);
                SetStatus("GTA V lookup error", Brushes.OrangeRed);
                ConnectGameButton.IsEnabled = true;
            }
            finally
            {
                SetBusy(false);
            }
        }

        // Shared by the toolbar's "2. Connect GTA V" button and the setup wizard's
        // GTA V detection step - one real connection path, not two.
        private async Task<ConnectGameResult> ConnectGameCoreAsync(string ip)
        {
            SetStatus("Connecting to GTA V...", Brushes.Orange);
            ConnectGameResult result = await session.ConnectToGameAsync(ip);
            TitleIdLabel.Text = $"Title ID: {result.TitleId}";
            if (result.Patch.Length > 0)
                PatchLabel.Text = $"Patch: {result.Patch}";

            Log(result.Message);
            LogConnectionHistory(ip, "GTA V connect", result.Success, result.Message);
            if (result.Success)
            {
                SetStatus($"GTA V found (PID {result.Pid})", Brushes.LightGreen);
                attached = true;
                SetOutfitControlsEnabled(true);
                SetMemoryInspectorControlsEnabled(true);
                await RefreshOutfitsAsync();
            }
            else
            {
                SetStatus("GTA V connection failed", Brushes.OrangeRed);
            }
            RefreshDashboard();
            return result;
        }

        private void DisconnectButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string disconnectIp = IpTextBox.Text?.Trim() ?? string.Empty;
            session.Disconnect();
            attached = false;
            SetOutfitControlsEnabled(false);
            SetMemoryInspectorControlsEnabled(false);
            ConnectPs4Button.IsEnabled = true;
            ConnectGameButton.IsEnabled = false;
            DisconnectButton.IsEnabled = false;
            CheckRunningPayloadVersionButton.IsEnabled = false;
            RunningPayloadVersionLabel.Text = "Not queried.";
            SlotListBox.ItemsSource = null;
            NameBox.Text = string.Empty;
            FirmwareLabel.Text = "FW: —";
            TitleIdLabel.Text = "Title ID: —";
            PatchLabel.Text = "Patch: —";
            SetStatus("Disconnected", Brushes.Gray);
            Log("Disconnected.");
            if (disconnectIp.Length > 0)
                LogConnectionHistory(disconnectIp, "Disconnect", true, "Disconnected by user.");
        }

        /// <summary>
        /// Opens amethxst.dev's outfit builder in the user's own default browser,
        /// as its own separate window - purely a convenience link for looking at
        /// while building here. Nothing from that site is embedded, scraped, or
        /// sent anything by this app.
        /// </summary>
        private void OpenVisualReferenceButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            const string url = "https://amethxst.dev/gta-outfit-builder";
            try
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
                Log("Opened the visual reference site in your browser.");
            }
            catch (Exception ex)
            {
                Log("Could not open browser: " + ex.Message);
            }
        }

        /// <summary>Clears the name and every component field so an outfit can be built from a blank slate, without touching the console or needing a slot selected.</summary>
        private void NewOutfitButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            suppressHistory = true;
            try
            {
                NameBox.Text = string.Empty;
                foreach (NumericUpDown box in drawBoxes.Values) box.Value = 0;
                foreach (NumericUpDown box in texBoxes.Values) box.Value = 0;
            }
            finally
            {
                suppressHistory = false;
            }
            ResetHistory(string.Empty, new GTAOutfits.OutfitComponents());
            UpdatePreview(recordHistory: false);
            Log("Started a new blank outfit.");
        }

        // ---- undo/redo -----------------------------------------------------------

        private void PushHistory(GTAOutfits.OutfitComponents c, string name)
        {
            DateTime now = DateTime.UtcNow;
            bool sameComponentsAsTop = historyIndex >= 0 && history[historyIndex].Components.Equals(c);

            if (sameComponentsAsTop && history[historyIndex].Name == name)
                return; // nothing actually changed

            if (sameComponentsAsTop && (now - lastHistoryPushUtc) < TimeSpan.FromSeconds(1))
            {
                // Rapid consecutive name-only edits (typing) collapse into the
                // current step instead of one undo step per keystroke.
                history[historyIndex] = (name, c);
            }
            else
            {
                if (historyIndex < history.Count - 1)
                    history.RemoveRange(historyIndex + 1, history.Count - historyIndex - 1);
                history.Add((name, c));
                historyIndex = history.Count - 1;
                if (history.Count > MaxHistoryEntries)
                {
                    history.RemoveAt(0);
                    historyIndex--;
                }
            }
            lastHistoryPushUtc = now;
            RefreshUndoRedoButtons();
        }

        private void ResetHistory(string name, GTAOutfits.OutfitComponents c)
        {
            history.Clear();
            history.Add((name, c));
            historyIndex = 0;
            lastHistoryPushUtc = DateTime.UtcNow;
            RefreshUndoRedoButtons();
        }

        private void RefreshUndoRedoButtons()
        {
            UndoButton.IsEnabled = historyIndex > 0;
            RedoButton.IsEnabled = historyIndex < history.Count - 1;
        }

        private void UndoButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (historyIndex <= 0)
                return;
            historyIndex--;
            ApplyHistorySnapshot();
        }

        private void RedoButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (historyIndex >= history.Count - 1)
                return;
            historyIndex++;
            ApplyHistorySnapshot();
        }

        private void ApplyHistorySnapshot()
        {
            (string name, GTAOutfits.OutfitComponents components) = history[historyIndex];
            suppressHistory = true;
            try
            {
                NameBox.Text = name;
                LoadComponentsIntoGrid(components);
            }
            finally
            {
                suppressHistory = false;
            }
            UpdatePreview(recordHistory: false);
            RefreshUndoRedoButtons();
        }

        private void SetOutfitControlsEnabled(bool enabled)
        {
            RefreshButton.IsEnabled = enabled;
            SaveNameButton.IsEnabled = enabled && SelectedSlot() >= 0;
            SaveComponentsButton.IsEnabled = enabled;
            ApplyBuiltOutfitButton.IsEnabled = enabled;
            ApplyImportButton.IsEnabled = enabled;
            ImportFileButton.IsEnabled = enabled;
            ImportJsonButton.IsEnabled = enabled;
            PasteOutfitCodeButton.IsEnabled = enabled;
            LoadPresetButton.IsEnabled = enabled;
        }

        // ---- component grid -----------------------------------------------------

        private void BuildComponentRows()
        {
            ComponentsPanel.Children.Add(BuildComponentSection("Clothes", ClothesParts));
            ComponentsPanel.Children.Add(BuildComponentSection("Props", PropParts));
        }

        // Fixed column count (not a WrapPanel reflow): a reflow's column count
        // tracks window width, so its row count - and thus required height - also
        // varies with width. That produced two opposite bugs at a fixed window
        // height: too few rows of total height at wide/maximized widths (leaving a
        // large empty gap below the section), and too many rows at the minimum
        // width (overflowing into unwanted scrolling). A constant column count
        // keeps row count - and section height - the same at every window width;
        // only each card's own width grows or shrinks with the window.
        private const int ComponentColumns = 4;

        private Control BuildComponentSection(string title, (string Label, string Key)[] parts)
        {
            Grid cards = new Grid { Margin = new Avalonia.Thickness(0, 0, 0, 10) };
            for (int i = 0; i < ComponentColumns; i++)
                cards.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

            int rowCount = (int)Math.Ceiling(parts.Length / (double)ComponentColumns);
            for (int r = 0; r < rowCount; r++)
                cards.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

            for (int i = 0; i < parts.Length; i++)
            {
                Control card = BuildComponentCard(parts[i].Label, parts[i].Key);
                Grid.SetColumn(card, i % ComponentColumns);
                Grid.SetRow(card, i / ComponentColumns);
                cards.Children.Add(card);
            }

            StackPanel section = new StackPanel { Spacing = 2 };
            TextBlock header = new TextBlock { Text = title, Margin = new Avalonia.Thickness(0, 4, 0, 4) };
            header.Classes.Add("sectionHeader");
            section.Children.Add(header);
            section.Children.Add(cards);
            componentSections.Add((title, header, parts));
            return section;
        }

        // Numeric steppers (not plain text boxes) so the valid draw/texture range
        // (OutfitValidator.MinDrawIndex..MaxDrawIndex, MinTexIndex..MaxTexIndex,
        // including -1 for "no item") is baked into the control itself - typing or
        // spinning past it clamps instead of producing an invalid preview.
        // Draw and tex stacked vertically (not side by side): a fixed column grid
        // means each card's width shrinks at narrower window widths, and two
        // numeric boxes side by side need roughly double the width one does - at
        // the narrowest supported width there wasn't room for both plus the clear
        // button, so they overflowed into the next card. One box per row needs
        // only about as much width as the card already has to give, at any size.
        private Control BuildComponentCard(string label, string key)
        {
            NumericUpDown draw = new NumericUpDown
            {
                MinWidth = 90, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                FontSize = 14, FormatString = "0", Increment = 1, Value = 0,
                Minimum = OutfitValidator.MinDrawIndex, Maximum = OutfitValidator.MaxDrawIndex,
            };
            NumericUpDown tex = new NumericUpDown
            {
                MinWidth = 90, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                FontSize = 14, FormatString = "0", Increment = 1, Value = 0,
                Minimum = OutfitValidator.MinTexIndex, Maximum = OutfitValidator.MaxTexIndex,
            };
            draw.ValueChanged += (_, _) => { UpdatePreview(); ReapplyComponentSearch(); };
            tex.ValueChanged += (_, _) => { UpdatePreview(); ReapplyComponentSearch(); };
            drawBoxes[key] = draw;
            texBoxes[key] = tex;

            Button clear = new Button { Content = "✕", Padding = new Avalonia.Thickness(5, 1), FontSize = 10, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            ToolTip.SetTip(clear, $"Reset {label} to \"no item\" (-1/0)");
            clear.Click += (_, _) => { draw.Value = -1; tex.Value = 0; };

            TextBlock labelText = new TextBlock { Text = label, FontSize = 12, Foreground = Brushes.Gray, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            Grid header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            Grid.SetColumn(labelText, 0);
            Grid.SetColumn(clear, 1);
            header.Children.Add(labelText);
            header.Children.Add(clear);

            StackPanel content = new StackPanel { Spacing = 3 };
            content.Children.Add(header);
            content.Children.Add(draw);
            content.Children.Add(tex);

            Border card = new Border
            {
                BorderBrush = Brushes.Gray, BorderThickness = new Avalonia.Thickness(1), CornerRadius = new Avalonia.CornerRadius(4),
                Padding = new Avalonia.Thickness(6, 5), Margin = new Avalonia.Thickness(0, 0, 6, 6),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                ClipToBounds = true,
                Child = content,
            };
            componentCards[key] = card;
            return card;
        }

        // Searches only the real data already in the grid: each component's own
        // label (e.g. "Hat") and its current draw/tex index. A numeric query
        // matches components whose CURRENT draw or tex value equals that number -
        // it is not a lookup against any verified clothing-item name database,
        // because this project has none and won't invent one.
        private void ComponentSearchBox_TextChanged(object? sender, Avalonia.Controls.TextChangedEventArgs e) => ReapplyComponentSearch();

        private void ReapplyComponentSearch()
        {
            if (ComponentSearchBox == null || ComponentSearchStatusLabel == null)
                return;

            string query = ComponentSearchBox.Text?.Trim() ?? string.Empty;
            bool isNumeric = int.TryParse(query, out int queryValue);
            int shown = 0, total = 0;

            foreach ((string sectionTitle, Control header, (string Label, string Key)[] parts) in componentSections)
            {
                int sectionShown = 0;
                foreach ((string label, string key) in parts)
                {
                    total++;
                    bool matches = query.Length == 0
                        || label.Contains(query, StringComparison.OrdinalIgnoreCase)
                        || (isNumeric && (Draw(key) == queryValue || Tex(key) == queryValue));
                    componentCards[key].IsVisible = matches;
                    if (matches) { shown++; sectionShown++; }
                }
                header.IsVisible = sectionShown > 0;
            }

            ComponentSearchStatusLabel.Text = query.Length == 0 ? $"{total} components" : $"{shown} of {total} match";
        }

        private void Fill(string key, int draw, int tex)
        {
            drawBoxes[key].Value = draw;
            texBoxes[key].Value = tex;
        }

        private int Draw(string key) => (int)(drawBoxes[key].Value ?? 0);

        private int Tex(string key) => (int)(texBoxes[key].Value ?? 0);

        private void LoadComponentsIntoGrid(GTAOutfits.OutfitComponents c)
        {
            bool previousSuppress = suppressHistory;
            suppressHistory = true;
            try
            {
                Fill("Mask", c.Mask, c.MaskTex); Fill("Hair", c.Hair, c.HairTex); Fill("Gloves", c.Gloves, c.GlovesTex);
                Fill("Legs", c.Legs, c.LegsTex); Fill("Bag", c.Bag, c.BagTex); Fill("Shoes", c.Shoes, c.ShoesTex);
                Fill("Misc", c.Misc, c.MiscTex); Fill("Undershirt", c.Undershirt, c.UndershirtTex); Fill("Armor", c.Armor, c.ArmorTex);
                Fill("Decals", c.Decals, c.DecalsTex); Fill("Top", c.Top, c.TopTex);
                Fill("Hat", c.Hat, c.HatTex); Fill("Glasses", c.Glasses, c.GlassesTex); Fill("Earring", c.Earring, c.EarringTex);
                Fill("Watches", c.Watches, c.WatchesTex); Fill("Bracelets", c.Bracelets, c.BraceletsTex);
            }
            finally
            {
                suppressHistory = previousSuppress;
            }
        }

        private GTAOutfits.OutfitComponents ReadComponentsFromGrid()
        {
            return new GTAOutfits.OutfitComponents
            {
                Mask = Draw("Mask"), MaskTex = Tex("Mask"), Hair = Draw("Hair"), HairTex = Tex("Hair"),
                Gloves = Draw("Gloves"), GlovesTex = Tex("Gloves"), Legs = Draw("Legs"), LegsTex = Tex("Legs"),
                Bag = Draw("Bag"), BagTex = Tex("Bag"), Shoes = Draw("Shoes"), ShoesTex = Tex("Shoes"),
                Misc = Draw("Misc"), MiscTex = Tex("Misc"), Undershirt = Draw("Undershirt"), UndershirtTex = Tex("Undershirt"),
                Armor = Draw("Armor"), ArmorTex = Tex("Armor"), Decals = Draw("Decals"), DecalsTex = Tex("Decals"),
                Top = Draw("Top"), TopTex = Tex("Top"), Hat = Draw("Hat"), HatTex = Tex("Hat"),
                Glasses = Draw("Glasses"), GlassesTex = Tex("Glasses"), Earring = Draw("Earring"), EarringTex = Tex("Earring"),
                Watches = Draw("Watches"), WatchesTex = Tex("Watches"), Bracelets = Draw("Bracelets"), BraceletsTex = Tex("Bracelets"),
            };
        }

        // ---- live preview -----------------------------------------------------------

        /// <summary>
        /// Refreshes the read-only preview box from whatever is currently in the
        /// component grid + name field, so an outfit can be built up and checked
        /// entirely offline before Export, Save preset, or (once connected) Apply.
        /// </summary>
        private void UpdatePreview(bool recordHistory = true)
        {
            if (PreviewText == null || PreviewStatusLabel == null)
                return;

            GTAOutfits.OutfitComponents c = ReadComponentsFromGrid();
            PreviewText.Text = OutfitImport.FormatFull(NameBox.Text, c);

            List<string> errors = OutfitValidator.Validate(c);
            if (NameBox.Text != null && !OutfitValidator.IsNameValid(NameBox.Text, out string? nameError) && nameError != null)
                errors.Insert(0, nameError);

            if (errors.Count > 0)
            {
                PreviewStatusLabel.Text = string.Join(" | ", errors);
                PreviewStatusLabel.Foreground = Brushes.OrangeRed;
                PreviewBorder.BorderBrush = Brushes.OrangeRed;
            }
            else
            {
                PreviewStatusLabel.Text = "Looks valid.";
                PreviewStatusLabel.Foreground = Brushes.Gray;
                PreviewBorder.BorderBrush = Brushes.Gray;
            }

            if (recordHistory && !suppressHistory)
                PushHistory(c, NameBox.Text ?? string.Empty);
        }

        // ---- slots ----------------------------------------------------------------

        private int SelectedSlot() => SlotListBox.SelectedIndex;

        private async void RefreshButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (!attached)
            {
                Log("Connect to the game first.");
                return;
            }
            SetBusy(true);
            try
            {
                await RefreshOutfitsAsync();
                Log("Outfit list refreshed.");
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async Task RefreshOutfitsAsync()
        {
            try
            {
                int preferredSlot = SelectedSlot();
                List<string> names = await Task.Run(() => session.Outfits!.ReadNames().Select(n => n.Trim()).ToList());
                SlotListBox.ItemsSource = names.Select((n, i) => $"{i + 1}. {(n.Length == 0 ? "(empty)" : n)}").ToList();
                SlotListBox.SelectedIndex = preferredSlot >= 0 && preferredSlot < names.Count ? preferredSlot : (names.Count > 0 ? 0 : -1);
            }
            catch (Exception ex)
            {
                Log("Outfit list error: " + ex.Message);
            }
        }

        private async void SlotListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            int slot = SelectedSlot();
            SaveNameButton.IsEnabled = attached && slot >= 0;
            if (!attached || slot < 0)
            {
                NameBox.Text = string.Empty;
                return;
            }

            SetBusy(true);
            try
            {
                List<string> names = await Task.Run(() => session.Outfits!.ReadNames());
                GTAOutfits.OutfitComponents components = await Task.Run(() => session.Outfits!.ReadComponents(slot));
                string loadedName = slot < names.Count ? names[slot] : string.Empty;

                bool previousSuppress = suppressHistory;
                suppressHistory = true;
                try
                {
                    NameBox.Text = loadedName;
                    LoadComponentsIntoGrid(components);
                }
                finally
                {
                    suppressHistory = previousSuppress;
                }
                ResetHistory(loadedName, components);
                UpdatePreview(recordHistory: false);
            }
            catch (Exception ex)
            {
                Log("Component read error: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        // ---- name -----------------------------------------------------------------

        private void UpdateNameCounter()
        {
            int bytes = Encoding.UTF8.GetByteCount(NameBox.Text ?? string.Empty);
            NameBytesLabel.Text = $"{bytes}/{OutfitValidator.MaxOutfitNameBytes}";
            NameBytesLabel.Foreground = bytes > OutfitValidator.MaxOutfitNameBytes ? Brushes.OrangeRed : Brushes.Gray;
            SaveNameButton.IsEnabled = attached && SelectedSlot() >= 0 && bytes <= OutfitValidator.MaxOutfitNameBytes;
        }

        private async void SaveNameButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int slot = SelectedSlot();
            if (!attached || slot < 0)
                return;

            string name = NameBox.Text ?? string.Empty;
            if (!OutfitValidator.IsNameValid(name, out string? error))
            {
                Log("Name error: " + error);
                return;
            }

            SetBusy(true);
            try
            {
                await Task.Run(() => session.Outfits!.WriteName(slot, name));
                NotifyConsole($"Outfit {slot + 1} updated!");
                await RefreshOutfitsAsync();
                Log($"Outfit slot {slot + 1}: name saved.");
            }
            catch (Exception ex)
            {
                Log("Save error: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        // ---- components -------------------------------------------------------------

        private async void SaveComponentsButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int slot = SelectedSlot();
            if (!attached || slot < 0)
            {
                Log("Select an outfit slot first.");
                return;
            }

            GTAOutfits.OutfitComponents c = ReadComponentsFromGrid();

            List<string> errors = OutfitValidator.Validate(c);
            if (errors.Count > 0)
            {
                Log("Validation failed:");
                foreach (string err in errors)
                    Log("  - " + err);
                return;
            }

            SetBusy(true);
            try
            {
                await Task.Run(() => session.Outfits!.WriteComponents(slot, c));
                NotifyConsole($"Slot {slot + 1} components saved!");
                Log($"Outfit slot {slot + 1}: components saved.");
            }
            catch (Exception ex)
            {
                Log("Component save error: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        /// <summary>
        /// The "build it locally first, then send it" step: takes whatever is
        /// currently built in the name field + component grid (exactly what the
        /// Preview panel is already showing) and writes name + all components to
        /// the selected slot in one confirmed action, instead of two separate
        /// Save name / Save components clicks.
        /// </summary>
        private async void ApplyBuiltOutfitButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int slot = SelectedSlot();
            if (!attached || slot < 0)
            {
                Log("Select an outfit slot first.");
                return;
            }

            string name = NameBox.Text ?? string.Empty;
            GTAOutfits.OutfitComponents c = ReadComponentsFromGrid();

            List<string> errors = OutfitValidator.Validate(c);
            if (!OutfitValidator.IsNameValid(name, out string? nameError) && nameError != null)
                errors.Insert(0, nameError);
            if (errors.Count > 0)
            {
                Log("Validation failed:");
                foreach (string err in errors)
                    Log("  - " + err);
                return;
            }

            bool confirmed = await Dialogs.ConfirmAsync(this,
                "Apply built outfit",
                $"Send this built outfit to slot {slot + 1}?\n\nName: {(name.Length == 0 ? "(unchanged)" : name)}");
            if (!confirmed)
                return;

            SetBusy(true);
            try
            {
                if (name.Length > 0)
                    await Task.Run(() => session.Outfits!.WriteName(slot, name));
                await Task.Run(() => session.Outfits!.WriteComponents(slot, c));

                NotifyConsole($"Outfit {slot + 1} applied!");
                await RefreshOutfitsAsync();
                Log($"Outfit slot {slot + 1}: built outfit applied.");
            }
            catch (Exception ex)
            {
                Log("Apply error: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        // ---- import / export --------------------------------------------------------

        private void ApplyImportButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
            _ = ApplyImportedTextAsync(ImportBox.Text ?? string.Empty);

        private async Task ApplyImportedTextAsync(string text)
        {
            int slot = SelectedSlot();
            if (!attached || slot < 0)
            {
                Log("Select an outfit slot first.");
                return;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                Log("Paste the outfit text first.");
                return;
            }

            if (!OutfitImport.TryParse(text, out OutfitImport.ImportedOutfit imported, out string? parseError))
            {
                Log("Import error: " + parseError);
                return;
            }

            // When "Keep current name" is checked, the import never touches the
            // name field at all - even if the imported text has its own "name = ..."
            // line - so an outfit can be imported under whatever name is already set.
            string? nameToApply = KeepNameOnImportCheckBox.IsChecked == true ? null : imported.Name;

            if (nameToApply != null && !OutfitValidator.IsNameValid(nameToApply, out string? nameError))
            {
                Log("Import error: " + nameError);
                return;
            }

            SetBusy(true);
            GTAOutfits.OutfitComponents preview;
            try
            {
                preview = imported.Parts.Count > 0
                    ? OutfitImport.ApplyTo(imported, await Task.Run(() => session.Outfits!.ReadComponents(slot)))
                    : default;
            }
            finally
            {
                SetBusy(false);
            }

            if (imported.Parts.Count > 0)
            {
                List<string> errors = OutfitValidator.Validate(preview);
                if (errors.Count > 0)
                {
                    Log("Import validation failed:");
                    foreach (string err in errors)
                        Log("  - " + err);
                    return;
                }
            }

            bool confirmed = await Dialogs.ConfirmAsync(this,
                "Confirm import",
                $"Overwrite slot {slot + 1} with the imported outfit?\n\nName: {nameToApply ?? "(unchanged)"}\nComponents: {imported.Parts.Count}");
            if (!confirmed)
                return;

            SetBusy(true);
            try
            {
                if (nameToApply != null)
                    await Task.Run(() => session.Outfits!.WriteName(slot, nameToApply));
                if (imported.Parts.Count > 0)
                    await Task.Run(() => session.Outfits!.WriteComponents(slot, preview));

                NotifyConsole($"Outfit {slot + 1} imported!");
                await RefreshOutfitsAsync();
                GTAOutfits.OutfitComponents reloaded = await Task.Run(() => session.Outfits!.ReadComponents(slot));
                LoadComponentsIntoGrid(reloaded);
                ResetHistory(NameBox.Text ?? string.Empty, reloaded);
                UpdatePreview(recordHistory: false);
                Log($"Outfit slot {slot + 1}: imported.");
            }
            catch (Exception ex)
            {
                Log("Import error: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async void ImportFileButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            IStorageProvider storage = StorageProvider;

            IReadOnlyList<IStorageFile> files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Import outfit",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("Text files") { Patterns = new[] { "*.txt" } } },
            });

            if (files.Count == 0)
                return;

            try
            {
                await using Stream stream = await files[0].OpenReadAsync();
                using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
                string text = await reader.ReadToEndAsync();
                ImportBox.Text = text;
                await ApplyImportedTextAsync(text);
            }
            catch (Exception ex)
            {
                Log("Cannot read file: " + ex.Message);
            }
        }

        private async void ExportFileButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            // Exports whatever is currently in the component grid + preview, same as
            // what Save preset uses - works whether or not a console is connected,
            // so an outfit can be built and checked here before it's ever applied.
            GTAOutfits.OutfitComponents c = ReadComponentsFromGrid();

            int slot = SelectedSlot();
            string name = NameBox.Text ?? string.Empty;
            IStorageProvider storage = StorageProvider;

            IStorageFile? file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export outfit",
                SuggestedFileName = !string.IsNullOrWhiteSpace(name) ? $"{name}.txt"
                    : slot >= 0 ? $"outfit_slot_{slot + 1}.txt" : "outfit.txt",
                FileTypeChoices = new[] { new FilePickerFileType("Text files") { Patterns = new[] { "*.txt" } } },
            });
            if (file == null)
                return;

            try
            {
                string text = OutfitImport.FormatFull(name, c);
                await using Stream stream = await file.OpenWriteAsync();
                await using StreamWriter writer = new StreamWriter(stream, Encoding.UTF8);
                await writer.WriteAsync(text);
                Log($"Exported to {file.Name}.");
            }
            catch (Exception ex)
            {
                Log("Export error: " + ex.Message);
            }
        }

        private async void ExportJsonButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            GTAOutfits.OutfitComponents c = ReadComponentsFromGrid();
            int slot = SelectedSlot();
            string name = NameBox.Text ?? string.Empty;

            IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export outfit as JSON",
                SuggestedFileName = !string.IsNullOrWhiteSpace(name) ? $"{name}.json"
                    : slot >= 0 ? $"outfit_slot_{slot + 1}.json" : "outfit.json",
                FileTypeChoices = new[] { new FilePickerFileType("JSON files") { Patterns = new[] { "*.json" } } },
            });
            if (file == null)
                return;

            try
            {
                string json = OutfitImport.ToJsonFull(name, c);
                await using Stream stream = await file.OpenWriteAsync();
                await using StreamWriter writer = new StreamWriter(stream, Encoding.UTF8);
                await writer.WriteAsync(json);
                Log($"Exported JSON to {file.Name}.");
            }
            catch (Exception ex)
            {
                Log("Export JSON error: " + ex.Message);
            }
        }

        private async void ImportJsonButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int slot = SelectedSlot();
            if (!attached || slot < 0)
            {
                Log("Select an outfit slot first.");
                return;
            }

            IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Import outfit JSON",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("JSON files") { Patterns = new[] { "*.json" } } },
            });
            if (files.Count == 0)
                return;

            try
            {
                await using Stream stream = await files[0].OpenReadAsync();
                using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
                string json = await reader.ReadToEndAsync();
                await ApplyParsedJsonAsync(slot, json);
            }
            catch (Exception ex)
            {
                Log("Import JSON error: " + ex.Message);
            }
        }

        /// <summary>
        /// Copies a compact, self-contained text code of the current build (name +
        /// all 16 components) to the clipboard - just the same text FormatFull
        /// already produces, base64-wrapped so it pastes as one line instead of a
        /// multi-line block. Paste code below decodes and applies it the same way
        /// a normal text import would.
        /// </summary>
        private async void CopyOutfitCodeButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            GTAOutfits.OutfitComponents c = ReadComponentsFromGrid();
            string text = OutfitImport.FormatFull(NameBox.Text, c);
            string code = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

            Avalonia.Input.Platform.IClipboard? clipboard = Clipboard;
            if (clipboard == null)
            {
                Log("Clipboard is not available.");
                return;
            }
            await clipboard.SetTextAsync(code);
            Log("Outfit code copied to clipboard.");
        }

        private async void PasteOutfitCodeButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int slot = SelectedSlot();
            if (!attached || slot < 0)
            {
                Log("Select an outfit slot first.");
                return;
            }

            Avalonia.Input.Platform.IClipboard? clipboard = Clipboard;
            string? code = clipboard == null ? null : await clipboard.GetTextAsync();
            if (string.IsNullOrWhiteSpace(code))
            {
                Log("Clipboard is empty.");
                return;
            }

            string text;
            try
            {
                text = Encoding.UTF8.GetString(Convert.FromBase64String(code.Trim()));
            }
            catch (FormatException)
            {
                Log("Clipboard does not contain a valid outfit code.");
                return;
            }

            ImportBox.Text = text;
            await ApplyImportedTextAsync(text);
        }

        /// <summary>The JSON equivalent of ApplyImportedTextAsync's confirm/validate/write/reload flow, used by Import JSON.</summary>
        private async Task ApplyParsedJsonAsync(int slot, string json)
        {
            if (!OutfitImport.TryParseJsonFull(json, out string? parsedName, out GTAOutfits.OutfitComponents c, out string? parseError))
            {
                Log("Import JSON error: " + parseError);
                return;
            }

            string? nameToApply = KeepNameOnImportCheckBox.IsChecked == true ? null : parsedName;
            if (nameToApply != null && !OutfitValidator.IsNameValid(nameToApply, out string? nameError))
            {
                Log("Import JSON error: " + nameError);
                return;
            }

            List<string> errors = OutfitValidator.Validate(c);
            if (errors.Count > 0)
            {
                Log("Import JSON validation failed:");
                foreach (string err in errors)
                    Log("  - " + err);
                return;
            }

            bool confirmed = await Dialogs.ConfirmAsync(this,
                "Confirm JSON import",
                $"Overwrite slot {slot + 1} with the imported outfit?\n\nName: {nameToApply ?? "(unchanged)"}");
            if (!confirmed)
                return;

            SetBusy(true);
            try
            {
                if (nameToApply != null)
                    await Task.Run(() => session.Outfits!.WriteName(slot, nameToApply));
                await Task.Run(() => session.Outfits!.WriteComponents(slot, c));

                NotifyConsole($"Outfit {slot + 1} imported!");
                await RefreshOutfitsAsync();
                GTAOutfits.OutfitComponents reloaded = await Task.Run(() => session.Outfits!.ReadComponents(slot));
                LoadComponentsIntoGrid(reloaded);
                ResetHistory(NameBox.Text ?? string.Empty, reloaded);
                UpdatePreview(recordHistory: false);
                Log($"Outfit slot {slot + 1}: imported from JSON.");
            }
            catch (Exception ex)
            {
                Log("Import error: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        // ---- local presets -----------------------------------------------------------

        /// <summary>A preset row's display identity: the ★ prefix is cosmetic only, SelectedPresetName() always strips back to the real file name.</summary>
        private sealed record PresetListItem(string Name, bool Favorite)
        {
            public override string ToString() => (Favorite ? "★ " : "") + Name;
        }

        private void RefreshPresetList()
        {
            // SortModeComboBox's XAML SelectedIndex="0" fires SelectionChanged
            // synchronously while InitializeComponent() is still populating the
            // window, before presetStore exists - guard against running early.
            if (presetStore == null)
                return;

            string filter = PresetSearchBox.Text?.Trim() ?? string.Empty;
            HashSet<string> favorites = presetStore.ListFavorites();
            IEnumerable<string> names = presetStore.ListPresetNames();
            if (filter.Length > 0)
                names = names.Where(n => n.Contains(filter, StringComparison.OrdinalIgnoreCase));

            bool sortByDate = SortModeComboBox.SelectedIndex == 1;
            List<PresetListItem> items = names.Select(n => new PresetListItem(n, favorites.Contains(n))).ToList();
            items = sortByDate
                ? items.OrderByDescending(i => presetStore.GetLastModifiedUtc(i.Name)).ToList()
                : items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
            // Stable sort: favorites float to the top without disturbing the
            // name/date order already applied within each group.
            items = items.OrderByDescending(i => i.Favorite).ToList();

            string? previouslySelected = SelectedPresetName();
            PresetListBox.ItemsSource = items;
            if (previouslySelected != null)
            {
                PresetListItem? match = items.FirstOrDefault(i => i.Name == previouslySelected);
                if (match != null)
                    PresetListBox.SelectedItem = match;
            }

            CompareWithComboBox.ItemsSource = presetStore.ListPresetNames();
        }

        private string? SelectedPresetName() => (PresetListBox.SelectedItem as PresetListItem)?.Name;

        private void PresetListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            string? name = SelectedPresetName();
            bool hasSelection = name != null;
            LoadPresetButton.IsEnabled = attached && hasSelection;
            DuplicatePresetButton.IsEnabled = hasSelection;
            ToggleFavoritePresetButton.IsEnabled = hasSelection;
            ComparePresetsButton.IsEnabled = hasSelection;
            ToggleFavoritePresetButton.Content = hasSelection && presetStore.IsFavorite(name!) ? "★ Unfavorite" : "☆ Favorite";
        }

        private void SortModeComboBox_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshPresetList();

        private void DuplicatePresetButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? name = SelectedPresetName();
            if (name == null)
                return;

            try
            {
                string copyName = presetStore.Duplicate(name);
                RefreshPresetList();
                Log($"Preset '{name}' duplicated as '{copyName}'.");
            }
            catch (Exception ex)
            {
                Log("Duplicate preset error: " + ex.Message);
            }
        }

        private void ToggleFavoritePresetButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? name = SelectedPresetName();
            if (name == null)
                return;

            bool wasFavorite = presetStore.IsFavorite(name);
            presetStore.SetFavorite(name, !wasFavorite);
            RefreshPresetList();
            Log($"Preset '{name}' {(wasFavorite ? "removed from" : "marked as")} favorite.");
        }

        private static readonly string[] ComparableComponentKeys =
        {
            "top", "undershirt", "legs", "feet", "accessories", "bags", "mask",
            "gloves", "decals", "armor", "hair", "hats", "glasses", "ears", "watches", "bracelets",
        };

        /// <summary>Diffs two saved presets component-by-component and prints the result to the log - no 3D/visual comparison, just the same data every Export/Preview already shows.</summary>
        private void ComparePresetsButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? nameA = SelectedPresetName();
            string? nameB = CompareWithComboBox.SelectedItem as string;
            if (nameA == null || nameB == null)
            {
                Log("Select a preset in the list, and pick one in 'Compare with' too.");
                return;
            }
            if (nameA == nameB)
            {
                Log("Pick two different presets to compare.");
                return;
            }

            try
            {
                OutfitImport.TryParse(presetStore.Load(nameA), out OutfitImport.ImportedOutfit a, out _);
                OutfitImport.TryParse(presetStore.Load(nameB), out OutfitImport.ImportedOutfit b, out _);

                Log($"Comparing '{nameA}' vs '{nameB}':");
                bool anyDiff = false;
                if (a.Name != b.Name)
                {
                    Log($"  name: '{a.Name}' -> '{b.Name}'");
                    anyDiff = true;
                }

                foreach (string key in ComparableComponentKeys)
                {
                    bool hasA = a.Parts.TryGetValue(key, out OutfitImport.DrawTex partA);
                    bool hasB = b.Parts.TryGetValue(key, out OutfitImport.DrawTex partB);
                    string textA = hasA ? $"{partA.Draw}/{partA.Tex}" : "(missing)";
                    string textB = hasB ? $"{partB.Draw}/{partB.Tex}" : "(missing)";
                    if (textA != textB)
                    {
                        Log($"  {key}: {textA} -> {textB}");
                        anyDiff = true;
                    }
                }
                if (!anyDiff)
                    Log("  No differences.");
            }
            catch (Exception ex)
            {
                Log("Compare error: " + ex.Message);
            }
        }

        private async void SavePresetButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string defaultName = string.IsNullOrWhiteSpace(NameBox.Text) ? "My outfit" : NameBox.Text!;
            string? presetName = await Dialogs.PromptAsync(this, "Save preset", "Preset name:", defaultName);
            if (string.IsNullOrWhiteSpace(presetName))
                return;

            try
            {
                GTAOutfits.OutfitComponents c = ReadComponentsFromGrid();
                string text = OutfitImport.FormatFull(NameBox.Text, c);
                presetStore.Save(presetName, text);
                RefreshPresetList();
                Log($"Preset '{presetName}' saved.");
            }
            catch (Exception ex)
            {
                Log("Save preset error: " + ex.Message);
            }
        }

        private async void LoadPresetButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? presetName = SelectedPresetName();
            if (presetName == null)
                return;

            try
            {
                string text = presetStore.Load(presetName);
                ImportBox.Text = text;
                await ApplyImportedTextAsync(text);
            }
            catch (Exception ex)
            {
                Log("Load preset error: " + ex.Message);
            }
        }

        private async void RenamePresetButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? presetName = SelectedPresetName();
            if (presetName == null)
                return;

            string? newName = await Dialogs.PromptAsync(this, "Rename preset", "New name:", presetName);
            if (string.IsNullOrWhiteSpace(newName) || newName == presetName)
                return;

            try
            {
                presetStore.Rename(presetName, newName);
                RefreshPresetList();
                Log($"Preset renamed to '{newName}'.");
            }
            catch (Exception ex)
            {
                Log("Rename preset error: " + ex.Message);
            }
        }

        private async void DeletePresetButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? presetName = SelectedPresetName();
            if (presetName == null)
                return;

            bool confirmed = await Dialogs.ConfirmAsync(this, "Delete preset", $"Delete preset '{presetName}'?");
            if (!confirmed)
                return;

            presetStore.Delete(presetName);
            RefreshPresetList();
            Log($"Preset '{presetName}' deleted.");
        }

        private void NotifyConsole(string message)
        {
            try { session.Connection.Notify(message); } catch { /* best-effort, matches original tool */ }
        }

        // ---- studio navigation --------------------------------------------------

        private void DashboardNavButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(DashboardPage, DashboardNavButton);
        private void OutfitStudioNavButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(OutfitStudioPage, OutfitStudioNavButton);

        private void VehicleStudioNavButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(VehicleStudioPage, VehicleStudioNavButton);

        private void StoryModeStudioNavButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(StoryModeStudioPage, StoryModeStudioNavButton);

        private void MemoryInspectorNavButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(MemoryInspectorPage, MemoryInspectorNavButton);

        private void ConsoleManagerNavButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(ConsoleManagerPage, ConsoleManagerNavButton);

        private void PayloadCentreNavButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(PayloadCentrePage, PayloadCentreNavButton);

        private void ModMenuCreatorNavButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(ModMenuCreatorPage, ModMenuCreatorNavButton);

        private void ShowStudioPage(Control page, ToggleButton navButton)
        {
            DashboardPage.IsVisible = ReferenceEquals(page, DashboardPage);
            if (DashboardPage.IsVisible)
                RefreshDashboard();
            OutfitStudioPage.IsVisible = ReferenceEquals(page, OutfitStudioPage);
            VehicleStudioPage.IsVisible = ReferenceEquals(page, VehicleStudioPage);
            StoryModeStudioPage.IsVisible = ReferenceEquals(page, StoryModeStudioPage);
            MemoryInspectorPage.IsVisible = ReferenceEquals(page, MemoryInspectorPage);
            ConsoleManagerPage.IsVisible = ReferenceEquals(page, ConsoleManagerPage);
            PayloadCentrePage.IsVisible = ReferenceEquals(page, PayloadCentrePage);
            ModMenuCreatorPage.IsVisible = ReferenceEquals(page, ModMenuCreatorPage);

            DashboardNavButton.IsChecked = ReferenceEquals(navButton, DashboardNavButton);
            OutfitStudioNavButton.IsChecked = ReferenceEquals(navButton, OutfitStudioNavButton);
            VehicleStudioNavButton.IsChecked = ReferenceEquals(navButton, VehicleStudioNavButton);
            StoryModeStudioNavButton.IsChecked = ReferenceEquals(navButton, StoryModeStudioNavButton);
            MemoryInspectorNavButton.IsChecked = ReferenceEquals(navButton, MemoryInspectorNavButton);
            ConsoleManagerNavButton.IsChecked = ReferenceEquals(navButton, ConsoleManagerNavButton);
            PayloadCentreNavButton.IsChecked = ReferenceEquals(navButton, PayloadCentreNavButton);
            ModMenuCreatorNavButton.IsChecked = ReferenceEquals(navButton, ModMenuCreatorNavButton);
        }

        // ---- Dashboard -------------------------------------------------------------
        private void DashboardOutfitStudioButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(OutfitStudioPage, OutfitStudioNavButton);
        private void DashboardVehicleStudioButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(VehicleStudioPage, VehicleStudioNavButton);
        private void DashboardStoryModeStudioButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(StoryModeStudioPage, StoryModeStudioNavButton);
        private void DashboardMemoryInspectorButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(MemoryInspectorPage, MemoryInspectorNavButton);
        private void DashboardConsoleManagerButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(ConsoleManagerPage, ConsoleManagerNavButton);
        private void DashboardPayloadCentreButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(PayloadCentrePage, PayloadCentreNavButton);
        private void DashboardModMenuCreatorButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowStudioPage(ModMenuCreatorPage, ModMenuCreatorNavButton);

        private void DashboardRunSetupButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            wizardStepIndex = 0;
            UpdateWizardStepVisibility();
            SetupWizardOverlay.IsVisible = true;
        }

        private void RefreshDashboard()
        {
            DashboardPs4StatusLabel.Text = session.Connection.IsConnected
                ? $"PS4: Connected ({IpTextBox.Text})"
                : "PS4: Not connected";
            DashboardGameStatusLabel.Text = attached
                ? $"GTA V: Connected - {TitleIdLabel.Text}, {PatchLabel.Text}"
                : "GTA V: Not connected";
            DashboardFirmwareLabel.Text = FirmwareLabel.Text == "FW: —" ? "Firmware: not yet queried" : FirmwareLabel.Text!.Replace("FW:", "Firmware:");

            DashboardCurrentProjectLabel.Text = modMenuCurrentProject != null
                ? $"Mod Menu Creator: '{modMenuCurrentProject.Name}' ({modMenuCurrentProject.Menus.Count} menu(s), {modMenuCurrentProject.Menus.Sum(m => m.Options.Count)} option(s))"
                : "No Mod Menu Creator project loaded.";

            List<string> activity = connectionHistoryLog.LoadAll()
                .Select(e => (object)e)
                .Concat(payloadUploadLog.LoadAll().Select(e => (object)e))
                .OrderByDescending(e => e is ConnectionHistoryEntry c ? c.TimestampUtc : ((PayloadUploadLogEntry)e).TimestampUtc)
                .Take(30)
                .Select(e => e.ToString() ?? string.Empty)
                .ToList();
            DashboardRecentActivityListBox.ItemsSource = activity.Count > 0 ? activity : new List<string> { "No activity recorded yet." };
        }

        // ---- First-time setup wizard -----------------------------------------------
        // Every check below calls the exact same OutfitRtmSession/PS4Connection
        // methods the main toolbar uses (ConnectPs4CoreAsync/ConnectGameCoreAsync,
        // IsDebugActive, IsPayloadLoaderReachable) - this is not a second, simulated
        // connection path.
        private int wizardStepIndex;

        private void UpdateWizardStepVisibility()
        {
            WizardStep0.IsVisible = wizardStepIndex == 0;
            WizardStep1.IsVisible = wizardStepIndex == 1;
            WizardStep2.IsVisible = wizardStepIndex == 2;
            WizardStep3.IsVisible = wizardStepIndex == 3;
            WizardStep4.IsVisible = wizardStepIndex == 4;
            WizardStep5.IsVisible = wizardStepIndex == 5;

            WizardBackButton.IsEnabled = wizardStepIndex > 0;
            WizardSkipButton.IsVisible = wizardStepIndex < 5;
            WizardNextButton.Content = wizardStepIndex switch
            {
                4 => "Finish",
                5 => "Go to Dashboard",
                _ => "Next",
            };

            if (wizardStepIndex == 1)
            {
                WizardOsLabel.Text = $"Operating system: {System.Runtime.InteropServices.RuntimeInformation.OSDescription}";
                WizardDotnetLabel.Text = $".NET runtime: {Environment.Version}";
            }
            else if (wizardStepIndex == 2 && string.IsNullOrWhiteSpace(WizardIpBox.Text))
            {
                WizardIpBox.Text = IpTextBox.Text;
            }
            else if (wizardStepIndex == 4)
            {
                WizardCompatibilitySummaryLabel.Text = BuildWizardCompatibilitySummary();
            }
        }

        private string BuildWizardCompatibilitySummary()
        {
            if (session.Compatibility == null || TitleIdLabel.Text == "Title ID: —")
            {
                return "Not yet connected to GTA V, so nothing to compare against a real console. Verified target either way: GTA V 1.57 (CUSA00411/CUSA00419) for Outfit Studio and Memory Inspector. Story Mode Studio and Mod Menu Creator work offline regardless of what's detected here.";
            }

            string titleId = TitleIdLabel.Text!.Replace("Title ID: ", "");
            string patch = PatchLabel.Text!.Replace("Patch: ", "");
            bool titleOk = session.Compatibility.IsTitleIdSupported(titleId);
            bool patchOk = patch.Length == 0 || session.Compatibility.IsPatchSupported(patch);
            return titleOk && patchOk
                ? $"Detected title ID {titleId}, patch {patch} - matches this build's verified target. Outfit Studio and Memory Inspector should work."
                : $"Detected title ID {titleId}, patch {patch} - this does NOT match this build's verified target (GTA V 1.57, CUSA00411/CUSA00419). Outfit Studio refuses to write rather than risk wrong offsets.";
        }

        private void WizardNextButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (wizardStepIndex >= 5)
            {
                SetupWizardOverlay.IsVisible = false;
                ShowStudioPage(DashboardPage, DashboardNavButton);
                return;
            }
            wizardStepIndex++;
            UpdateWizardStepVisibility();
            if (wizardStepIndex == 5)
                CompleteFirstRunSetup();
        }

        private void WizardBackButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (wizardStepIndex > 0)
                wizardStepIndex--;
            UpdateWizardStepVisibility();
        }

        private void WizardSkipButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CompleteFirstRunSetup();
            SetupWizardOverlay.IsVisible = false;
            ShowStudioPage(DashboardPage, DashboardNavButton);
        }

        private void CompleteFirstRunSetup()
        {
            if (!userPreferences.FirstRunCompleted)
            {
                userPreferences.MarkFirstRunCompleted();
                userPreferencesStore.Save(userPreferences);
            }
        }

        private void WizardTestReachabilityButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string ip = WizardIpBox.Text?.Trim() ?? string.Empty;
            if (ip.Length == 0)
            {
                WizardPs4ResultLabel.Text = "Enter a PS4 IP address first.";
                return;
            }
            bool debugReachable = session.Connection.IsDebugActive(ip);
            bool loaderReachable = session.Connection.IsPayloadLoaderReachable(ip, 9090);
            WizardPs4ResultLabel.Text = $"ps4debug port (744): {(debugReachable ? "something is already answering" : "nothing answering")}. GoldHEN Payload Loader (port 9090): {(loaderReachable ? "reachable" : "not reachable")}.";
        }

        private async void WizardConnectPs4Button_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string ip = WizardIpBox.Text?.Trim() ?? string.Empty;
            if (ip.Length == 0)
            {
                WizardPs4ResultLabel.Text = "Enter a PS4 IP address first.";
                return;
            }
            if (!System.Net.IPAddress.TryParse(ip, out _))
            {
                WizardPs4ResultLabel.Text = $"'{ip}' is not a valid IP address.";
                return;
            }

            IpTextBox.Text = ip;
            WizardConnectPs4Button.IsEnabled = false;
            SetBusy(true);
            try
            {
                (bool success, string message) = await ConnectPs4CoreAsync(ip);
                WizardPs4ResultLabel.Text = message;
                if (success)
                {
                    ConnectPs4Button.IsEnabled = false;
                    ConnectGameButton.IsEnabled = true;
                    DisconnectButton.IsEnabled = true;
                    CheckRunningPayloadVersionButton.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                WizardPs4ResultLabel.Text = "ERROR: " + ex.Message;
            }
            finally
            {
                WizardConnectPs4Button.IsEnabled = true;
                SetBusy(false);
            }
        }

        private async void WizardConnectGameButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string ip = WizardIpBox.Text?.Trim() ?? string.Empty;
            if (!session.Connection.IsConnected)
            {
                WizardGameResultLabel.Text = "Connect to the PS4 first (previous step), or skip this step.";
                return;
            }

            WizardConnectGameButton.IsEnabled = false;
            SetBusy(true);
            try
            {
                ConnectGameResult result = await ConnectGameCoreAsync(ip);
                WizardGameResultLabel.Text = result.Message;
                if (!result.Success)
                    WizardConnectGameButton.IsEnabled = true;
                else
                    ConnectGameButton.IsEnabled = false;
            }
            catch (Exception ex)
            {
                WizardGameResultLabel.Text = "ERROR: " + ex.Message;
                WizardConnectGameButton.IsEnabled = true;
            }
            finally
            {
                SetBusy(false);
            }
        }

        // ---- Memory Inspector ----------------------------------------------------
        // Read-only research tool: it connects through the same already-verified
        // session.Connection used by the outfit editor, lists regions (CMD_PROC_MAPS)
        // and reads bytes (CMD_PROC_READ) - both real ps4debug commands - then does
        // all scanning/comparison client-side (MemoryScanner). There is no write
        // control here on purpose: see the audit this was built from.

        private void SetMemoryInspectorControlsEnabled(bool enabled)
        {
            MemoryRefreshProcessButton.IsEnabled = enabled;
            MemoryLoadMapsButton.IsEnabled = enabled;
            MemoryReadButton.IsEnabled = enabled;
            MemoryCaptureSnapshotButton.IsEnabled = enabled;
            MemoryPrevPageButton.IsEnabled = enabled;
            MemoryNextPageButton.IsEnabled = enabled;
            MemoryAutoRefreshCheck.IsEnabled = enabled;
            PointerResolveButton.IsEnabled = enabled;
            WatchlistAddButton.IsEnabled = enabled;
            WatchlistRefreshAllButton.IsEnabled = enabled;
            if (!enabled)
            {
                MemoryProcessInfoLabel.Text = "No process info loaded.";
                MemoryMapsListBox.ItemsSource = null;
                memoryRegions = new List<MemoryEntry>();
                MemoryHexView.Text = "No read yet.";
                lastMemoryReadBytes = null;
                ConverterUseLastReadButton.IsEnabled = false;
                MemoryAutoRefreshCheck.IsChecked = false;
                StopMemoryAutoRefresh();
            }
        }

        private void StopMemoryAutoRefresh()
        {
            memoryAutoRefreshTimer?.Stop();
            memoryAutoRefreshTimer = null;
        }

        private void MemoryRefreshProcessButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (!attached || session.GamePid <= 0)
                return;

            if (!session.Connection.TryGetProcessInfo(session.GamePid, out ProcessInfo info))
            {
                MemoryProcessInfoLabel.Text = "Could not read process info.";
                return;
            }

            MemoryProcessInfoLabel.Text =
                $"PID {info.pid}\nName: {info.name}\nPath: {info.path}\nTitle ID: {info.titleid}\nContent ID: {info.contentid}";
            Log($"Memory Inspector: refreshed process info for PID {info.pid}.");
        }

        private void MemoryLoadMapsButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (!attached || session.GamePid <= 0)
                return;

            ProcessMap? map = session.Connection.GetProcessMaps(session.GamePid);
            if (map == null)
            {
                Log("Memory Inspector: could not read memory regions (not connected).");
                return;
            }

            memoryRegions = map.Entries;
            MemoryMapsListBox.ItemsSource = memoryRegions
                .Select(r => $"{r.name,-24} 0x{r.start:X}-0x{r.end:X}  ({r.end - r.start} bytes)  prot=0x{r.prot:X}")
                .ToList();
            Log($"Memory Inspector: loaded {memoryRegions.Count} memory regions.");
        }

        private void MemoryMapsListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            int index = MemoryMapsListBox.SelectedIndex;
            if (index < 0 || index >= memoryRegions.Count)
                return;

            MemoryEntry region = memoryRegions[index];
            MemoryAddressBox.Text = $"0x{region.start:X}";
            const ulong maxReadLength = 65536;
            ulong size = Math.Min(region.end - region.start, maxReadLength);
            MemoryLengthBox.Value = size;
        }

        private bool TryParseAddress(string text, out ulong address) => HexAddress.TryParse(text, out address);

        private void MemoryReadButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => DoMemoryRead(logIt: true);

        private void DoMemoryRead(bool logIt)
        {
            if (!attached || session.GamePid <= 0)
                return;

            if (!TryParseAddress(MemoryAddressBox.Text ?? string.Empty, out ulong address))
            {
                MemoryHexView.Text = "Invalid address. Use hex, e.g. 0x22971F338.";
                return;
            }

            int length = (int)(MemoryLengthBox.Value ?? 256);
            byte[]? data = session.Connection.ReadMemory(session.GamePid, address, length);
            if (data == null)
            {
                MemoryHexView.Text = "Read failed (not connected).";
                return;
            }

            HashSet<int>? changed = (lastMemoryReadBytes != null && lastMemoryReadAddress == address)
                ? ByteDiff.ChangedOffsets(lastMemoryReadBytes, data)
                : null;

            MemoryHexView.Text = FormatHexDump(address, data, changed);
            lastMemoryReadBytes = data;
            lastMemoryReadAddress = address;
            ConverterUseLastReadButton.IsEnabled = true;

            if (logIt)
            {
                string changeNote = changed != null ? $", {changed.Count} byte(s) changed since the previous read at this address" : "";
                Log($"Memory Inspector: read {data.Length} bytes at 0x{address:X}{changeNote}.");
            }
        }

        private void MemoryPrevPageButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => PageMemoryAddress(forward: false);
        private void MemoryNextPageButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => PageMemoryAddress(forward: true);

        private void PageMemoryAddress(bool forward)
        {
            if (!TryParseAddress(MemoryAddressBox.Text ?? string.Empty, out ulong address))
                return;

            ulong length = (ulong)(MemoryLengthBox.Value ?? 256);
            ulong newAddress = forward ? address + length : (address > length ? address - length : 0);
            MemoryAddressBox.Text = HexAddress.Format(newAddress);
            DoMemoryRead(logIt: true);
        }

        private void MemoryAutoRefreshCheck_Changed(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (!windowInitialized)
                return;

            StopMemoryAutoRefresh();
            if (MemoryAutoRefreshCheck.IsChecked != true)
                return;

            int intervalMs = (int)(MemoryRefreshIntervalBox.Value ?? 1000);
            memoryAutoRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(intervalMs) };
            memoryAutoRefreshTimer.Tick += (_, _) => DoMemoryRead(logIt: false);
            memoryAutoRefreshTimer.Start();
            Log($"Memory Inspector: auto-refresh started, every {intervalMs}ms.");
        }

        private static string FormatHexDump(ulong baseAddress, byte[] data, HashSet<int>? changedOffsets = null)
        {
            StringBuilder sb = new();
            for (int row = 0; row < data.Length; row += 16)
            {
                int rowLen = Math.Min(16, data.Length - row);
                sb.Append($"0x{baseAddress + (ulong)row:X8}  ");
                for (int i = 0; i < 16; i++)
                {
                    if (i >= rowLen)
                    {
                        sb.Append("   ");
                        continue;
                    }
                    bool changed = changedOffsets != null && changedOffsets.Contains(row + i);
                    sb.Append($"{data[row + i]:X2}{(changed ? '*' : ' ')}");
                }
                sb.Append(' ');
                for (int i = 0; i < rowLen; i++)
                {
                    byte b = data[row + i];
                    sb.Append(b is >= 0x20 and < 0x7F ? (char)b : '.');
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        private void MemoryCaptureSnapshotButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (!attached || session.GamePid <= 0)
                return;

            if (!TryParseAddress(MemoryAddressBox.Text ?? string.Empty, out ulong address))
            {
                Log("Memory Inspector: cannot capture snapshot, invalid address.");
                return;
            }

            int length = (int)(MemoryLengthBox.Value ?? 256);
            byte[]? data = session.Connection.ReadMemory(session.GamePid, address, length);
            if (data == null)
            {
                Log("Memory Inspector: snapshot capture failed (not connected).");
                return;
            }

            string label = string.IsNullOrWhiteSpace(MemorySnapshotLabelBox.Text)
                ? $"snapshot {memorySnapshots.Count + 1}"
                : MemorySnapshotLabelBox.Text!.Trim();

            memorySnapshots.Add(new MemorySnapshot(label, address, data));
            RefreshMemorySnapshotLists();
            Log($"Memory Inspector: captured snapshot '{label}' ({data.Length} bytes at 0x{address:X}).");
        }

        private void RefreshMemorySnapshotLists()
        {
            var display = memorySnapshots
                .Select(s => $"{s.Label} — 0x{s.BaseAddress:X} ({s.Data.Length}B, {s.CapturedAtUtc:HH:mm:ss})")
                .ToList();
            MemorySnapshotListBox.ItemsSource = display;
            MemorySnapshotACombo.ItemsSource = display;
            MemorySnapshotBCombo.ItemsSource = display;
        }

        private void MemoryScanModeCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            int mode = MemoryScanModeCombo.SelectedIndex;
            bool needsSnapshotB = mode is >= 1 and <= 4; // Changed/Unchanged/Increased/Decreased need A+B
            bool needsTarget = mode is 0 or 5; // Exact value, or Equals target

            MemorySnapshotBCombo.IsEnabled = needsSnapshotB || mode == 5;
            MemorySnapshotBLabel.IsVisible = needsSnapshotB || mode == 5;
            MemorySnapshotBCombo.IsVisible = needsSnapshotB || mode == 5;
            MemoryTargetValueBox.IsEnabled = needsTarget;
            MemoryTargetValueLabel.IsVisible = needsTarget;
            MemoryTargetValueBox.IsVisible = needsTarget;
        }

        private static MemoryValueType ParseValueType(int index) => (MemoryValueType)index;

        private void MemoryRunScanButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int modeIndex = MemoryScanModeCombo.SelectedIndex;
            MemoryValueType type = ParseValueType(MemoryValueTypeCombo.SelectedIndex);
            int aIndex = MemorySnapshotACombo.SelectedIndex;
            if (aIndex < 0 || aIndex >= memorySnapshots.Count)
            {
                Log("Memory Inspector: pick snapshot A first.");
                return;
            }
            MemorySnapshot a = memorySnapshots[aIndex];

            try
            {
                List<MemoryResultRow> rows = new();
                lastScanHits = null;
                lastDiffHits = null;
                lastResultsValueType = type;

                if (modeIndex == 0) // exact value in one snapshot
                {
                    if (!decimal.TryParse(MemoryTargetValueBox.Text, out decimal target))
                    {
                        Log("Memory Inspector: enter a numeric target value.");
                        return;
                    }
                    lastScanHits = MemoryScanner.FindValue(a, type, target);
                    rows.AddRange(lastScanHits.Select(h => new MemoryResultRow { Address = h.Address, Value = h.Value }));
                }
                else
                {
                    int bIndex = MemorySnapshotBCombo.SelectedIndex;
                    if (bIndex < 0 || bIndex >= memorySnapshots.Count)
                    {
                        Log("Memory Inspector: pick snapshot B too for this mode.");
                        return;
                    }
                    MemorySnapshot b = memorySnapshots[bIndex];

                    SnapshotCompareMode mode = modeIndex switch
                    {
                        1 => SnapshotCompareMode.Changed,
                        2 => SnapshotCompareMode.Unchanged,
                        3 => SnapshotCompareMode.Increased,
                        4 => SnapshotCompareMode.Decreased,
                        _ => SnapshotCompareMode.EqualsTarget,
                    };

                    decimal? target = null;
                    if (mode == SnapshotCompareMode.EqualsTarget)
                    {
                        if (!decimal.TryParse(MemoryTargetValueBox.Text, out decimal t))
                        {
                            Log("Memory Inspector: enter a numeric target value.");
                            return;
                        }
                        target = t;
                    }

                    lastDiffHits = MemoryScanner.CompareSnapshots(a, b, type, mode, target);
                    lastDiffMode = mode;
                    rows.AddRange(lastDiffHits.Select(h => new MemoryResultRow { Address = h.Address, OldValue = h.OldValue, NewValue = h.NewValue }));
                }

                memoryResults = rows;
                MemoryResultsFilterBox.Text = string.Empty;
                MemoryResultsListBox.ItemsSource = rows.Select(r => r.ToString()).ToList();
                MemoryExportReportButton.IsEnabled = rows.Count > 0;
                Log($"Memory Inspector: scan found {rows.Count} candidate address(es). These are not confirmed GTA V variables.");
            }
            catch (ArgumentException ex)
            {
                Log("Memory Inspector: " + ex.Message);
            }
        }

        private void MemoryResultsFilterBox_TextChanged(object? sender, Avalonia.Controls.TextChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            string filter = MemoryResultsFilterBox.Text ?? string.Empty;
            IEnumerable<MemoryResultRow> filtered = memoryResults;
            if (!string.IsNullOrWhiteSpace(filter))
            {
                filtered = lastDiffHits != null
                    ? MemoryReportExporter.FilterDiffHits(lastDiffHits, filter)
                        .Select(h => new MemoryResultRow { Address = h.Address, OldValue = h.OldValue, NewValue = h.NewValue })
                    : memoryResults.Where(r => r.ToString().Contains(filter, StringComparison.OrdinalIgnoreCase));
            }
            MemoryResultsListBox.ItemsSource = filtered.Select(r => r.ToString()).ToList();
        }

        private async void MemoryExportReportButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? report = lastDiffHits != null
                ? MemoryReportExporter.FormatDiffReport(lastDiffHits, lastResultsValueType, lastDiffMode, "ENKISH GTA RTM - Memory Inspector diff report")
                : lastScanHits != null
                    ? MemoryReportExporter.FormatScanReport(lastScanHits, lastResultsValueType, "ENKISH GTA RTM - Memory Inspector scan report")
                    : null;
            if (report == null)
            {
                Log("Memory Inspector: nothing to export yet - run a scan first.");
                return;
            }

            IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export memory report",
                SuggestedFileName = $"memory-report-{DateTime.Now:yyyyMMdd-HHmmss}.txt",
                FileTypeChoices = new[] { new FilePickerFileType("Text files") { Patterns = new[] { "*.txt" } } },
            });
            if (file == null)
                return;

            try
            {
                await using Stream stream = await file.OpenWriteAsync();
                await using StreamWriter writer = new StreamWriter(stream, Encoding.UTF8);
                await writer.WriteAsync(report);
                Log($"Memory Inspector: exported report to {file.Name}.");
            }
            catch (Exception ex)
            {
                Log("Memory Inspector: export error: " + ex.Message);
            }
        }

        private void MemoryResultsListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;
            MemorySaveCandidateButton.IsEnabled = MemoryResultsListBox.SelectedIndex >= 0;
        }

        private void MemorySaveCandidateButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int index = MemoryResultsListBox.SelectedIndex;
            if (index < 0 || index >= memoryResults.Count)
                return;

            string label = (MemoryEntryLabelBox.Text ?? string.Empty).Trim();
            if (label.Length == 0)
            {
                Log("Memory Inspector: give the candidate a label before saving.");
                return;
            }

            MemoryResultRow row = memoryResults[index];
            AddressConfidence confidence = (AddressConfidence)Math.Max(0, MemoryEntryConfidenceCombo.SelectedIndex);

            addressBookStore.Save(new AddressBookEntry
            {
                Label = label,
                AddressHex = $"0x{row.Address:X}",
                ValueType = ParseValueType(MemoryValueTypeCombo.SelectedIndex),
                GameVersion = session.Compatibility?.GameVersion ?? OutfitRtmSession.TargetGameVersion,
                TitleId = TitleIdLabel.Text?.Replace("Title ID: ", "") ?? string.Empty,
                Description = (MemoryEntryDescriptionBox.Text ?? string.Empty).Trim(),
                Region = (MemoryEntryRegionBox.Text ?? string.Empty).Trim(),
                FirmwareCompatibility = (MemoryEntryFirmwareBox.Text ?? string.Empty).Trim(),
                Notes = (MemoryEntryNotesBox.Text ?? string.Empty).Trim(),
                Evidence = (MemoryEntryEvidenceBox.Text ?? string.Empty).Trim(),
                Confidence = confidence,
            });

            RefreshMemoryAddressBookList();
            Log($"Memory Inspector: saved candidate '{label}' (0x{row.Address:X}) to the investigation journal as {confidence}.");
        }

        private void RefreshMemoryAddressBookList()
        {
            memoryAddressBook = addressBookStore.LoadAll();
            MemoryAddressBookListBox.ItemsSource = memoryAddressBook
                .Select(a => a.IsPointerChain
                    ? $"{a.Label} — pointer {a.BaseAddressHex}+[{a.PointerOffsets}] ({a.ValueType}) [{a.Confidence}]"
                    : $"{a.Label} — {a.AddressHex} ({a.ValueType}) [{a.Confidence}]")
                .ToList();
        }

        private void MemoryAddressBookListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;
            MemoryDeleteEntryButton.IsEnabled = MemoryAddressBookListBox.SelectedIndex >= 0;
        }

        private void MemoryDeleteEntryButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int index = MemoryAddressBookListBox.SelectedIndex;
            if (index < 0 || index >= memoryAddressBook.Count)
                return;

            string label = memoryAddressBook[index].Label;
            addressBookStore.Delete(label);
            RefreshMemoryAddressBookList();
            Log($"Memory Inspector: deleted journal entry '{label}'.");
        }

        // ---- Memory Inspector: Data type converter (pure byte decoding, no console) ----

        private void ConverterDecodeButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (!DataTypeConverter.TryParseHexBytes(ConverterInputBox.Text, out byte[] bytes))
            {
                ConverterOutputBox.Text = "Could not parse input as hex bytes. Use e.g. '2A 00 FF 00' or '2A00FF00'.";
                return;
            }
            RenderConversion(bytes);
        }

        private void ConverterUseLastReadButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (lastMemoryReadBytes == null)
                return;
            byte[] bytes = lastMemoryReadBytes.Take(8).ToArray();
            ConverterInputBox.Text = string.Join(" ", bytes.Select(b => b.ToString("X2")));
            RenderConversion(bytes);
        }

        private void RenderConversion(byte[] bytes)
        {
            DataTypeConversionResult r = DataTypeConverter.Convert(bytes);
            ConverterOutputBox.Text =
                $"Int8: {r.Int8 ?? "—"}   UInt8: {r.UInt8 ?? "—"}\n" +
                $"Int16: {r.Int16 ?? "—"}   UInt16: {r.UInt16 ?? "—"}\n" +
                $"Int32: {r.Int32 ?? "—"}   UInt32: {r.UInt32 ?? "—"}\n" +
                $"Int64: {r.Int64 ?? "—"}   UInt64: {r.UInt64 ?? "—"}\n" +
                $"Single: {r.Single ?? "—"}\n" +
                $"Double: {r.Double ?? "—"}\n" +
                $"Hex: {r.Hex}\n" +
                $"ASCII: {r.Ascii}\n" +
                $"UTF-8: {r.Utf8}";
        }

        // ---- Memory Inspector: Pointer investigation ----------------------------
        // Reads 8 bytes as a pointer, adds the next offset, repeats - the standard
        // pointer-chain technique, built only on the already-verified ReadMemory
        // primitive. Never asserts a hop is a real GTA V structure.

        private void PointerResolveButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (!attached || session.GamePid <= 0)
                return;

            if (!TryParseAddress(PointerBaseAddressBox.Text ?? string.Empty, out ulong baseAddress))
            {
                PointerChainOutputBox.Text = "Invalid base address.";
                return;
            }
            if (!PointerChainResolver.TryParseOffsets(PointerOffsetsBox.Text, out List<long> offsets))
            {
                PointerChainOutputBox.Text = "Invalid offsets. Use comma-separated signed hex/decimal, e.g. 0x10,-0x8,0x20.";
                return;
            }

            List<PointerHop> hops = PointerChainResolver.Resolve(baseAddress, offsets,
                (addr, len) => session.Connection.ReadMemory(session.GamePid, addr, len));

            lastPointerChain = hops;
            PointerUseFinalAddressButton.IsEnabled = hops.Count > 0;
            PointerSaveCandidateButton.IsEnabled = hops.Count > 0;

            if (hops.Count == 0)
            {
                PointerChainOutputBox.Text = offsets.Count == 0
                    ? "No offsets given - nothing to resolve."
                    : "Chain stopped immediately: could not read memory at the base address.";
                return;
            }

            StringBuilder sb = new();
            for (int i = 0; i < hops.Count; i++)
            {
                PointerHop hop = hops[i];
                sb.AppendLine($"Hop {i + 1}: [0x{hop.Address:X}] = 0x{hop.PointerValue:X}  + {hop.OffsetApplied:+0;-0} -> 0x{hop.NextAddress:X}");
            }
            bool complete = hops.Count == offsets.Count;
            sb.Append(complete
                ? $"Final address: 0x{hops[^1].NextAddress:X}"
                : $"Chain stopped early at hop {hops.Count} of {offsets.Count} (read failed) - last reached address: 0x{hops[^1].NextAddress:X}");
            PointerChainOutputBox.Text = sb.ToString();
            Log($"Memory Inspector: resolved pointer chain, {hops.Count} of {offsets.Count} hop(s) completed.");
        }

        private void PointerUseFinalAddressButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (lastPointerChain == null || lastPointerChain.Count == 0)
                return;
            MemoryAddressBox.Text = HexAddress.Format(lastPointerChain[^1].NextAddress);
        }

        private void PointerSaveCandidateButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (lastPointerChain == null || lastPointerChain.Count == 0)
                return;

            string label = (MemoryEntryLabelBox.Text ?? string.Empty).Trim();
            if (label.Length == 0)
            {
                Log("Memory Inspector: give the pointer candidate a label before saving.");
                return;
            }

            AddressConfidence confidence = (AddressConfidence)Math.Max(0, MemoryEntryConfidenceCombo.SelectedIndex);
            addressBookStore.Save(new AddressBookEntry
            {
                Label = label,
                BaseAddressHex = PointerBaseAddressBox.Text ?? string.Empty,
                PointerOffsets = PointerOffsetsBox.Text ?? string.Empty,
                AddressHex = HexAddress.Format(lastPointerChain[^1].NextAddress),
                ValueType = ParseValueType(MemoryValueTypeCombo.SelectedIndex),
                GameVersion = session.Compatibility?.GameVersion ?? OutfitRtmSession.TargetGameVersion,
                TitleId = TitleIdLabel.Text?.Replace("Title ID: ", "") ?? string.Empty,
                Description = (MemoryEntryDescriptionBox.Text ?? string.Empty).Trim(),
                Region = (MemoryEntryRegionBox.Text ?? string.Empty).Trim(),
                FirmwareCompatibility = (MemoryEntryFirmwareBox.Text ?? string.Empty).Trim(),
                Notes = (MemoryEntryNotesBox.Text ?? string.Empty).Trim(),
                Evidence = (MemoryEntryEvidenceBox.Text ?? string.Empty).Trim(),
                Confidence = confidence,
            });

            RefreshMemoryAddressBookList();
            Log($"Memory Inspector: saved pointer candidate '{label}' to the investigation journal as {confidence}.");
        }

        // ---- Memory Inspector: Watchlist (live-polled addresses with history) ---

        private void WatchlistAddButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (!TryParseAddress(MemoryAddressBox.Text ?? string.Empty, out ulong address))
            {
                Log("Memory Inspector: enter a valid address before adding to the watchlist.");
                return;
            }

            string label = (WatchlistLabelBox.Text ?? string.Empty).Trim();
            if (label.Length == 0)
                label = $"watch {HexAddress.Format(address)}";
            string category = (WatchlistCategoryBox.Text ?? string.Empty).Trim();
            if (category.Length == 0)
                category = "Uncategorized";

            watchlistStore.Save(new WatchlistEntry
            {
                Label = label,
                AddressHex = HexAddress.Format(address),
                ValueType = ParseValueType(MemoryValueTypeCombo.SelectedIndex),
                Category = category,
            });

            RefreshWatchlistList();
            Log($"Memory Inspector: added '{label}' (0x{address:X}) to the watchlist.");
        }

        private void RefreshWatchlistList()
        {
            watchlist = watchlistStore.LoadAll();
            WatchlistListBox.ItemsSource = watchlist
                .Select(w => $"[{w.Category}] {w.Label} — {w.AddressHex} ({w.ValueType}) = {(w.History.Count > 0 ? w.History[^1].Value.ToString() : "—")}")
                .ToList();
        }

        private void WatchlistRefreshAllButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (!attached || session.GamePid <= 0)
                return;

            int updated = 0;
            foreach (WatchlistEntry entry in watchlist)
            {
                if (!entry.TryGetAddress(out ulong address))
                    continue;
                int size = MemoryValueCodec.SizeOf(entry.ValueType);
                byte[]? data = session.Connection.ReadMemory(session.GamePid, address, size);
                if (data == null || !MemoryValueCodec.TryRead(data, 0, entry.ValueType, out decimal value))
                    continue;

                entry.AddSample(value);
                watchlistStore.Save(entry);
                updated++;
            }

            RefreshWatchlistList();
            Log($"Memory Inspector: refreshed {updated} of {watchlist.Count} watchlist entr{(watchlist.Count == 1 ? "y" : "ies")}.");
        }

        private void WatchlistListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            int index = WatchlistListBox.SelectedIndex;
            WatchlistDeleteButton.IsEnabled = index >= 0;
            if (index < 0 || index >= watchlist.Count)
            {
                WatchlistHistoryBox.Text = "Select a watchlist entry to see its value history.";
                return;
            }

            WatchlistEntry entry = watchlist[index];
            WatchlistHistoryBox.Text = entry.History.Count == 0
                ? "No samples recorded yet - use 'Refresh all' while connected."
                : string.Join("\n", entry.History.Select(s => $"{s.CapturedUtc:HH:mm:ss}  {s.Value}"));
        }

        private void WatchlistDeleteButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int index = WatchlistListBox.SelectedIndex;
            if (index < 0 || index >= watchlist.Count)
                return;

            string label = watchlist[index].Label;
            watchlistStore.Delete(label);
            RefreshWatchlistList();
            Log($"Memory Inspector: deleted watchlist entry '{label}'.");
        }

        private async void WatchlistExportButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export watchlist",
                SuggestedFileName = $"watchlist-{DateTime.Now:yyyyMMdd-HHmmss}.json",
                FileTypeChoices = new[] { new FilePickerFileType("JSON files") { Patterns = new[] { "*.json" } } },
            });
            if (file == null)
                return;

            try
            {
                string? localPath = file.TryGetLocalPath();
                if (localPath == null)
                {
                    Log("Memory Inspector: export requires a local file path.");
                    return;
                }
                watchlistStore.ExportTo(localPath);
                Log($"Memory Inspector: exported watchlist to {file.Name}.");
            }
            catch (Exception ex)
            {
                Log("Memory Inspector: watchlist export error: " + ex.Message);
            }
        }

        private async void WatchlistImportButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Import watchlist",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("JSON files") { Patterns = new[] { "*.json" } } },
            });
            if (files.Count == 0)
                return;

            try
            {
                string? localPath = files[0].TryGetLocalPath();
                if (localPath == null)
                {
                    Log("Memory Inspector: import requires a local file path.");
                    return;
                }
                int count = watchlistStore.ImportFrom(localPath);
                RefreshWatchlistList();
                Log($"Memory Inspector: imported {count} watchlist entr{(count == 1 ? "y" : "ies")}.");
            }
            catch (Exception ex)
            {
                Log("Memory Inspector: watchlist import error: " + ex.Message);
            }
        }

        // ---- Console Manager ------------------------------------------------------
        // Saved console shortcuts and local connection diagnostics only - a saved
        // profile or a past history entry is never treated as proof a console is
        // reachable right now.

        private void LogConnectionHistory(string ip, string step, bool success, string message)
        {
            connectionHistoryLog.Append(new ConnectionHistoryEntry { Ip = ip, Step = step, Success = success, Message = message });
            RefreshConnectionHistoryList();
        }

        private void RefreshConnectionHistoryList()
        {
            List<ConnectionHistoryEntry> entries = connectionHistoryLog.LoadAll();
            entries.Reverse();
            ConnectionHistoryListBox.ItemsSource = entries.Select(e => e.ToString()).ToList();
        }

        private void ConnectionHistoryClearButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            connectionHistoryLog.Clear();
            RefreshConnectionHistoryList();
            Log("Console Manager: cleared connection history.");
        }

        // Expandable error-details panel: the ListBox's own items are truncated by
        // its column width, but the full message was always in the log - this just
        // surfaces it in full for whichever entry is selected, never a new field.
        private void ConnectionHistoryListBox_SelectionChanged(object? sender, Avalonia.Controls.SelectionChangedEventArgs e)
        {
            ConnectionHistoryDetailTextBlock.Text = ConnectionHistoryListBox.SelectedItem as string
                ?? "Select an entry above to see its full error message.";
        }

        private void DashboardRecentActivityListBox_SelectionChanged(object? sender, Avalonia.Controls.SelectionChangedEventArgs e)
        {
            DashboardActivityDetailTextBlock.Text = DashboardRecentActivityListBox.SelectedItem as string
                ?? "Select an entry above to see its full message.";
        }

        private void RefreshConsoleProfileList()
        {
            consoleProfiles = consoleProfileStore.LoadAll();
            ConsoleProfileListBox.ItemsSource = consoleProfiles.Select(p => $"{p.Label} — {p.Ip}").ToList();
        }

        private void ConsoleProfileSaveButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string label = (ConsoleProfileLabelBox.Text ?? string.Empty).Trim();
            string ip = (ConsoleProfileIpBox.Text ?? string.Empty).Trim();
            if (label.Length == 0 || ip.Length == 0)
            {
                Log("Console Manager: enter both a label and an IP before saving a profile.");
                return;
            }

            consoleProfileStore.Save(new ConsoleProfile { Label = label, Ip = ip });
            RefreshConsoleProfileList();
            Log($"Console Manager: saved profile '{label}' ({ip}).");
        }

        private void ConsoleProfileListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;
            bool hasSelection = ConsoleProfileListBox.SelectedIndex >= 0;
            ConsoleProfileUseButton.IsEnabled = hasSelection;
            ConsoleProfileDeleteButton.IsEnabled = hasSelection;
        }

        private void ConsoleProfileUseButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int index = ConsoleProfileListBox.SelectedIndex;
            if (index < 0 || index >= consoleProfiles.Count)
                return;
            IpTextBox.Text = consoleProfiles[index].Ip;
            Log($"Console Manager: using IP from profile '{consoleProfiles[index].Label}'.");
        }

        private void ConsoleProfileDeleteButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int index = ConsoleProfileListBox.SelectedIndex;
            if (index < 0 || index >= consoleProfiles.Count)
                return;
            string label = consoleProfiles[index].Label;
            consoleProfileStore.Delete(label);
            RefreshConsoleProfileList();
            Log($"Console Manager: deleted profile '{label}'.");
        }

        private void CheckPs4debugReachableButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string ip = IpTextBox.Text?.Trim() ?? string.Empty;
            if (ip.Length == 0)
            {
                Log("Console Manager: enter a PS4 IP first.");
                return;
            }
            bool reachable = session.Connection.IsDebugActive(ip);
            ConsoleDiagnosticsResultLabel.Text = reachable
                ? $"ps4debug command port (744) at {ip}: something is already answering (payload likely already loaded)."
                : $"ps4debug command port (744) at {ip}: nothing answering.";
        }

        private void CheckPayloadLoaderReachableButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string ip = IpTextBox.Text?.Trim() ?? string.Empty;
            if (ip.Length == 0)
            {
                Log("Console Manager: enter a PS4 IP first.");
                return;
            }
            int port = (int)(PayloadLoaderPortBox.Value ?? 9090);
            bool reachable = session.Connection.IsPayloadLoaderReachable(ip, port);
            ConsoleDiagnosticsResultLabel.Text = reachable
                ? $"GoldHEN Payload Loader (port {port}) at {ip}: reachable."
                : $"GoldHEN Payload Loader (port {port}) at {ip}: not reachable - check it's enabled in GoldHEN's Server Settings.";
        }

        private void CheckRunningPayloadVersionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? version = session.Connection.GetRunningPayloadVersion();
            RunningPayloadVersionLabel.Text = version ?? "Could not query (not connected, or the running payload didn't answer CMD_VERSION).";
        }

        private async void FtpListButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string ip = IpTextBox.Text?.Trim() ?? string.Empty;
            if (ip.Length == 0)
            {
                Log("Console Manager: enter a PS4 IP first.");
                return;
            }
            string path = string.IsNullOrWhiteSpace(FtpPathBox.Text) ? "/" : FtpPathBox.Text!.Trim();
            int port = (int)(FtpPortBox.Value ?? 2121);

            FtpListButton.IsEnabled = false;
            try
            {
                List<FtpEntry>? entries = await Task.Run(() => session.Connection.ListFtpDirectory(ip, path, port));
                if (entries == null)
                {
                    Log($"Console Manager: FTP listing of '{path}' failed (no FTP server answered on {ip}:{port}).");
                    ftpListing = new List<FtpEntry>();
                }
                else
                {
                    ftpListing = entries;
                    Log($"Console Manager: listed {entries.Count} entr{(entries.Count == 1 ? "y" : "ies")} at '{path}'.");
                }
                FtpListingListBox.ItemsSource = ftpListing
                    .Select(f => f.IsDirectory ? $"[DIR] {f.Name}" : $"{f.Name}  ({f.SizeBytes} bytes, {f.RawDate})")
                    .ToList();
            }
            finally
            {
                FtpListButton.IsEnabled = true;
            }
        }

        private void FtpListingListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;
            int index = FtpListingListBox.SelectedIndex;
            FtpDownloadButton.IsEnabled = index >= 0 && index < ftpListing.Count && !ftpListing[index].IsDirectory;
        }

        private async void FtpDownloadButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int index = FtpListingListBox.SelectedIndex;
            if (index < 0 || index >= ftpListing.Count || ftpListing[index].IsDirectory)
                return;

            string ip = IpTextBox.Text?.Trim() ?? string.Empty;
            string remoteDir = string.IsNullOrWhiteSpace(FtpPathBox.Text) ? "/" : FtpPathBox.Text!.Trim();
            string remotePath = remoteDir.TrimEnd('/') + "/" + ftpListing[index].Name;
            int port = (int)(FtpPortBox.Value ?? 2121);

            IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Download FTP file",
                SuggestedFileName = ftpListing[index].Name,
            });
            if (file == null)
                return;

            string? localPath = file.TryGetLocalPath();
            if (localPath == null)
            {
                Log("Console Manager: download requires a local file path.");
                return;
            }

            bool ok = await Task.Run(() => session.Connection.DownloadFtpFile(ip, remotePath, localPath, port));
            Log(ok ? $"Console Manager: downloaded '{remotePath}' to {file.Name}." : $"Console Manager: download of '{remotePath}' failed.");
        }

        // ---- Payload Centre --------------------------------------------------------
        // payload/ps4debug.bin is the one real payload this project has (see
        // PS4Connection/PS4DBG). This is unrelated to Story Mode's "Payload Manager:
        // validate" button, which is about a save file's own encrypted content.

        private void RefreshPayloadLibraryList()
        {
            payloadLibrary = PayloadLibrary.Scan(payloadDirectory);
            PayloadLibraryListBox.ItemsSource = payloadLibrary.Select(p => $"{p.FileName} ({p.SizeBytes} bytes)").ToList();
        }

        private void PayloadLibraryRefreshButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            RefreshPayloadLibraryList();
            Log($"Payload Centre: refreshed library, {payloadLibrary.Count} payload(s) found.");
        }

        private void PayloadLibraryListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            int index = PayloadLibraryListBox.SelectedIndex;
            bool hasSelection = index >= 0 && index < payloadLibrary.Count;
            PayloadBackupNowButton.IsEnabled = hasSelection;

            if (!hasSelection)
            {
                PayloadDetailsBox.Text = "Select a payload above.";
                RefreshPayloadBackupList(null);
                return;
            }

            PayloadInfo info = payloadLibrary[index];
            PayloadDetailsBox.Text =
                $"File: {info.FileName}\n" +
                $"Path: {info.FullPath}\n" +
                $"Size: {info.SizeBytes} bytes\n" +
                $"Last modified (UTC): {info.LastModifiedUtc:yyyy-MM-dd HH:mm:ss}\n" +
                $"SHA-256: {info.Sha256}\n\n" +
                $"{info.Description}";
            RefreshPayloadBackupList(info.FileName);
        }

        private void RefreshPayloadBackupList(string? payloadFileName)
        {
            selectedPayloadFileNameForBackups = payloadFileName;
            payloadBackups = payloadFileName == null
                ? new List<PayloadBackupInfo>()
                : payloadBackupManager.ListBackups().Where(b => b.OriginalFileName == payloadFileName).ToList();
            PayloadBackupListBox.ItemsSource = payloadBackups
                .Select(b => $"{b.CreatedUtc:yyyy-MM-dd HH:mm:ss} UTC — {Path.GetFileName(b.BackupPath)}")
                .ToList();
        }

        private void PayloadBackupListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;
            PayloadRestoreButton.IsEnabled = PayloadBackupListBox.SelectedIndex >= 0;
        }

        private void PayloadBackupNowButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int index = PayloadLibraryListBox.SelectedIndex;
            if (index < 0 || index >= payloadLibrary.Count)
                return;

            try
            {
                PayloadBackupInfo backup = payloadBackupManager.CreateBackup(payloadLibrary[index].FullPath);
                RefreshPayloadBackupList(payloadLibrary[index].FileName);
                Log($"Payload Centre: backed up '{payloadLibrary[index].FileName}' to {Path.GetFileName(backup.BackupPath)}.");
            }
            catch (Exception ex)
            {
                Log("Payload Centre: backup failed: " + ex.Message);
            }
        }

        private void PayloadRestoreButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int backupIndex = PayloadBackupListBox.SelectedIndex;
            int libraryIndex = PayloadLibraryListBox.SelectedIndex;
            if (backupIndex < 0 || backupIndex >= payloadBackups.Count || libraryIndex < 0 || libraryIndex >= payloadLibrary.Count)
                return;

            try
            {
                payloadBackupManager.Restore(payloadBackups[backupIndex].BackupPath, payloadLibrary[libraryIndex].FullPath, overwrite: true);
                RefreshPayloadLibraryList();
                Log($"Payload Centre: restored '{Path.GetFileName(payloadBackups[backupIndex].BackupPath)}' over {payloadLibrary[libraryIndex].FileName}.");
            }
            catch (Exception ex)
            {
                Log("Payload Centre: restore failed: " + ex.Message);
            }
        }

        private void PayloadCheckStatusButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string ip = IpTextBox.Text?.Trim() ?? string.Empty;
            bool available = File.Exists(payloadPath);
            StringBuilder sb = new();
            sb.AppendLine($"Available locally: {(available ? "yes" : "no")} ({payloadPath})");

            if (ip.Length == 0)
            {
                sb.AppendLine("Loaded on console: not checked (enter a PS4 IP above).");
            }
            else
            {
                bool loaded = session.Connection.IsDebugActive(ip);
                sb.AppendLine($"Loaded on console ({ip}): {(loaded ? "yes - ps4debug command port is answering" : "no - nothing answering on port 744")}");
            }
            PayloadStatusLabel.Text = sb.ToString();
        }

        private void RefreshPayloadUploadHistoryList()
        {
            List<PayloadUploadLogEntry> entries = payloadUploadLog.LoadAll();
            entries.Reverse();
            PayloadUploadHistoryListBox.ItemsSource = entries.Select(e => e.ToString()).ToList();
        }

        private void PayloadUploadHistoryClearButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            payloadUploadLog.Clear();
            RefreshPayloadUploadHistoryList();
            Log("Payload Centre: cleared upload history.");
        }

        // ---- Mod Menu Creator ------------------------------------------------------
        // Designs a project's menu tree/appearance and binds options to either a single
        // FeatureLibrary entry or an ActionScript - both of which only ever call into this
        // app's own already-verified Story Mode save-editor / outfit live-memory backend.
        // Nothing here contacts a PS4 as "native code": there is no verified CSC/PRX/SPRX
        // format or PS4 homebrew SDK in this project, so "building" only produces this
        // app's own reopenable JSON project package (see ModMenuPackager).

        private MenuDefinition? CurrentModMenu()
            => modMenuCurrentProject != null && modMenuCurrentMenuId != null
                ? ModMenuProjectEditor.FindMenu(modMenuCurrentProject, modMenuCurrentMenuId)
                : null;

        private MenuOption? SelectedModMenuOption()
        {
            MenuDefinition? menu = CurrentModMenu();
            int index = ModMenuOptionsListBox.SelectedIndex;
            return menu != null && index >= 0 && index < menu.Options.Count ? menu.Options[index] : null;
        }

        private ActionScript? SelectedModMenuScript()
            => modMenuCurrentProject != null && ModMenuActionScriptListBox.SelectedIndex >= 0 && ModMenuActionScriptListBox.SelectedIndex < modMenuCurrentProject.ActionScripts.Count
                ? modMenuCurrentProject.ActionScripts[ModMenuActionScriptListBox.SelectedIndex]
                : null;

        private FeatureActionDefinition? GetSelectedModMenuFeature()
        {
            int index = ModMenuFeatureListBox.SelectedIndex;
            return index >= 0 && index < modMenuFeatureListItems.Count ? modMenuFeatureListItems[index] : null;
        }

        private static Dictionary<string, string> ParseModMenuParameterLines(string? text)
        {
            var result = new Dictionary<string, string>();
            if (string.IsNullOrWhiteSpace(text))
                return result;

            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0)
                    continue;
                int eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;
                result[line[..eq].Trim()] = line[(eq + 1)..].Trim();
            }
            return result;
        }

        private static IBrush ParseModMenuColor(string hex, IBrush fallback)
        {
            try { return new SolidColorBrush(Color.Parse(hex)); }
            catch { return fallback; }
        }

        // ---- projects ----

        private void RefreshModMenuProjectList()
        {
            modMenuProjectNames = modMenuProjectStore.ListProjectNames();
            ModMenuProjectListBox.ItemsSource = modMenuProjectNames;
        }

        private void ModMenuNewProjectButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string name = (ModMenuNewProjectNameBox.Text ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                Log("Mod Menu Creator: enter a project name first.");
                return;
            }
            if (modMenuProjectStore.Exists(name))
            {
                Log($"Mod Menu Creator: a project named '{name}' already exists.");
                return;
            }

            ModMenuProject project = ModMenuProjectEditor.CreateNewProject(name);
            modMenuProjectStore.Save(project);
            ModMenuNewProjectNameBox.Text = string.Empty;
            RefreshModMenuProjectList();
            ModMenuProjectListBox.SelectedItem = name;
            Log($"Mod Menu Creator: created project '{name}'.");
        }

        private void ModMenuProjectListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            string? name = ModMenuProjectListBox.SelectedItem as string;
            bool hasSelection = name != null;

            ModMenuSaveProjectButton.IsEnabled = hasSelection;
            ModMenuDuplicateProjectButton.IsEnabled = hasSelection;
            ModMenuDeleteProjectButton.IsEnabled = hasSelection;
            ModMenuExportProjectButton.IsEnabled = hasSelection;
            ModMenuProjectNotesBox.IsEnabled = hasSelection;

            if (name == null)
            {
                modMenuCurrentProject = null;
                modMenuCurrentMenuId = null;
                ModMenuProjectNotesBox.Text = string.Empty;
                RefreshModMenuMenuCombo();
                RefreshModMenuActionScriptList();
                RefreshModMenuFunctionList();
                RefreshModMenuOptionBindingCombos();
                RefreshModMenuBuildHistoryList();
                RefreshModMenuThemeLists();
                LoadModMenuControllerFields();
                ModMenuValidationResultsBox.Text = "Not validated yet.";
                ModMenuPreviewPanel.Children.Clear();
                return;
            }

            modMenuCurrentProject = modMenuProjectStore.Load(name);
            modMenuCurrentMenuId = modMenuCurrentProject.RootMenuId;
            ModMenuProjectNotesBox.Text = modMenuCurrentProject.Notes;

            RefreshModMenuMenuCombo();
            RefreshModMenuActionScriptList();
            RefreshModMenuFunctionList();
            RefreshModMenuOptionBindingCombos();
            RefreshModMenuBuildHistoryList();
            RefreshModMenuThemeLists();
            LoadModMenuControllerFields();
            LoadModMenuAppearanceFields();
            ModMenuValidationResultsBox.Text = "Not validated yet.";
        }

        private void ModMenuSaveProjectButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
                return;

            modMenuCurrentProject.Notes = ModMenuProjectNotesBox.Text ?? string.Empty;
            modMenuProjectStore.Save(modMenuCurrentProject);
            RefreshModMenuBuildHistoryList();
            Log($"Mod Menu Creator: saved project '{modMenuCurrentProject.Name}'.");
        }

        private async void ModMenuDuplicateProjectButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
                return;

            string? newName = await Dialogs.PromptAsync(this, "Duplicate project", "New project name:", modMenuCurrentProject.Name + " copy");
            if (string.IsNullOrWhiteSpace(newName))
                return;
            newName = newName.Trim();
            if (modMenuProjectStore.Exists(newName))
            {
                Log($"Mod Menu Creator: a project named '{newName}' already exists.");
                return;
            }

            modMenuProjectStore.Duplicate(modMenuCurrentProject, newName);
            RefreshModMenuProjectList();
            ModMenuProjectListBox.SelectedItem = newName;
            Log($"Mod Menu Creator: duplicated project as '{newName}'.");
        }

        private async void ModMenuDeleteProjectButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
                return;

            string name = modMenuCurrentProject.Name;
            bool confirmed = await Dialogs.ConfirmAsync(this, "Delete project", $"Delete mod menu project '{name}'? This also deletes its build history and version snapshots.");
            if (!confirmed)
                return;

            modMenuProjectStore.Delete(name);
            RefreshModMenuProjectList();
            Log($"Mod Menu Creator: deleted project '{name}'.");
        }

        private async void ModMenuExportProjectButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
                return;

            IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export mod menu project",
                SuggestedFileName = modMenuCurrentProject.Name + ".json",
                FileTypeChoices = new[] { new FilePickerFileType("JSON files") { Patterns = new[] { "*.json" } } },
            });
            if (file?.TryGetLocalPath() is not string path)
                return;

            modMenuProjectStore.Export(modMenuCurrentProject, path);
            Log($"Mod Menu Creator: exported project to '{path}'.");
        }

        private async void ModMenuImportProjectButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Import mod menu project",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("JSON files") { Patterns = new[] { "*.json" } } },
            });
            if (files.Count == 0 || files[0].TryGetLocalPath() is not string path)
                return;

            try
            {
                ModMenuProject imported = modMenuProjectStore.Import(path);
                RefreshModMenuProjectList();
                ModMenuProjectListBox.SelectedItem = imported.Name;
                Log($"Mod Menu Creator: imported project '{imported.Name}'.");
            }
            catch (Exception ex)
            {
                Log("Mod Menu Creator: import failed: " + ex.Message);
            }
        }

        // ---- menu tree ----

        private void RefreshModMenuMenuCombo(string? selectMenuId = null)
        {
            if (modMenuCurrentProject == null)
            {
                ModMenuMenuComboBox.ItemsSource = null;
                return;
            }

            var items = modMenuCurrentProject.Menus
                .Select(m => new ModMenuMenuComboItem { Id = m.Id, Title = m.Id == modMenuCurrentProject.RootMenuId ? $"{m.Title} (root)" : m.Title })
                .ToList();
            string targetId = selectMenuId ?? modMenuCurrentMenuId ?? modMenuCurrentProject.RootMenuId;

            ModMenuMenuComboBox.ItemsSource = items;
            ModMenuMenuComboBox.SelectedItem = items.FirstOrDefault(i => i.Id == targetId) ?? items.FirstOrDefault();
        }

        private void ModMenuMenuComboBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            modMenuCurrentMenuId = (ModMenuMenuComboBox.SelectedItem as ModMenuMenuComboItem)?.Id;
            bool hasMenu = modMenuCurrentMenuId != null;
            ModMenuAddOptionButton.IsEnabled = hasMenu;
            ModMenuNewSubmenuTitleBox.IsEnabled = hasMenu;
            ModMenuAddSubmenuButton.IsEnabled = hasMenu;

            RefreshModMenuOptionsList();
            RenderModMenuPreview();
        }

        private void ModMenuAddSubmenuButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null || modMenuCurrentMenuId == null)
                return;

            string title = (ModMenuNewSubmenuTitleBox.Text ?? string.Empty).Trim();
            if (title.Length == 0)
            {
                Log("Mod Menu Creator: enter a submenu title first.");
                return;
            }

            ModMenuProjectEditor.AddSubmenu(modMenuCurrentProject, modMenuCurrentMenuId, title);
            ModMenuNewSubmenuTitleBox.Text = string.Empty;
            RefreshModMenuMenuCombo(modMenuCurrentMenuId);
            Log($"Mod Menu Creator: added submenu '{title}'.");
        }

        // ---- options ----

        private void RefreshModMenuOptionsList()
        {
            MenuDefinition? menu = CurrentModMenu();
            ModMenuOptionsListBox.ItemsSource = menu?.Options
                .Select(o => $"[{o.Type}] {o.Label}{(o.Enabled ? string.Empty : " (disabled)")}")
                .ToList() ?? new List<string>();
            RenderModMenuPreview();
        }

        private void ModMenuOptionsListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            MenuOption? option = SelectedModMenuOption();
            bool hasSelection = option != null;
            int index = ModMenuOptionsListBox.SelectedIndex;
            int count = CurrentModMenu()?.Options.Count ?? 0;

            ModMenuDuplicateOptionButton.IsEnabled = hasSelection;
            ModMenuDeleteOptionButton.IsEnabled = hasSelection;
            ModMenuMoveOptionUpButton.IsEnabled = hasSelection && index > 0;
            ModMenuMoveOptionDownButton.IsEnabled = hasSelection && index < count - 1;
            ModMenuOpenSubmenuButton.IsEnabled = hasSelection && option!.Type == MenuOptionType.Submenu;

            FeatureActionDefinition? selectedFeature = GetSelectedModMenuFeature();
            ModMenuBindFeatureToOptionButton.IsEnabled = hasSelection && selectedFeature != null && selectedFeature.Status == FeatureStatus.Verified;
            ModMenuBindScriptToOptionButton.IsEnabled = hasSelection && SelectedModMenuScript() != null;

            ModMenuOptionEditorPanel.IsVisible = hasSelection;
            ModMenuNoOptionLabel.IsVisible = !hasSelection;

            if (option == null)
                return;

            ModMenuOptionLabelBox.Text = option.Label;
            ModMenuOptionDescriptionBox.Text = option.Description;
            ModMenuOptionTypeComboBox.SelectedItem = option.Type;
            ModMenuOptionEnabledCheck.IsChecked = option.Enabled;
            ModMenuToggleDefaultCheck.IsChecked = option.DefaultBool;
            ModMenuIntMinBox.Value = option.MinInt;
            ModMenuIntMaxBox.Value = option.MaxInt;
            ModMenuIntDefaultBox.Value = option.DefaultInt;
            ModMenuFloatMinBox.Value = (decimal)option.MinFloat;
            ModMenuFloatMaxBox.Value = (decimal)option.MaxFloat;
            ModMenuFloatDefaultBox.Value = (decimal)option.DefaultFloat;
            ModMenuListItemsBox.Text = string.Join('\n', option.ListItems);
            ModMenuListDefaultIndexBox.Value = option.DefaultListIndex;
            ModMenuConfirmPromptBox.Text = option.ConfirmPrompt;
            ModMenuSubmenuTargetLabel.Text = option.SubmenuId != null
                ? ModMenuProjectEditor.FindMenu(modMenuCurrentProject!, option.SubmenuId)?.Title ?? "(missing)"
                : "(none)";
            ModMenuManualMinBox.Value = (decimal)option.MinFloat;
            ModMenuManualMaxBox.Value = (decimal)option.MaxFloat;
            ModMenuManualDefaultBox.Value = (decimal)option.DefaultFloat;
            ModMenuTimerSecondsBox.Value = (decimal)option.TimerSeconds;
            ModMenuOptionPrefixBox.Text = option.Prefix;
            ModMenuOptionSuffixBox.Text = option.Suffix;
            ModMenuOptionDecimalPlacesBox.Value = option.DecimalPlaces;
            ModMenuOptionAllowManualEntryCheck.IsChecked = option.AllowManualEntry;
            ModMenuOptionAllowControllerAdjustCheck.IsChecked = option.AllowControllerAdjustment;
            ModMenuOptionPersistentCheck.IsChecked = option.Persistent;
            ModMenuOptionResetOnExitCheck.IsChecked = option.ResetOnExit;

            UpdateModMenuTypeFieldVisibility(option.Type);

            RefreshModMenuOptionBindingCombos();
            ModMenuOptionFeatureBindingCombo.SelectedItem = (ModMenuOptionFeatureBindingCombo.ItemsSource as List<ModMenuFeatureComboItem>)?
                .FirstOrDefault(i => i.Id == option.BoundFeatureActionId);
            ModMenuOptionActionScriptBindingCombo.SelectedItem = (ModMenuOptionActionScriptBindingCombo.ItemsSource as List<ModMenuScriptComboItem>)?
                .FirstOrDefault(i => i.Id == option.BoundActionScriptId);
            ModMenuOptionCustomFunctionCombo.SelectedItem = (ModMenuOptionCustomFunctionCombo.ItemsSource as List<ModMenuFunctionComboItem>)?
                .FirstOrDefault(i => i.Id == option.BoundCustomFunctionId);
        }

        private void UpdateModMenuTypeFieldVisibility(MenuOptionType type)
        {
            ModMenuToggleFieldsPanel.IsVisible = type == MenuOptionType.Toggle;
            ModMenuIntFieldsPanel.IsVisible = type == MenuOptionType.IntSlider;
            ModMenuFloatFieldsPanel.IsVisible = type == MenuOptionType.FloatSlider;
            ModMenuListFieldsPanel.IsVisible = type == MenuOptionType.List || type == MenuOptionType.MultiSelect;
            ModMenuConfirmFieldsPanel.IsVisible = type == MenuOptionType.Confirm;
            ModMenuSubmenuFieldsPanel.IsVisible = type == MenuOptionType.Submenu;
            ModMenuManualNumberFieldsPanel.IsVisible = type == MenuOptionType.ManualNumberInput;
            ModMenuTimerFieldsPanel.IsVisible = type == MenuOptionType.Timer;
            ModMenuCustomFunctionFieldsPanel.IsVisible = type == MenuOptionType.CustomFunctionCall;
        }

        private void ModMenuOptionTypeComboBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;
            if (ModMenuOptionTypeComboBox.SelectedItem is MenuOptionType type)
                UpdateModMenuTypeFieldVisibility(type);
        }

        private void ModMenuAddOptionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null || modMenuCurrentMenuId == null)
                return;

            MenuOption option = ModMenuProjectEditor.AddOption(modMenuCurrentProject, modMenuCurrentMenuId, new MenuOption { Label = "New option", Type = MenuOptionType.Button });
            RefreshModMenuOptionsList();
            ModMenuOptionsListBox.SelectedIndex = CurrentModMenu()!.Options.IndexOf(option);
            Log("Mod Menu Creator: added option.");
        }

        private void ModMenuDuplicateOptionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            MenuOption? option = SelectedModMenuOption();
            if (option == null || modMenuCurrentProject == null || modMenuCurrentMenuId == null)
                return;

            MenuOption clone = ModMenuProjectEditor.DuplicateOption(modMenuCurrentProject, modMenuCurrentMenuId, option.Id);
            RefreshModMenuOptionsList();
            ModMenuOptionsListBox.SelectedIndex = CurrentModMenu()!.Options.IndexOf(clone);
        }

        private async void ModMenuDeleteOptionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            MenuOption? option = SelectedModMenuOption();
            if (option == null || modMenuCurrentProject == null || modMenuCurrentMenuId == null)
                return;

            string message = option.Type == MenuOptionType.Submenu
                ? $"Delete option '{option.Label}'? Its submenu and everything inside it will also be deleted."
                : $"Delete option '{option.Label}'?";
            bool confirmed = await Dialogs.ConfirmAsync(this, "Delete option", message);
            if (!confirmed)
                return;

            ModMenuProjectEditor.RemoveOption(modMenuCurrentProject, modMenuCurrentMenuId, option.Id);
            RefreshModMenuOptionsList();
            RefreshModMenuMenuCombo(modMenuCurrentMenuId);
            Log("Mod Menu Creator: deleted option.");
        }

        private void ModMenuMoveOptionUpButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => MoveModMenuOption(-1);

        private void ModMenuMoveOptionDownButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => MoveModMenuOption(1);

        private void MoveModMenuOption(int delta)
        {
            MenuOption? option = SelectedModMenuOption();
            if (option == null || modMenuCurrentProject == null || modMenuCurrentMenuId == null)
                return;

            int newIndex = ModMenuOptionsListBox.SelectedIndex + delta;
            if (!ModMenuProjectEditor.ReorderOption(modMenuCurrentProject, modMenuCurrentMenuId, option.Id, newIndex))
                return;

            RefreshModMenuOptionsList();
            ModMenuOptionsListBox.SelectedIndex = newIndex;
        }

        private void ModMenuOpenSubmenuButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            MenuOption? option = SelectedModMenuOption();
            if (option?.Type != MenuOptionType.Submenu || option.SubmenuId == null)
                return;

            RefreshModMenuMenuCombo(option.SubmenuId);
        }

        private void ModMenuApplyOptionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            MenuOption? option = SelectedModMenuOption();
            if (option == null || modMenuCurrentProject == null)
                return;

            option.Label = ModMenuOptionLabelBox.Text ?? string.Empty;
            option.Description = ModMenuOptionDescriptionBox.Text ?? string.Empty;
            option.Enabled = ModMenuOptionEnabledCheck.IsChecked ?? true;

            if (ModMenuOptionTypeComboBox.SelectedItem is MenuOptionType type)
            {
                if (type == MenuOptionType.Submenu && option.Type != MenuOptionType.Submenu)
                    Log("Mod Menu Creator: to create a submenu use 'Add submenu', not the type dropdown - type unchanged.");
                else
                    option.Type = type;
            }

            option.DefaultBool = ModMenuToggleDefaultCheck.IsChecked ?? false;
            option.MinInt = (int)(ModMenuIntMinBox.Value ?? 0);
            option.MaxInt = (int)(ModMenuIntMaxBox.Value ?? 100);
            option.DefaultInt = (int)(ModMenuIntDefaultBox.Value ?? 0);
            option.MinFloat = (float)(ModMenuFloatMinBox.Value ?? 0);
            option.MaxFloat = (float)(ModMenuFloatMaxBox.Value ?? 1);
            option.DefaultFloat = (float)(ModMenuFloatDefaultBox.Value ?? 0);
            option.ListItems = (ModMenuListItemsBox.Text ?? string.Empty)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
            option.DefaultListIndex = (int)(ModMenuListDefaultIndexBox.Value ?? 0);
            option.ConfirmPrompt = ModMenuConfirmPromptBox.Text ?? string.Empty;
            option.MinFloat = option.Type == MenuOptionType.ManualNumberInput ? (float)(ModMenuManualMinBox.Value ?? 0) : option.MinFloat;
            option.MaxFloat = option.Type == MenuOptionType.ManualNumberInput ? (float)(ModMenuManualMaxBox.Value ?? 1) : option.MaxFloat;
            option.DefaultFloat = option.Type == MenuOptionType.ManualNumberInput ? (float)(ModMenuManualDefaultBox.Value ?? 0) : option.DefaultFloat;
            option.TimerSeconds = (double)(ModMenuTimerSecondsBox.Value ?? 1);
            option.Prefix = ModMenuOptionPrefixBox.Text ?? string.Empty;
            option.Suffix = ModMenuOptionSuffixBox.Text ?? string.Empty;
            option.DecimalPlaces = (int)(ModMenuOptionDecimalPlacesBox.Value ?? 0);
            option.AllowManualEntry = ModMenuOptionAllowManualEntryCheck.IsChecked ?? true;
            option.AllowControllerAdjustment = ModMenuOptionAllowControllerAdjustCheck.IsChecked ?? true;
            option.Persistent = ModMenuOptionPersistentCheck.IsChecked ?? true;
            option.ResetOnExit = ModMenuOptionResetOnExitCheck.IsChecked ?? false;

            option.BoundFeatureActionId = (ModMenuOptionFeatureBindingCombo.SelectedItem as ModMenuFeatureComboItem)?.Id;
            option.BoundActionScriptId = option.BoundFeatureActionId != null
                ? null
                : (ModMenuOptionActionScriptBindingCombo.SelectedItem as ModMenuScriptComboItem)?.Id;
            option.BoundCustomFunctionId = (ModMenuOptionCustomFunctionCombo.SelectedItem as ModMenuFunctionComboItem)?.Id;

            ModMenuProjectEditor.Touch(modMenuCurrentProject);

            int selectedIndex = ModMenuOptionsListBox.SelectedIndex;
            RefreshModMenuOptionsList();
            ModMenuOptionsListBox.SelectedIndex = selectedIndex;
            RenderModMenuPreview();
            Log($"Mod Menu Creator: applied changes to option '{option.Label}'.");
        }

        private void RefreshModMenuOptionBindingCombos()
        {
            var featureItems = new List<ModMenuFeatureComboItem> { new() { Id = null, Display = "(none)" } };
            featureItems.AddRange(FeatureLibrary.All.Where(f => f.Status == FeatureStatus.Verified).Select(f => new ModMenuFeatureComboItem { Id = f.Id, Display = f.Label }));
            ModMenuOptionFeatureBindingCombo.ItemsSource = featureItems;

            var scriptItems = new List<ModMenuScriptComboItem> { new() { Id = null, Display = "(none)" } };
            if (modMenuCurrentProject != null)
                scriptItems.AddRange(modMenuCurrentProject.ActionScripts.Select(s => new ModMenuScriptComboItem { Id = s.Id, Display = s.Name }));
            ModMenuOptionActionScriptBindingCombo.ItemsSource = scriptItems;

            var functionItems = new List<ModMenuFunctionComboItem> { new() { Id = null, Display = "(none)" } };
            if (modMenuCurrentProject != null)
                functionItems.AddRange(modMenuCurrentProject.CustomFunctions.Select(f => new ModMenuFunctionComboItem { Id = f.Id, Display = f.Name }));
            ModMenuOptionCustomFunctionCombo.ItemsSource = functionItems;
        }

        // ---- appearance / preview ----

        private void LoadModMenuAppearanceFields()
        {
            if (modMenuCurrentProject == null)
                return;

            MenuAppearance a = modMenuCurrentProject.Appearance;
            ModMenuAppearanceTitleBox.Text = a.Title;
            ModMenuAppearanceSubtitleBox.Text = a.Subtitle;
            ModMenuAppearanceHeaderBox.Text = a.HeaderText;
            ModMenuAppearanceFooterBox.Text = a.FooterText;
            ModMenuAppearanceBackgroundColorBox.Text = a.BackgroundColorHex;
            ModMenuAppearanceTextColorBox.Text = a.TextColorHex;
            ModMenuAppearanceHighlightColorBox.Text = a.HighlightColorHex;
            ModMenuAppearanceSelectedTextColorBox.Text = a.SelectedTextColorHex;
            ModMenuAppearancePositionXBox.Value = (decimal)a.PositionX;
            ModMenuAppearancePositionYBox.Value = (decimal)a.PositionY;
            ModMenuAppearanceWidthBox.Value = (decimal)a.Width;
            ModMenuAppearanceFontSizeBox.Value = (decimal)a.FontSize;
            ModMenuAppearanceFontFamilyBox.Text = a.FontFamily;
            ModMenuAppearanceAlignmentCombo.SelectedIndex = a.TextAlignment switch { "Center" => 1, "Right" => 2, _ => 0 };
            ModMenuAppearanceSpacingBox.Value = (decimal)a.OptionSpacing;
            ModMenuAppearanceVisibleCountBox.Value = a.VisibleOptionCount;
            ModMenuAppearanceScrollingCheck.IsChecked = a.ScrollingEnabled;

            RenderModMenuPreview();
        }

        private void ModMenuApplyAppearanceButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
                return;

            MenuAppearance a = modMenuCurrentProject.Appearance;
            a.Title = ModMenuAppearanceTitleBox.Text ?? string.Empty;
            a.Subtitle = ModMenuAppearanceSubtitleBox.Text ?? string.Empty;
            a.HeaderText = ModMenuAppearanceHeaderBox.Text ?? string.Empty;
            a.FooterText = ModMenuAppearanceFooterBox.Text ?? string.Empty;
            a.BackgroundColorHex = ModMenuAppearanceBackgroundColorBox.Text ?? a.BackgroundColorHex;
            a.TextColorHex = ModMenuAppearanceTextColorBox.Text ?? a.TextColorHex;
            a.HighlightColorHex = ModMenuAppearanceHighlightColorBox.Text ?? a.HighlightColorHex;
            a.SelectedTextColorHex = ModMenuAppearanceSelectedTextColorBox.Text ?? a.SelectedTextColorHex;
            a.PositionX = (double)(ModMenuAppearancePositionXBox.Value ?? 0);
            a.PositionY = (double)(ModMenuAppearancePositionYBox.Value ?? 0);
            a.Width = (double)(ModMenuAppearanceWidthBox.Value ?? 420);
            a.FontSize = (double)(ModMenuAppearanceFontSizeBox.Value ?? 14);
            a.FontFamily = ModMenuAppearanceFontFamilyBox.Text ?? "Default";
            a.TextAlignment = ModMenuAppearanceAlignmentCombo.SelectedIndex switch { 1 => "Center", 2 => "Right", _ => "Left" };
            a.OptionSpacing = (double)(ModMenuAppearanceSpacingBox.Value ?? 4);
            a.VisibleOptionCount = (int)(ModMenuAppearanceVisibleCountBox.Value ?? 10);
            a.ScrollingEnabled = ModMenuAppearanceScrollingCheck.IsChecked ?? true;

            ModMenuProjectEditor.Touch(modMenuCurrentProject);
            RenderModMenuPreview();
            Log("Mod Menu Creator: applied appearance changes.");
        }

        private void RenderModMenuPreview()
        {
            ModMenuPreviewPanel.Children.Clear();
            if (modMenuCurrentProject == null)
                return;

            MenuAppearance a = modMenuCurrentProject.Appearance;
            IBrush background = ParseModMenuColor(a.BackgroundColorHex, Brushes.Black);
            IBrush text = ParseModMenuColor(a.TextColorHex, Brushes.White);
            IBrush highlight = ParseModMenuColor(a.HighlightColorHex, Brushes.Crimson);
            IBrush selectedText = ParseModMenuColor(a.SelectedTextColorHex, Brushes.White);

            ModMenuPreviewBorder.Background = background;
            ModMenuPreviewBorder.Width = Math.Max(100, a.Width);

            TextAlignment align = a.TextAlignment switch { "Center" => TextAlignment.Center, "Right" => TextAlignment.Right, _ => TextAlignment.Left };

            ModMenuPreviewPanel.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(a.Title) ? "(untitled menu)" : a.Title,
                FontWeight = FontWeight.Bold,
                FontSize = a.FontSize + 4,
                Foreground = text,
                TextAlignment = align,
            });
            if (!string.IsNullOrEmpty(a.Subtitle))
                ModMenuPreviewPanel.Children.Add(new TextBlock { Text = a.Subtitle, FontSize = Math.Max(1, a.FontSize - 1), Foreground = text, Opacity = 0.7, TextAlignment = align });
            if (!string.IsNullOrEmpty(a.HeaderText))
                ModMenuPreviewPanel.Children.Add(new TextBlock { Text = a.HeaderText, FontSize = a.FontSize, Foreground = text, TextAlignment = align, Margin = new Avalonia.Thickness(0, 6, 0, 0) });

            MenuDefinition? menu = CurrentModMenu();
            if (menu != null)
            {
                if (menu.Options.Count == 0)
                {
                    ModMenuPreviewPanel.Children.Add(new TextBlock { Text = "(this menu has no options yet)", Foreground = text, Opacity = 0.5, FontStyle = FontStyle.Italic, Margin = new Avalonia.Thickness(0, 6, 0, 0) });
                }
                else
                {
                    int shown = 0;
                    int maxVisible = Math.Max(1, a.VisibleOptionCount);
                    foreach (MenuOption option in menu.Options)
                    {
                        if (shown >= maxVisible)
                            break;
                        bool isFirst = shown == 0;
                        ModMenuPreviewPanel.Children.Add(new Border
                        {
                            Background = isFirst ? highlight : Brushes.Transparent,
                            Padding = new Avalonia.Thickness(6, Math.Max(0, a.OptionSpacing / 2)),
                            Margin = new Avalonia.Thickness(0, Math.Max(0, a.OptionSpacing / 2), 0, 0),
                            Child = new TextBlock
                            {
                                Text = option.Label.Length == 0 ? "(no label)" : option.Label,
                                Foreground = isFirst ? selectedText : text,
                                FontSize = a.FontSize,
                                TextAlignment = align,
                                Opacity = option.Enabled ? 1.0 : 0.5,
                            },
                        });
                        shown++;
                    }
                }
            }

            if (!string.IsNullOrEmpty(a.FooterText))
                ModMenuPreviewPanel.Children.Add(new TextBlock { Text = a.FooterText, FontSize = Math.Max(1, a.FontSize - 2), Foreground = text, Opacity = 0.6, TextAlignment = align, Margin = new Avalonia.Thickness(0, 6, 0, 0) });
        }

        // ---- feature library ----

        private void RefreshModMenuFeatureList()
        {
            string? categoryFilter = ModMenuFeatureCategoryFilterCombo.SelectedItem as string;
            modMenuFeatureListItems = FeatureLibrary.All
                .Where(f => categoryFilter == null || categoryFilter == "All" || f.Category.ToString() == categoryFilter)
                .ToList();
            ModMenuFeatureListBox.ItemsSource = modMenuFeatureListItems
                .Select(f => $"[{f.Status}] {f.Label}")
                .ToList();
        }

        private void ModMenuFeatureCategoryFilterCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;
            RefreshModMenuFeatureList();
        }

        private void ModMenuFeatureListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            FeatureActionDefinition? feature = GetSelectedModMenuFeature();
            if (feature == null)
            {
                ModMenuFeatureDetailsBox.Text = "Select a feature above.";
                ModMenuBindFeatureToOptionButton.IsEnabled = false;
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine($"Label: {feature.Label}");
            sb.AppendLine($"Category: {feature.Category}");
            sb.AppendLine($"Status: {feature.Status}");
            sb.AppendLine();
            sb.AppendLine(feature.Description);
            if (feature.Status == FeatureStatus.Verified)
            {
                sb.AppendLine();
                sb.AppendLine("Backend: " + feature.BackendReference);
                if (feature.ParameterNames.Count > 0)
                    sb.AppendLine("Parameters: " + string.Join(", ", feature.ParameterNames));
            }
            ModMenuFeatureDetailsBox.Text = sb.ToString();

            ModMenuBindFeatureToOptionButton.IsEnabled = feature.Status == FeatureStatus.Verified && SelectedModMenuOption() != null;
        }

        private void ModMenuBindFeatureToOptionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            MenuOption? option = SelectedModMenuOption();
            FeatureActionDefinition? feature = GetSelectedModMenuFeature();
            if (option == null || feature == null || modMenuCurrentProject == null)
                return;

            option.BoundFeatureActionId = feature.Id;
            option.BoundActionScriptId = null;
            ModMenuProjectEditor.Touch(modMenuCurrentProject);
            Log($"Mod Menu Creator: bound '{feature.Label}' to option '{option.Label}'.");

            int selectedIndex = ModMenuOptionsListBox.SelectedIndex;
            RefreshModMenuOptionsList();
            ModMenuOptionsListBox.SelectedIndex = selectedIndex;
        }

        // ---- action scripts ----

        private void RefreshModMenuActionScriptList()
        {
            ModMenuActionScriptListBox.ItemsSource = modMenuCurrentProject?.ActionScripts
                .Select(s => $"{s.Name} ({s.Steps.Count} step(s))")
                .ToList() ?? new List<string>();
        }

        private void ModMenuNewScriptButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
                return;

            string name = (ModMenuNewScriptNameBox.Text ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                Log("Mod Menu Creator: enter a script name first.");
                return;
            }

            modMenuCurrentProject.ActionScripts.Add(new ActionScript { Name = name });
            ModMenuProjectEditor.Touch(modMenuCurrentProject);
            ModMenuNewScriptNameBox.Text = string.Empty;
            RefreshModMenuActionScriptList();
            RefreshModMenuOptionBindingCombos();
            ModMenuActionScriptListBox.SelectedIndex = modMenuCurrentProject.ActionScripts.Count - 1;
            Log($"Mod Menu Creator: created action script '{name}'.");
        }

        private void ModMenuActionScriptListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            ActionScript? script = SelectedModMenuScript();
            ModMenuDeleteScriptButton.IsEnabled = script != null;
            ModMenuBindScriptToOptionButton.IsEnabled = script != null && SelectedModMenuOption() != null;
            RefreshModMenuScriptStepsList();
            ModMenuScriptValidationResultsBox.Text = "Not validated yet.";
        }

        private async void ModMenuDeleteScriptButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ActionScript? script = SelectedModMenuScript();
            if (script == null || modMenuCurrentProject == null)
                return;

            bool confirmed = await Dialogs.ConfirmAsync(this, "Delete script", $"Delete action script '{script.Name}'?");
            if (!confirmed)
                return;

            modMenuCurrentProject.ActionScripts.Remove(script);
            ModMenuProjectEditor.Touch(modMenuCurrentProject);
            RefreshModMenuActionScriptList();
            RefreshModMenuOptionBindingCombos();
            Log($"Mod Menu Creator: deleted script '{script.Name}'.");
        }

        private void RefreshModMenuScriptStepsList()
        {
            ActionScript? script = SelectedModMenuScript();
            ModMenuScriptStepsListBox.ItemsSource = script?.Steps
                .Select((s, i) =>
                {
                    FeatureActionDefinition? f = FeatureLibrary.Find(s.FeatureActionId);
                    string paramsText = s.Parameters.Count > 0 ? " (" + string.Join(", ", s.Parameters.Select(kv => $"{kv.Key}={kv.Value}")) + ")" : string.Empty;
                    string commentText = string.IsNullOrEmpty(s.Comment) ? string.Empty : $" // {s.Comment}";
                    return $"{i + 1}. {f?.Label ?? s.FeatureActionId}{paramsText}{commentText}";
                })
                .ToList() ?? new List<string>();
        }

        private void ModMenuScriptStepsListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            ActionScript? script = SelectedModMenuScript();
            int index = ModMenuScriptStepsListBox.SelectedIndex;
            bool hasSelection = script != null && index >= 0 && index < script.Steps.Count;

            ModMenuMoveStepUpButton.IsEnabled = hasSelection && index > 0;
            ModMenuMoveStepDownButton.IsEnabled = hasSelection && index < (script?.Steps.Count ?? 0) - 1;
            ModMenuDeleteStepButton.IsEnabled = hasSelection;
            ModMenuUpdateStepButton.IsEnabled = hasSelection;

            if (!hasSelection)
                return;

            ActionScriptStep step = script!.Steps[index];
            var comboItems = ModMenuStepFeatureCombo.ItemsSource as List<ModMenuFeatureComboItem>;
            ModMenuStepFeatureCombo.SelectedItem = comboItems?.FirstOrDefault(i => i.Id == step.FeatureActionId);
            ModMenuStepParametersBox.Text = string.Join('\n', step.Parameters.Select(kv => $"{kv.Key}={kv.Value}"));
            ModMenuStepCommentBox.Text = step.Comment;
        }

        private void ModMenuAddStepButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ActionScript? script = SelectedModMenuScript();
            if (script == null || modMenuCurrentProject == null)
            {
                Log("Mod Menu Creator: select a script first.");
                return;
            }

            if (ModMenuStepFeatureCombo.SelectedItem is not ModMenuFeatureComboItem featureItem || featureItem.Id == null)
            {
                Log("Mod Menu Creator: select a feature action for the step first.");
                return;
            }

            script.Steps.Add(new ActionScriptStep
            {
                FeatureActionId = featureItem.Id,
                Parameters = ParseModMenuParameterLines(ModMenuStepParametersBox.Text),
                Comment = ModMenuStepCommentBox.Text ?? string.Empty,
            });
            ModMenuProjectEditor.Touch(modMenuCurrentProject);

            int scriptIndex = modMenuCurrentProject.ActionScripts.IndexOf(script);
            RefreshModMenuActionScriptList();
            ModMenuActionScriptListBox.SelectedIndex = scriptIndex;
            Log("Mod Menu Creator: added step to script.");
        }

        private void ModMenuUpdateStepButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ActionScript? script = SelectedModMenuScript();
            int index = ModMenuScriptStepsListBox.SelectedIndex;
            if (script == null || index < 0 || index >= script.Steps.Count || modMenuCurrentProject == null)
                return;

            if (ModMenuStepFeatureCombo.SelectedItem is not ModMenuFeatureComboItem featureItem || featureItem.Id == null)
            {
                Log("Mod Menu Creator: select a feature action first.");
                return;
            }

            ActionScriptStep step = script.Steps[index];
            step.FeatureActionId = featureItem.Id;
            step.Parameters = ParseModMenuParameterLines(ModMenuStepParametersBox.Text);
            step.Comment = ModMenuStepCommentBox.Text ?? string.Empty;
            ModMenuProjectEditor.Touch(modMenuCurrentProject);

            RefreshModMenuScriptStepsList();
            ModMenuScriptStepsListBox.SelectedIndex = index;
            Log("Mod Menu Creator: updated step.");
        }

        private void ModMenuDeleteStepButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ActionScript? script = SelectedModMenuScript();
            int index = ModMenuScriptStepsListBox.SelectedIndex;
            if (script == null || index < 0 || index >= script.Steps.Count || modMenuCurrentProject == null)
                return;

            script.Steps.RemoveAt(index);
            ModMenuProjectEditor.Touch(modMenuCurrentProject);

            int scriptIndex = modMenuCurrentProject.ActionScripts.IndexOf(script);
            RefreshModMenuActionScriptList();
            ModMenuActionScriptListBox.SelectedIndex = scriptIndex;
        }

        private void ModMenuMoveStepUpButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => MoveModMenuStep(-1);

        private void ModMenuMoveStepDownButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => MoveModMenuStep(1);

        private void MoveModMenuStep(int delta)
        {
            ActionScript? script = SelectedModMenuScript();
            int index = ModMenuScriptStepsListBox.SelectedIndex;
            int newIndex = index + delta;
            if (script == null || index < 0 || index >= script.Steps.Count || newIndex < 0 || newIndex >= script.Steps.Count || modMenuCurrentProject == null)
                return;

            (script.Steps[index], script.Steps[newIndex]) = (script.Steps[newIndex], script.Steps[index]);
            ModMenuProjectEditor.Touch(modMenuCurrentProject);
            RefreshModMenuScriptStepsList();
            ModMenuScriptStepsListBox.SelectedIndex = newIndex;
        }

        private void ModMenuValidateScriptButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ActionScript? script = SelectedModMenuScript();
            if (script == null)
            {
                ModMenuScriptValidationResultsBox.Text = "Select a script first.";
                return;
            }

            List<string> issues = ActionScriptValidator.Validate(script);
            ModMenuScriptValidationResultsBox.Text = issues.Count == 0 ? "No issues found." : string.Join('\n', issues);
        }

        private void ModMenuBindScriptToOptionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            MenuOption? option = SelectedModMenuOption();
            ActionScript? script = SelectedModMenuScript();
            if (option == null || script == null || modMenuCurrentProject == null)
                return;

            option.BoundActionScriptId = script.Id;
            option.BoundFeatureActionId = null;
            ModMenuProjectEditor.Touch(modMenuCurrentProject);
            Log($"Mod Menu Creator: bound script '{script.Name}' to option '{option.Label}'.");

            int selectedIndex = ModMenuOptionsListBox.SelectedIndex;
            RefreshModMenuOptionsList();
            ModMenuOptionsListBox.SelectedIndex = selectedIndex;
        }

        // ---- custom functions (Feature Builder) ----

        private CustomFunctionDefinition? SelectedModMenuFunction()
            => modMenuCurrentProject != null && ModMenuFunctionListBox.SelectedIndex >= 0 && ModMenuFunctionListBox.SelectedIndex < modMenuCurrentProject.CustomFunctions.Count
                ? modMenuCurrentProject.CustomFunctions[ModMenuFunctionListBox.SelectedIndex]
                : null;

        private void RefreshModMenuFunctionList()
        {
            ModMenuFunctionListBox.ItemsSource = modMenuCurrentProject?.CustomFunctions
                .Select(f => f.BackendFeatureId != null ? $"{f.Name} (connected)" : $"{f.Name} (placeholder)")
                .ToList() ?? new List<string>();
        }

        private void ModMenuNewFunctionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
                return;

            string name = (ModMenuNewFunctionNameBox.Text ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                Log("Mod Menu Creator: enter a function name first.");
                return;
            }

            CustomFunctionDefinition function = ModMenuProjectEditor.AddCustomFunction(modMenuCurrentProject, name);
            ModMenuNewFunctionNameBox.Text = string.Empty;
            RefreshModMenuFunctionList();
            RefreshModMenuOptionBindingCombos();
            ModMenuFunctionListBox.SelectedIndex = modMenuCurrentProject.CustomFunctions.IndexOf(function);
            Log($"Mod Menu Creator: created function '{name}'.");
        }

        private void ModMenuDuplicateFunctionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CustomFunctionDefinition? function = SelectedModMenuFunction();
            if (function == null || modMenuCurrentProject == null)
                return;

            CustomFunctionDefinition clone = ModMenuProjectEditor.DuplicateCustomFunction(modMenuCurrentProject, function.Id);
            RefreshModMenuFunctionList();
            RefreshModMenuOptionBindingCombos();
            ModMenuFunctionListBox.SelectedIndex = modMenuCurrentProject.CustomFunctions.IndexOf(clone);
        }

        private void ModMenuDeleteFunctionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CustomFunctionDefinition? function = SelectedModMenuFunction();
            if (function == null || modMenuCurrentProject == null)
                return;

            ModMenuProjectEditor.RemoveCustomFunction(modMenuCurrentProject, function.Id);
            RefreshModMenuFunctionList();
            RefreshModMenuOptionBindingCombos();
            Log("Mod Menu Creator: deleted function.");
        }

        private void ModMenuFunctionListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;

            CustomFunctionDefinition? function = SelectedModMenuFunction();
            bool hasSelection = function != null;
            ModMenuDuplicateFunctionButton.IsEnabled = hasSelection;
            ModMenuDeleteFunctionButton.IsEnabled = hasSelection;
            ModMenuFunctionEditorPanel.IsVisible = hasSelection;
            ModMenuNoFunctionLabel.IsVisible = !hasSelection;

            var backendItems = new List<ModMenuFeatureComboItem> { new() { Id = null, Display = "(none - placeholder)" } };
            backendItems.AddRange(FeatureLibrary.All.Where(f => f.Status == FeatureStatus.Verified).Select(f => new ModMenuFeatureComboItem { Id = f.Id, Display = f.Label }));
            ModMenuFunctionBackendCombo.ItemsSource = backendItems;

            if (function == null)
                return;

            ModMenuFunctionNameBox.Text = function.Name;
            ModMenuFunctionDescriptionBox.Text = function.Description;
            ModMenuFunctionParametersBox.Text = string.Join('\n', function.Parameters.Select(p => $"{p.Name}:{p.Type}={p.DefaultValue}"));
            ModMenuFunctionReturnTypeBox.Text = function.ReturnType;
            ModMenuFunctionDocumentationBox.Text = function.Documentation;
            ModMenuFunctionBackendCombo.SelectedItem = backendItems.FirstOrDefault(i => i.Id == function.BackendFeatureId) ?? backendItems[0];
        }

        private static List<FunctionParameterDefinition> ParseModMenuFunctionParameterLines(string? text)
        {
            var result = new List<FunctionParameterDefinition>();
            if (string.IsNullOrWhiteSpace(text))
                return result;

            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0)
                    continue;

                string name = line;
                string type = "string";
                string defaultValue = string.Empty;

                int eq = line.IndexOf('=');
                if (eq >= 0)
                {
                    defaultValue = line[(eq + 1)..].Trim();
                    name = line[..eq].Trim();
                }
                int colon = name.IndexOf(':');
                if (colon >= 0)
                {
                    type = name[(colon + 1)..].Trim();
                    name = name[..colon].Trim();
                }

                if (name.Length > 0)
                    result.Add(new FunctionParameterDefinition { Name = name, Type = type, DefaultValue = defaultValue });
            }
            return result;
        }

        private void ModMenuApplyFunctionButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CustomFunctionDefinition? function = SelectedModMenuFunction();
            if (function == null || modMenuCurrentProject == null)
                return;

            function.Name = ModMenuFunctionNameBox.Text ?? function.Name;
            function.Description = ModMenuFunctionDescriptionBox.Text ?? string.Empty;
            function.Parameters = ParseModMenuFunctionParameterLines(ModMenuFunctionParametersBox.Text);
            function.ReturnType = ModMenuFunctionReturnTypeBox.Text ?? "void";
            function.Documentation = ModMenuFunctionDocumentationBox.Text ?? string.Empty;
            function.BackendFeatureId = (ModMenuFunctionBackendCombo.SelectedItem as ModMenuFeatureComboItem)?.Id;

            ModMenuProjectEditor.Touch(modMenuCurrentProject);
            int selectedIndex = ModMenuFunctionListBox.SelectedIndex;
            RefreshModMenuFunctionList();
            RefreshModMenuOptionBindingCombos();
            ModMenuFunctionListBox.SelectedIndex = selectedIndex;
            Log($"Mod Menu Creator: applied changes to function '{function.Name}'.");
        }

        // ---- controller mapping (project documentation only - no live input binding) ----

        private void LoadModMenuControllerFields()
        {
            if (modMenuCurrentProject == null)
                return;

            ControllerMapping c = modMenuCurrentProject.Controller;
            ModMenuCtrlOpenBox.Text = c.OpenMenu;
            ModMenuCtrlCloseBox.Text = c.CloseMenu;
            ModMenuCtrlUpBox.Text = c.NavigateUp;
            ModMenuCtrlDownBox.Text = c.NavigateDown;
            ModMenuCtrlLeftBox.Text = c.NavigateLeft;
            ModMenuCtrlRightBox.Text = c.NavigateRight;
            ModMenuCtrlSelectBox.Text = c.Select;
            ModMenuCtrlBackBox.Text = c.Back;
            ModMenuCtrlPrevPageBox.Text = c.PreviousPage;
            ModMenuCtrlNextPageBox.Text = c.NextPage;
            ModMenuCtrlIncreaseBox.Text = c.IncreaseValue;
            ModMenuCtrlDecreaseBox.Text = c.DecreaseValue;
        }

        private void ModMenuApplyControllerButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
                return;

            ControllerMapping c = modMenuCurrentProject.Controller;
            c.OpenMenu = ModMenuCtrlOpenBox.Text ?? "Not set";
            c.CloseMenu = ModMenuCtrlCloseBox.Text ?? "Not set";
            c.NavigateUp = ModMenuCtrlUpBox.Text ?? "Not set";
            c.NavigateDown = ModMenuCtrlDownBox.Text ?? "Not set";
            c.NavigateLeft = ModMenuCtrlLeftBox.Text ?? "Not set";
            c.NavigateRight = ModMenuCtrlRightBox.Text ?? "Not set";
            c.Select = ModMenuCtrlSelectBox.Text ?? "Not set";
            c.Back = ModMenuCtrlBackBox.Text ?? "Not set";
            c.PreviousPage = ModMenuCtrlPrevPageBox.Text ?? "Not set";
            c.NextPage = ModMenuCtrlNextPageBox.Text ?? "Not set";
            c.IncreaseValue = ModMenuCtrlIncreaseBox.Text ?? "Not set";
            c.DecreaseValue = ModMenuCtrlDecreaseBox.Text ?? "Not set";

            ModMenuProjectEditor.Touch(modMenuCurrentProject);
            Log("Mod Menu Creator: applied controller mapping (documentation only - not a live input binding).");
        }

        // ---- themes ----

        private void RefreshModMenuThemeLists()
        {
            ModMenuPresetThemeListBox.ItemsSource = ThemePresets.Defaults.Select(t => t.Name).ToList();
            ModMenuSavedThemeListBox.ItemsSource = modMenuCurrentProject?.SavedThemes.Select(t => t.Name).ToList() ?? new List<string>();
        }

        private void ModMenuPresetThemeListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;
            ModMenuApplyPresetThemeButton.IsEnabled = ModMenuPresetThemeListBox.SelectedIndex >= 0 && modMenuCurrentProject != null;
        }

        private void ModMenuApplyPresetThemeButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int index = ModMenuPresetThemeListBox.SelectedIndex;
            if (modMenuCurrentProject == null || index < 0 || index >= ThemePresets.Defaults.Count)
                return;

            MenuTheme theme = ThemePresets.Defaults[index];
            ModMenuProjectEditor.ApplyTheme(modMenuCurrentProject, theme);
            LoadModMenuAppearanceFields();
            Log($"Mod Menu Creator: applied preset theme '{theme.Name}'.");
        }

        private void ModMenuSavedThemeListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!windowInitialized)
                return;
            ModMenuApplySavedThemeButton.IsEnabled = ModMenuSavedThemeListBox.SelectedIndex >= 0 && modMenuCurrentProject != null;
        }

        private void ModMenuApplySavedThemeButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            int index = ModMenuSavedThemeListBox.SelectedIndex;
            if (modMenuCurrentProject == null || index < 0 || index >= modMenuCurrentProject.SavedThemes.Count)
                return;

            MenuTheme theme = modMenuCurrentProject.SavedThemes[index];
            ModMenuProjectEditor.ApplyTheme(modMenuCurrentProject, theme);
            LoadModMenuAppearanceFields();
            Log($"Mod Menu Creator: applied saved theme '{theme.Name}'.");
        }

        private void ModMenuSaveThemeButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
                return;

            string name = (ModMenuNewThemeNameBox.Text ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                Log("Mod Menu Creator: enter a theme name first.");
                return;
            }

            ModMenuProjectEditor.SaveAppearanceAsTheme(modMenuCurrentProject, name);
            ModMenuNewThemeNameBox.Text = string.Empty;
            RefreshModMenuThemeLists();
            Log($"Mod Menu Creator: saved current appearance as theme '{name}'.");
        }

        // ---- build & validate ----

        private void ModMenuValidateProjectButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
            {
                ModMenuValidationResultsBox.Text = "Select or create a project first.";
                return;
            }

            modMenuLastValidationIssues = ModMenuProjectValidator.Validate(modMenuCurrentProject);
            ModMenuValidationResultsBox.Text = modMenuLastValidationIssues.Count == 0
                ? "No issues found."
                : string.Join('\n', modMenuLastValidationIssues.Select(i => i.ToString()));
        }

        private async void ModMenuBuildButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null)
            {
                Log("Mod Menu Creator: select or create a project first.");
                return;
            }

            IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Choose where to build the project package",
                AllowMultiple = false,
            });
            if (folders.Count == 0 || folders[0].TryGetLocalPath() is not string outputDir)
                return;

            (bool success, List<ProjectValidationIssue> issues) = ModMenuPackager.Build(modMenuCurrentProject, outputDir);
            ModMenuValidationResultsBox.Text = issues.Count == 0 ? "No issues found." : string.Join('\n', issues.Select(i => i.ToString()));

            modMenuProjectStore.BuildHistoryFor(modMenuCurrentProject.Name).Append(new BuildHistoryEntry
            {
                Success = success,
                ErrorCount = issues.Count(i => i.Severity == "Error"),
                WarningCount = issues.Count(i => i.Severity == "Warning"),
            });
            RefreshModMenuBuildHistoryList();

            Log(success
                ? $"Mod Menu Creator: built project package to '{outputDir}' (not a PS4-executable file - see README.txt in that folder)."
                : "Mod Menu Creator: build failed validation - see the results box.");
        }

        private void RefreshModMenuBuildHistoryList()
        {
            if (modMenuCurrentProject == null)
            {
                ModMenuBuildHistoryListBox.ItemsSource = new List<string>();
                return;
            }

            List<BuildHistoryEntry> entries = modMenuProjectStore.BuildHistoryFor(modMenuCurrentProject.Name).LoadAll();
            entries.Reverse();
            ModMenuBuildHistoryListBox.ItemsSource = entries.Select(e => e.ToString()).ToList();
        }

        // ---- Vehicle Studio (local notes only - see VehicleNoteStore) ----------

        private string? SelectedVehicleNoteName() => VehicleNoteListBox.SelectedItem as string;

        private void RefreshVehicleNoteList()
        {
            string? selected = SelectedVehicleNoteName();
            VehicleNoteListBox.ItemsSource = vehicleNoteStore.ListNoteNames();
            if (selected != null)
                VehicleNoteListBox.SelectedItem = selected;
        }

        private void LoadVehicleNoteIntoFields(VehicleNote note)
        {
            VehicleNameBox.Text = note.Name;
            VehicleModelBox.Text = note.Model;
            VehiclePrimaryColorBox.Text = note.PrimaryColor;
            VehicleSecondaryColorBox.Text = note.SecondaryColor;
            VehicleNotesBox.Text = note.Notes;
        }

        private void VehicleNoteListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            string? name = SelectedVehicleNoteName();
            bool hasSelection = name != null;
            SaveVehicleNoteButton.IsEnabled = hasSelection;
            DuplicateVehicleNoteButton.IsEnabled = hasSelection;
            DeleteVehicleNoteButton.IsEnabled = hasSelection;

            if (name != null)
                LoadVehicleNoteIntoFields(vehicleNoteStore.Load(name));
        }

        private void NewVehicleNoteButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            VehicleNoteListBox.SelectedItem = null;
            LoadVehicleNoteIntoFields(new VehicleNote());
            VehicleNameBox.Focus();
        }

        private void SaveVehicleNoteButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(VehicleNameBox.Text))
            {
                Log("Vehicle note needs a name before it can be saved.");
                return;
            }

            VehicleNote note = new VehicleNote
            {
                Name = VehicleNameBox.Text.Trim(),
                Model = VehicleModelBox.Text ?? string.Empty,
                PrimaryColor = VehiclePrimaryColorBox.Text ?? string.Empty,
                SecondaryColor = VehicleSecondaryColorBox.Text ?? string.Empty,
                Notes = VehicleNotesBox.Text ?? string.Empty,
            };
            vehicleNoteStore.Save(note);
            RefreshVehicleNoteList();
            VehicleNoteListBox.SelectedItem = note.Name;
            Log($"Vehicle note '{note.Name}' saved (local only).");
        }

        private void DuplicateVehicleNoteButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? name = SelectedVehicleNoteName();
            if (name == null)
                return;

            string copyName = vehicleNoteStore.Duplicate(name);
            RefreshVehicleNoteList();
            VehicleNoteListBox.SelectedItem = copyName;
            Log($"Vehicle note duplicated as '{copyName}'.");
        }

        private async void DeleteVehicleNoteButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? name = SelectedVehicleNoteName();
            if (name == null)
                return;

            bool confirmed = await Dialogs.ConfirmAsync(this, "Delete vehicle note", $"Delete vehicle note '{name}'?");
            if (!confirmed)
                return;

            vehicleNoteStore.Delete(name);
            RefreshVehicleNoteList();
            LoadVehicleNoteIntoFields(new VehicleNote());
            Log($"Vehicle note '{name}' deleted.");
        }

        // ---- Story Mode Studio (real file-level save management only) ---------
        // No GTA V save content or PS4 save-container encryption is verified for
        // this project, so everything here operates on save files/folders as
        // opaque bytes: detect, back up, restore, compare, hash. See
        // SaveContentInspector for exactly why character/stat/mission editing is
        // not implemented.

        private SaveFileInfo? SelectedStoryModeSave()
        {
            int index = StoryModeSaveListBox.SelectedIndex;
            return index >= 0 && index < storyModeScannedSaves.Count ? storyModeScannedSaves[index] : null;
        }

        private SaveBackupInfo? SelectedStoryModeBackup()
        {
            int index = StoryModeBackupListBox.SelectedIndex;
            return index >= 0 && index < storyModeBackups.Count ? storyModeBackups[index] : null;
        }

        private static string FormatSave(SaveFileInfo save)
        {
            string kind = save.Kind switch
            {
                SaveKind.PcProfileSave => "PC profile save",
                SaveKind.Ps4ContainerExport => "PS4 save export",
                _ => "unrecognized",
            };
            return $"{save.Name}  [{kind}, {FormatSize(save.SizeBytes)}, {save.LastModifiedUtc.ToLocalTime():g}]";
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024 * 1024)
                return $"{bytes / (1024.0 * 1024.0):0.0} MB";
            if (bytes >= 1024)
                return $"{bytes / 1024.0:0.0} KB";
            return $"{bytes} B";
        }

        private async void StoryModeBrowseButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select the folder containing your GTA V saves",
                AllowMultiple = false,
            });

            if (folders.Count > 0 && folders[0].TryGetLocalPath() is string path)
                StoryModeSaveFolderBox.Text = path;
        }

        private void StoryModeScanButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string? folder = StoryModeSaveFolderBox.Text;
            if (string.IsNullOrWhiteSpace(folder))
            {
                StoryModeScanStatusLabel.Text = "Enter or browse to a folder first.";
                return;
            }

            try
            {
                storyModeScannedSaves = SaveFileScanner.Scan(folder);
                StoryModeSaveListBox.ItemsSource = storyModeScannedSaves.Select(FormatSave).ToList();
                StoryModeScanStatusLabel.Text = storyModeScannedSaves.Count == 1
                    ? "1 save found."
                    : $"{storyModeScannedSaves.Count} saves found.";
                Log($"Story Mode: scanned '{folder}' - {storyModeScannedSaves.Count} save(s) found.");
            }
            catch (Exception ex)
            {
                storyModeScannedSaves = new List<SaveFileInfo>();
                StoryModeSaveListBox.ItemsSource = null;
                StoryModeScanStatusLabel.Text = "Error: " + ex.Message;
                Log("Story Mode scan error: " + ex.Message);
            }
        }

        private void StoryModeSaveListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            SaveFileInfo? save = SelectedStoryModeSave();
            StoryModeBackupNowButton.IsEnabled = save != null;
            StoryModeVerifyButton.IsEnabled = save != null;
            StoryModeCompareButton.IsEnabled = save != null && !save.IsDirectory;
            StoryModeValidateButton.IsEnabled = save != null && !save.IsDirectory;

            StoryModeSelectedSaveLabel.Text = save == null
                ? "No save selected."
                : $"{save.Name}\nPath: {save.FullPath}\nKind: {save.Kind}\nSize: {FormatSize(save.SizeBytes)}\nModified: {save.LastModifiedUtc.ToLocalTime():G}";
        }

        private void StoryModeBackupNowButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            SaveFileInfo? save = SelectedStoryModeSave();
            if (save == null)
                return;

            try
            {
                SaveBackupInfo backup = storyModeBackupManager.CreateBackup(save);
                RefreshStoryModeBackupList();
                StoryModeActionResultLabel.Text = $"Backed up '{save.Name}' to:\n{backup.BackupPath}";
                Log($"Story Mode: backed up '{save.Name}'.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Backup failed: " + ex.Message;
                Log("Story Mode backup error: " + ex.Message);
            }
        }

        private void StoryModeVerifyButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            SaveFileInfo? save = SelectedStoryModeSave();
            if (save == null)
                return;

            try
            {
                string hash = save.IsDirectory
                    ? SaveIntegrityChecker.ComputeSha256Hex(save)
                    : SaveIntegrityChecker.ComputeSha256Hex(save.FullPath);
                StoryModeActionResultLabel.Text = $"SHA-256 of '{save.Name}':\n{hash}";
                Log($"Story Mode: verified '{save.Name}' (SHA-256 computed).");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Verify failed: " + ex.Message;
                Log("Story Mode verify error: " + ex.Message);
            }
        }

        private async void StoryModeCompareButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            SaveFileInfo? save = SelectedStoryModeSave();
            if (save == null || save.IsDirectory)
                return;

            IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Compare with file",
                AllowMultiple = false,
            });
            if (files.Count == 0 || files[0].TryGetLocalPath() is not string otherPath)
                return;

            try
            {
                SaveComparisonResult result = SaveComparer.Compare(save.FullPath, otherPath);
                StoryModeActionResultLabel.Text = $"Compare '{save.Name}' vs '{Path.GetFileName(otherPath)}':\n{result.Summary}";
                Log($"Story Mode: compared '{save.Name}' with '{otherPath}' - {(result.Identical ? "identical" : "differs")}.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Compare failed: " + ex.Message;
                Log("Story Mode compare error: " + ex.Message);
            }
        }

        /// <summary>
        /// "Payload Manager": this project has no live-memory payload for Story Mode (the
        /// GoldHEN/ps4debug payload in AriseOutfitRtm.Core.Connection only targets GTA Online
        /// outfits, with its own verified offsets.ini - there is no verified Story Mode memory
        /// address table to add to it). For Story Mode, the save file itself is the "payload":
        /// this runs the real decrypt/parse pipeline one stage at a time and reports exactly
        /// where it stops, never claiming a save works until every stage actually ran.
        /// </summary>
        private void StoryModeValidateButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            SaveFileInfo? save = SelectedStoryModeSave();
            if (save == null || save.IsDirectory)
                return;

            try
            {
                PayloadValidationReport report = SavePayloadValidator.Validate(save.FullPath);
                var lines = report.Steps.Select(s => $"{(s.Passed ? "OK  " : "FAIL")} {s.Name}: {s.Detail}");
                StoryModeActionResultLabel.Text = $"{report.Summary}\n\n" + string.Join("\n", lines);
                Log($"Story Mode: validated '{save.Name}' - loadable={report.IsLoadable}.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Validate failed: " + ex.Message;
                Log("Story Mode validate error: " + ex.Message);
            }
        }

        private void RefreshStoryModeBackupList()
        {
            storyModeBackups = storyModeBackupManager.ListBackups();
            StoryModeBackupListBox.ItemsSource = storyModeBackups
                .Select(b => $"{b.OriginalName}  [{b.CreatedUtc.ToLocalTime():g}]")
                .ToList();
            StoryModeRestoreBackupButton.IsEnabled = false;
        }

        private void StoryModeBackupListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            StoryModeRestoreBackupButton.IsEnabled = SelectedStoryModeBackup() != null;
        }

        private async void StoryModeRestoreBackupButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            SaveBackupInfo? backup = SelectedStoryModeBackup();
            if (backup == null)
                return;

            bool backupIsDirectory = Directory.Exists(backup.BackupPath);
            string? destination;

            if (backupIsDirectory)
            {
                IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = $"Choose where to restore '{backup.OriginalName}' (a new subfolder will be created there)",
                    AllowMultiple = false,
                });
                destination = folders.Count > 0 && folders[0].TryGetLocalPath() is string parent
                    ? Path.Combine(parent, backup.OriginalName)
                    : null;
            }
            else
            {
                IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = $"Restore '{backup.OriginalName}' to...",
                    SuggestedFileName = backup.OriginalName,
                });
                destination = file?.TryGetLocalPath();
            }

            if (destination == null)
                return;

            bool destinationExists = backupIsDirectory ? Directory.Exists(destination) : File.Exists(destination);
            bool confirmed = await Dialogs.ConfirmAsync(this, "Restore backup",
                destinationExists
                    ? $"'{destination}' already exists and will be OVERWRITTEN with the backup from {backup.CreatedUtc.ToLocalTime():g}. Continue?"
                    : $"Restore backup from {backup.CreatedUtc.ToLocalTime():g} to '{destination}'?");
            if (!confirmed)
                return;

            try
            {
                storyModeBackupManager.Restore(backup.BackupPath, destination, overwrite: true);
                StoryModeActionResultLabel.Text = $"Restored '{backup.OriginalName}' to:\n{destination}";
                Log($"Story Mode: restored backup of '{backup.OriginalName}' to '{destination}'.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Restore failed: " + ex.Message;
                Log("Story Mode restore error: " + ex.Message);
            }
        }

        // ---- Story Mode Studio: money & stats editor ---------------------------
        // Operates on a GTA5-level PS4 Story Mode save blob (see GtaVPs4SaveDocument
        // and THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt for exactly what
        // is verified vs. new glue code). This is NOT the PS4 console's own save
        // container: that outer wrapper's key is still not public, so this editor
        // needs a save that has already had it removed (e.g. via Apollo Save Tool
        // or Save Mounter on your own jailbroken PS4).

        private async void StoryModeLoadEditableButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Load PS4 Story Mode save for editing (post-keystone-decryption blob)",
                AllowMultiple = false,
            });
            if (files.Count == 0 || files[0].TryGetLocalPath() is not string path)
                return;

            try
            {
                storyModeEditableDocument = GtaVPs4SaveDocument.Load(path);
                StoryModeEditableStatusLabel.Text = storyModeEditableDocument.Integrity.IsValid
                    ? $"Loaded '{Path.GetFileName(path)}'. {storyModeEditableDocument.Integrity.Summary}"
                    : $"Loaded '{Path.GetFileName(path)}', but integrity check FAILED: {storyModeEditableDocument.Integrity.Summary} (edit with caution).";
                StoryModeEditableStatusLabel.Foreground = storyModeEditableDocument.Integrity.IsValid ? Brushes.Gray : Brushes.OrangeRed;

                StoryModeMichaelCashBox.IsEnabled = true;
                StoryModeFranklinCashBox.IsEnabled = true;
                StoryModeTrevorCashBox.IsEnabled = true;
                StoryModeApplyCashButton.IsEnabled = true;
                StoryModeExportEditedButton.IsEnabled = true;
                StoryModeStatNewValueBox.IsEnabled = true;
                StoryModeApplyStatButton.IsEnabled = true;

                RefreshStoryModeCashDisplay();
                RefreshStoryModeStatDisplay();
                LoadStoryModeMissionList();
                LoadStoryModeWeaponList();
                LoadStoryModeGarageList();
                LoadStoryModePropertyVehicleList();
                LoadStoryModePropertyList();
                LoadStoryModeCollectibleList();
                LoadStoryModeWeaponUnlockList();
                LoadStoryModeWardrobeList();
                LoadStoryModeDirectorStatus();
                LoadStoryModeFlightSchoolList();
                LoadStoryModeStrangerList();
                Log($"Story Mode: loaded '{path}' for money/stats/mission/weapon/vehicle/property/collectible/unlock editing.");
            }
            catch (Exception ex)
            {
                storyModeEditableDocument = null;
                StoryModeEditableStatusLabel.Text = "Load failed: " + ex.Message;
                StoryModeEditableStatusLabel.Foreground = Brushes.OrangeRed;
                LoadStoryModeMissionList();
                LoadStoryModeWeaponList();
                LoadStoryModeGarageList();
                LoadStoryModePropertyVehicleList();
                LoadStoryModePropertyList();
                LoadStoryModeCollectibleList();
                LoadStoryModeWeaponUnlockList();
                LoadStoryModeWardrobeList();
                LoadStoryModeDirectorStatus();
                LoadStoryModeFlightSchoolList();
                LoadStoryModeStrangerList();
                Log("Story Mode editable-load error: " + ex.Message);
            }
        }

        private void RefreshStoryModeCashDisplay()
        {
            if (storyModeEditableDocument == null)
                return;
            StoryModeMichaelCashOriginalLabel.Text = $"Cash: {storyModeEditableDocument.Stats.GetInt("SP0_TOTAL_CASH"):N0}";
            StoryModeFranklinCashOriginalLabel.Text = $"Cash: {storyModeEditableDocument.Stats.GetInt("SP1_TOTAL_CASH"):N0}";
            StoryModeTrevorCashOriginalLabel.Text = $"Cash: {storyModeEditableDocument.Stats.GetInt("SP2_TOTAL_CASH"):N0}";
            StoryModeMichaelCashBox.Text = "";
            StoryModeFranklinCashBox.Text = "";
            StoryModeTrevorCashBox.Text = "";
        }

        private void StoryModeApplyCashButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (storyModeEditableDocument == null)
                return;

            List<string> applied = new();
            try
            {
                if (TryParseCash(StoryModeMichaelCashBox.Text, out int michael))
                {
                    storyModeEditableDocument.Stats.SetInt("SP0_TOTAL_CASH", michael);
                    applied.Add($"Michael -> {michael:N0}");
                }
                if (TryParseCash(StoryModeFranklinCashBox.Text, out int franklin))
                {
                    storyModeEditableDocument.Stats.SetInt("SP1_TOTAL_CASH", franklin);
                    applied.Add($"Franklin -> {franklin:N0}");
                }
                if (TryParseCash(StoryModeTrevorCashBox.Text, out int trevor))
                {
                    storyModeEditableDocument.Stats.SetInt("SP2_TOTAL_CASH", trevor);
                    applied.Add($"Trevor -> {trevor:N0}");
                }

                RefreshStoryModeCashDisplay();
                StoryModeActionResultLabel.Text = applied.Count == 0
                    ? "No cash values entered - nothing applied."
                    : "Applied cash changes (not yet exported):\n" + string.Join("\n", applied);
                Log("Story Mode: applied cash changes in memory - " + string.Join(", ", applied));
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Apply cash failed: " + ex.Message;
                Log("Story Mode apply-cash error: " + ex.Message);
            }
        }

        private static bool TryParseCash(string? text, out int value)
        {
            value = 0;
            return !string.IsNullOrWhiteSpace(text) && int.TryParse(text.Trim().Replace(",", ""), out value) && value >= 0;
        }

        private void RefreshStoryModeStatDisplay()
        {
            if (storyModeEditableDocument == null)
                return;
            (string character, string statName, string label) = SelectedStoryModeStat();
            try
            {
                int value = storyModeEditableDocument.Stats.GetInt($"SP{character}_{statName}");
                StoryModeStatOriginalLabel.Text = $"Current: {value}";
            }
            catch (Exception ex)
            {
                StoryModeStatOriginalLabel.Text = "Current: unavailable (" + ex.Message + ")";
            }
            StoryModeStatNewValueBox.Text = "";
        }

        private (string CharacterIndex, string StatNameSuffix, string Label) SelectedStoryModeStat()
        {
            int charIndex = Math.Max(0, StoryModeStatCharacterCombo.SelectedIndex);
            int statIndex = Math.Max(0, StoryModeStatNameCombo.SelectedIndex);
            (string Label, string StatNameSuffix) stat = StoryModeEditableAbilityStats[statIndex];
            return (charIndex.ToString(), stat.StatNameSuffix, stat.Label);
        }

        private void StoryModeStatPicker_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshStoryModeStatDisplay();

        private void StoryModeApplyStatButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (storyModeEditableDocument == null)
                return;

            (string characterIndex, string statName, string label) = SelectedStoryModeStat();
            string characterName = StatCatalog.Characters[int.Parse(characterIndex)];

            if (!int.TryParse(StoryModeStatNewValueBox.Text?.Trim(), out int value) || value < 0 || value > 100)
            {
                StoryModeActionResultLabel.Text = "Enter a whole number between 0 and 100 for this stat.";
                return;
            }

            try
            {
                storyModeEditableDocument.Stats.SetInt($"SP{characterIndex}_{statName}", value);
                RefreshStoryModeStatDisplay();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {characterName}'s {label} -> {value}.";
                Log($"Story Mode: applied stat change in memory - {characterName} {label} -> {value}.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Apply stat failed: " + ex.Message;
                Log("Story Mode apply-stat error: " + ex.Message);
            }
        }

        // ---- Story Mode Studio: mission progression editor ---------------------
        // Reads and writes the save's actual mission records, missions-completed
        // counter, FL_CO_ stats and 100% checklist via StoryMissions/Checklist
        // (AriseOutfitRtm.Core.StoryMode.SaveFormat). If a save's script-data
        // layout doesn't match what is implemented, this fails gracefully and
        // disables these controls without blocking the money/stats editor above.

        private void LoadStoryModeMissionList()
        {
            StoryModeMissionCombo.Items.Clear();
            StoryModeMissionCombo.IsEnabled = false;
            StoryModeChecklistLabel.Text = "100% checklist: —";
            RefreshStoryModeMissionStatus();

            if (storyModeEditableDocument == null)
                return;
            try
            {
                foreach (StoryMission m in storyModeEditableDocument.Missions.Path)
                    StoryModeMissionCombo.Items.Add(MissionComboText(m));
                StoryModeMissionCombo.IsEnabled = StoryModeMissionCombo.Items.Count > 0;
                if (StoryModeMissionCombo.IsEnabled)
                    StoryModeMissionCombo.SelectedIndex = 0;
                RefreshStoryModeChecklistLabel();
            }
            catch (Exception ex)
            {
                StoryModeMissionStatusLabel.Text = "Mission data unavailable for this save: " + ex.Message;
                Log("Story Mode mission-load error: " + ex.Message);
            }
        }

        private static string MissionComboText(StoryMission m) => $"{m.Code} - {m.Name}" + (m.Completed ? " [done]" : "");

        private void RefreshStoryModeChecklistLabel()
        {
            if (storyModeEditableDocument == null)
                return;
            try
            {
                StoryModeChecklistLabel.Text = $"100% checklist: {storyModeEditableDocument.Checklist.Percentage:0.00}%";
            }
            catch (Exception ex)
            {
                StoryModeChecklistLabel.Text = "100% checklist: unavailable (" + ex.Message + ")";
            }
        }

        private List<StoryMission>? SelectedStoryModeMissionPath() =>
            storyModeEditableDocument?.Missions.Path.ToList();

        private StoryMission? SelectedStoryModeMission()
        {
            List<StoryMission>? path = SelectedStoryModeMissionPath();
            int index = StoryModeMissionCombo.SelectedIndex;
            return path != null && index >= 0 && index < path.Count ? path[index] : null;
        }

        private void StoryModeMissionCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshStoryModeMissionStatus();

        private void RefreshStoryModeMissionStatus()
        {
            StoryMission? mission = SelectedStoryModeMission();
            StoryModeMissionStatusLabel.Text = mission == null ? "—"
                : mission.Completed ? $"Completed (completion order {mission.Order})." : "Not completed.";
            StoryModeMarkMissionCompleteButton.IsEnabled = mission != null;
            StoryModeMarkMissionIncompleteButton.IsEnabled = mission != null;
            StoryModeCompleteUpToButton.IsEnabled = mission != null;
        }

        /// <summary>Rebuilds the mission combo's text (to reflect [done] changes) while keeping the selection.</summary>
        private void RefreshStoryModeMissionComboLabels()
        {
            List<StoryMission>? path = SelectedStoryModeMissionPath();
            if (path == null)
                return;
            int selected = StoryModeMissionCombo.SelectedIndex;
            StoryModeMissionCombo.Items.Clear();
            foreach (StoryMission m in path)
                StoryModeMissionCombo.Items.Add(MissionComboText(m));
            StoryModeMissionCombo.SelectedIndex = selected >= 0 && selected < path.Count ? selected : -1;
        }

        private void SetSelectedMissionCompleted(bool completed)
        {
            if (storyModeEditableDocument == null)
                return;
            StoryMission? mission = SelectedStoryModeMission();
            if (mission == null)
                return;
            try
            {
                storyModeEditableDocument.Missions.SetCompleted(mission, completed);
                RefreshStoryModeMissionComboLabels();
                RefreshStoryModeMissionStatus();
                RefreshStoryModeChecklistLabel();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {mission.Name} -> " +
                    (completed ? "completed." : "not completed.");
                Log($"Story Mode: set mission {mission.Code} completed={completed} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Mission update failed: " + ex.Message;
                Log("Story Mode mission-update error: " + ex.Message);
            }
        }

        private void StoryModeMarkMissionCompleteButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
            SetSelectedMissionCompleted(true);

        private void StoryModeMarkMissionIncompleteButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
            SetSelectedMissionCompleted(false);

        private void StoryModeCompleteUpToButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (storyModeEditableDocument == null)
                return;
            StoryMission? mission = SelectedStoryModeMission();
            if (mission == null)
                return;
            try
            {
                storyModeEditableDocument.Missions.CompleteUpTo(mission);
                RefreshStoryModeMissionComboLabels();
                RefreshStoryModeMissionStatus();
                RefreshStoryModeChecklistLabel();
                StoryModeActionResultLabel.Text =
                    $"Applied (not yet exported): completed every story mission up to and including {mission.Name}.";
                Log($"Story Mode: completed story path up to {mission.Code} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Complete-up-to failed: " + ex.Message;
                Log("Story Mode complete-up-to error: " + ex.Message);
            }
        }

        // ---- Story Mode Studio: weapons & inventory editor ----------------------
        // Reads and writes the save's actual WEAPONS slot tables via WeaponStore/
        // CharacterWeapon (AriseOutfitRtm.Core.StoryMode.SaveFormat). If a save's
        // slot layout doesn't match what is implemented, this fails gracefully and
        // disables these controls without blocking the other editors above.

        private void LoadStoryModeWeaponList()
        {
            StoryModeWeaponCombo.Items.Clear();
            StoryModeWeaponCharacterCombo.IsEnabled = false;
            StoryModeWeaponCombo.IsEnabled = false;
            RefreshStoryModeWeaponDisplay();

            if (storyModeEditableDocument == null)
                return;
            try
            {
                WeaponInventory inventory = storyModeEditableDocument.Weapons; // force load/validate the slot layout now
                foreach (WeaponInfo w in WeaponCatalog.All)
                    StoryModeWeaponCombo.Items.Add($"{w.Label} ({w.Category})");
                StoryModeWeaponCharacterCombo.IsEnabled = true;
                StoryModeWeaponCombo.IsEnabled = StoryModeWeaponCombo.Items.Count > 0;
                if (StoryModeWeaponCombo.IsEnabled)
                    StoryModeWeaponCombo.SelectedIndex = 0;
                if (!inventory.Complete)
                    StoryModeWeaponStatusLabel.Text = "Warning: this save's weapon slot layout is non-standard; some weapons may be missing.";
                RefreshStoryModeWeaponDisplay();
            }
            catch (Exception ex)
            {
                StoryModeWeaponStatusLabel.Text = "Weapon data unavailable for this save: " + ex.Message;
                Log("Story Mode weapon-load error: " + ex.Message);
            }
        }

        private CharacterWeapon? SelectedStoryModeWeapon()
        {
            if (storyModeEditableDocument == null)
                return null;
            int characterIndex = StoryModeWeaponCharacterCombo.SelectedIndex;
            int weaponIndex = StoryModeWeaponCombo.SelectedIndex;
            if (characterIndex < 0 || characterIndex >= StatCatalog.Characters.Length ||
                weaponIndex < 0 || weaponIndex >= WeaponCatalog.All.Count)
                return null;
            string character = StatCatalog.Characters[characterIndex];
            WeaponInfo weapon = WeaponCatalog.All[weaponIndex];
            try
            {
                return storyModeEditableDocument.Weapons.FirstOrDefault(w => w.Character == character && w.Weapon.Id == weapon.Id);
            }
            catch (SaveFormatException)
            {
                return null;
            }
        }

        private void StoryModeWeaponPicker_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshStoryModeWeaponDisplay();

        private void RefreshStoryModeWeaponDisplay()
        {
            if (!windowInitialized)
                return;
            CharacterWeapon? weapon = SelectedStoryModeWeapon();
            if (weapon == null)
            {
                StoryModeWeaponStatusLabel.Text = "—";
                StoryModeGiveWeaponButton.IsEnabled = false;
                StoryModeRemoveWeaponButton.IsEnabled = false;
                StoryModeFitAttachmentsButton.IsEnabled = false;
                StoryModeAmmoBox.IsEnabled = false;
                StoryModeApplyAmmoButton.IsEnabled = false;
                return;
            }

            string status;
            if (weapon.Owned)
            {
                status = weapon.Weapon.UsesAmmo
                    ? $"Owned. Ammo: {weapon.Ammo:N0} / {weapon.Weapon.MaxAmmo:N0}."
                    : "Owned. Does not use ammo.";
                if (weapon.CanTint)
                    status += $" Tint: {WeaponTints.Names[weapon.Tint]}.";
                if (weapon.Attachments.Count > 0)
                    status += $" Attachments fitted: {weapon.Attachments.Count(a => weapon.HasAttachment(a))}/{weapon.Attachments.Count}.";
            }
            else
            {
                status = "Not owned.";
            }
            StoryModeWeaponStatusLabel.Text = status;

            StoryModeGiveWeaponButton.IsEnabled = !weapon.Owned;
            StoryModeRemoveWeaponButton.IsEnabled = weapon.Owned;
            StoryModeFitAttachmentsButton.IsEnabled = weapon.Owned && weapon.Attachments.Count > 0;
            StoryModeAmmoBox.IsEnabled = weapon.Owned && weapon.Weapon.UsesAmmo;
            StoryModeApplyAmmoButton.IsEnabled = weapon.Owned && weapon.Weapon.UsesAmmo;
            StoryModeAmmoBox.Text = "";
        }

        private void StoryModeGiveWeaponButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CharacterWeapon? weapon = SelectedStoryModeWeapon();
            if (weapon == null)
                return;
            try
            {
                weapon.Give();
                RefreshStoryModeWeaponDisplay();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): gave {weapon.Character} the {weapon.Weapon.Label}.";
                Log($"Story Mode: gave {weapon.Character} {weapon.Weapon.Id} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Give weapon failed: " + ex.Message;
                Log("Story Mode give-weapon error: " + ex.Message);
            }
        }

        private void StoryModeRemoveWeaponButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CharacterWeapon? weapon = SelectedStoryModeWeapon();
            if (weapon == null)
                return;
            try
            {
                weapon.Remove();
                RefreshStoryModeWeaponDisplay();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): took the {weapon.Weapon.Label} away from {weapon.Character}.";
                Log($"Story Mode: removed {weapon.Character} {weapon.Weapon.Id} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Remove weapon failed: " + ex.Message;
                Log("Story Mode remove-weapon error: " + ex.Message);
            }
        }

        private void StoryModeFitAttachmentsButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CharacterWeapon? weapon = SelectedStoryModeWeapon();
            if (weapon == null)
                return;
            try
            {
                weapon.FitAllAttachments();
                RefreshStoryModeWeaponDisplay();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): fitted {weapon.Character}'s {weapon.Weapon.Label} with its best attachments.";
                Log($"Story Mode: fitted attachments on {weapon.Character} {weapon.Weapon.Id} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Fit attachments failed: " + ex.Message;
                Log("Story Mode fit-attachments error: " + ex.Message);
            }
        }

        private void StoryModeApplyAmmoButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CharacterWeapon? weapon = SelectedStoryModeWeapon();
            if (weapon == null)
                return;
            if (!int.TryParse(StoryModeAmmoBox.Text?.Trim(), out int value))
            {
                StoryModeActionResultLabel.Text = "Enter a whole number for ammo.";
                return;
            }
            try
            {
                weapon.Ammo = value;
                RefreshStoryModeWeaponDisplay();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {weapon.Character}'s {weapon.Weapon.Label} ammo -> {value:N0}.";
                Log($"Story Mode: set {weapon.Character} {weapon.Weapon.Id} ammo to {value} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Apply ammo failed: " + ex.Message;
                Log("Story Mode apply-ammo error: " + ex.Message);
            }
        }

        // ---- Story Mode Studio: safehouse garages editor ------------------------
        // Reads and writes the save's real GARAGES (parked vehicles, paint, plate,
        // window tint) via GarageSlot/VehicleLook (AriseOutfitRtm.Core.StoryMode.SaveFormat).

        private void LoadStoryModeGarageList()
        {
            StoryModeGarageCombo.Items.Clear();
            StoryModeGarageCombo.IsEnabled = false;
            StoryModeGarageVehicleCombo.Items.Clear();
            StoryModeGarageVehicleCombo.IsEnabled = false;
            StoryModeGarageColourCombo.Items.Clear();
            StoryModeGarageColourCombo.IsEnabled = false;
            StoryModeGarageTintCombo.Items.Clear();
            StoryModeGarageTintCombo.IsEnabled = false;
            RefreshStoryModeGarageStatus();

            if (storyModeEditableDocument == null)
                return;
            try
            {
                foreach (GarageSlot s in storyModeEditableDocument.GarageSlots)
                    StoryModeGarageCombo.Items.Add(GarageComboText(s));
                foreach (VehicleModel v in VehicleCatalog.RoadVehicles)
                    StoryModeGarageVehicleCombo.Items.Add($"{v.Name} ({v.Class})");
                foreach (VehicleColour c in VehicleColour.All)
                    StoryModeGarageColourCombo.Items.Add(c.Name);
                foreach (LookOption t in VehicleLook.WindowTints)
                    StoryModeGarageTintCombo.Items.Add(t.Name);

                StoryModeGarageCombo.IsEnabled = StoryModeGarageCombo.Items.Count > 0;
                StoryModeGarageVehicleCombo.IsEnabled = true;
                StoryModeGarageColourCombo.IsEnabled = true;
                StoryModeGarageTintCombo.IsEnabled = true;
                if (StoryModeGarageCombo.IsEnabled)
                    StoryModeGarageCombo.SelectedIndex = 0;
                if (StoryModeGarageVehicleCombo.Items.Count > 0)
                    StoryModeGarageVehicleCombo.SelectedIndex = 0;
                if (StoryModeGarageColourCombo.Items.Count > 0)
                    StoryModeGarageColourCombo.SelectedIndex = 0;
                if (StoryModeGarageTintCombo.Items.Count > 0)
                    StoryModeGarageTintCombo.SelectedIndex = 0;
                RefreshStoryModeGarageStatus();
            }
            catch (Exception ex)
            {
                StoryModeGarageStatusLabel.Text = "Garage data unavailable for this save: " + ex.Message;
                Log("Story Mode garage-load error: " + ex.Message);
            }
        }

        private static string GarageComboText(GarageSlot s) =>
            $"{s.Garage} - space {s.Number}" + (s.IsEmpty ? "" : " [occupied]");

        private GarageSlot? SelectedStoryModeGarageSlot()
        {
            int index = StoryModeGarageCombo.SelectedIndex;
            IReadOnlyList<GarageSlot>? slots = storyModeEditableDocument?.GarageSlots;
            return slots != null && index >= 0 && index < slots.Count ? slots[index] : null;
        }

        private VehicleModel? SelectedStoryModeGarageVehicle()
        {
            int index = StoryModeGarageVehicleCombo.SelectedIndex;
            return index >= 0 && index < VehicleCatalog.RoadVehicles.Count ? VehicleCatalog.RoadVehicles[index] : null;
        }

        private VehicleColour? SelectedStoryModeGarageColour()
        {
            int index = StoryModeGarageColourCombo.SelectedIndex;
            return index >= 0 && index < VehicleColour.All.Count ? VehicleColour.All[index] : null;
        }

        private void StoryModeGarageCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshStoryModeGarageStatus();

        private void RefreshStoryModeGarageStatus()
        {
            GarageSlot? slot = SelectedStoryModeGarageSlot();
            if (slot == null)
            {
                StoryModeGarageStatusLabel.Text = "—";
                StoryModeGaragePlaceButton.IsEnabled = false;
                StoryModeGarageClearButton.IsEnabled = false;
                StoryModeGarageTintButton.IsEnabled = false;
                return;
            }
            StoryModeGarageStatusLabel.Text = slot.IsEmpty
                ? "Empty."
                : $"{slot.VehicleName}, plate {slot.PlateText}, tint: {slot.CarLook.WindowTint}.";
            StoryModeGaragePlaceButton.IsEnabled = slot.CanPlace;
            StoryModeGarageClearButton.IsEnabled = !slot.IsEmpty;
            StoryModeGarageTintButton.IsEnabled = !slot.IsEmpty;
        }

        /// <summary>Rebuilds the garage combo's text (to reflect [occupied] changes) while keeping the selection.</summary>
        private void RefreshStoryModeGarageComboLabels()
        {
            IReadOnlyList<GarageSlot>? slots = storyModeEditableDocument?.GarageSlots;
            if (slots == null)
                return;
            int selected = StoryModeGarageCombo.SelectedIndex;
            StoryModeGarageCombo.Items.Clear();
            foreach (GarageSlot s in slots)
                StoryModeGarageCombo.Items.Add(GarageComboText(s));
            StoryModeGarageCombo.SelectedIndex = selected >= 0 && selected < slots.Count ? selected : -1;
        }

        private void StoryModeGaragePlaceButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            GarageSlot? slot = SelectedStoryModeGarageSlot();
            VehicleModel? vehicle = SelectedStoryModeGarageVehicle();
            VehicleColour? colour = SelectedStoryModeGarageColour();
            if (slot == null || vehicle == null || colour == null)
                return;
            try
            {
                slot.Place(vehicle, colour);
                RefreshStoryModeGarageComboLabels();
                RefreshStoryModeGarageStatus();
                StoryModeActionResultLabel.Text =
                    $"Applied (not yet exported): parked a {colour.Name} {vehicle.Name} in {slot.Garage}, space {slot.Number}.";
                Log($"Story Mode: placed {vehicle.Model} in {slot.Garage}/{slot.Number} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Park vehicle failed: " + ex.Message;
                Log("Story Mode garage-place error: " + ex.Message);
            }
        }

        private void StoryModeGarageClearButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            GarageSlot? slot = SelectedStoryModeGarageSlot();
            if (slot == null)
                return;
            try
            {
                slot.Clear();
                RefreshStoryModeGarageComboLabels();
                RefreshStoryModeGarageStatus();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): emptied {slot.Garage}, space {slot.Number}.";
                Log($"Story Mode: cleared {slot.Garage}/{slot.Number} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Empty space failed: " + ex.Message;
                Log("Story Mode garage-clear error: " + ex.Message);
            }
        }

        private void StoryModeGarageTintButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            GarageSlot? slot = SelectedStoryModeGarageSlot();
            int tintIndex = StoryModeGarageTintCombo.SelectedIndex;
            if (slot == null || tintIndex < 0 || tintIndex >= VehicleLook.WindowTints.Count)
                return;
            try
            {
                slot.CarLook.WindowTint = VehicleLook.WindowTints[tintIndex].Value;
                RefreshStoryModeGarageStatus();
                StoryModeActionResultLabel.Text =
                    $"Applied (not yet exported): {slot.Garage} space {slot.Number}'s windows -> {VehicleLook.WindowTints[tintIndex].Name}.";
                Log($"Story Mode: set window tint on {slot.Garage}/{slot.Number} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Apply tint failed: " + ex.Message;
                Log("Story Mode garage-tint error: " + ex.Message);
            }
        }

        // ---- Story Mode Studio: hangar/dock/helipad vehicles editor -------------
        // Reads and writes the save's real hangar, boat dock and helipad vehicle
        // slots via PropertyVehicleSlot (AriseOutfitRtm.Core.StoryMode.SaveFormat).

        private void LoadStoryModePropertyVehicleList()
        {
            StoryModePropertyVehicleSlotCombo.Items.Clear();
            StoryModePropertyVehicleSlotCombo.IsEnabled = false;
            StoryModePropertyVehicleColourCombo.Items.Clear();
            StoryModePropertyVehicleColourCombo.IsEnabled = false;
            RefreshStoryModePropertyVehicleStatus();

            if (storyModeEditableDocument == null)
                return;
            try
            {
                foreach (PropertyVehicleSlot s in storyModeEditableDocument.PropertyVehicles)
                    StoryModePropertyVehicleSlotCombo.Items.Add(PropertyVehicleComboText(s));
                foreach (VehicleColour c in VehicleColour.All)
                    StoryModePropertyVehicleColourCombo.Items.Add(c.Name);

                StoryModePropertyVehicleSlotCombo.IsEnabled = StoryModePropertyVehicleSlotCombo.Items.Count > 0;
                StoryModePropertyVehicleColourCombo.IsEnabled = StoryModePropertyVehicleColourCombo.Items.Count > 0;
                if (StoryModePropertyVehicleSlotCombo.IsEnabled)
                    StoryModePropertyVehicleSlotCombo.SelectedIndex = 0;
                if (StoryModePropertyVehicleColourCombo.IsEnabled)
                    StoryModePropertyVehicleColourCombo.SelectedIndex = 0;
                RefreshStoryModePropertyVehicleStatus();
            }
            catch (Exception ex)
            {
                StoryModePropertyVehicleStatusLabel.Text = "Hangar/dock/helipad data unavailable for this save: " + ex.Message;
                Log("Story Mode property-vehicle-load error: " + ex.Message);
            }
        }

        private static string PropertyVehicleComboText(PropertyVehicleSlot s) =>
            $"{s.Location} ({s.Owner})" + (s.IsEmpty ? "" : " [stored]");

        private PropertyVehicleSlot? SelectedStoryModePropertyVehicleSlot()
        {
            int index = StoryModePropertyVehicleSlotCombo.SelectedIndex;
            IReadOnlyList<PropertyVehicleSlot>? slots = storyModeEditableDocument?.PropertyVehicles;
            return slots != null && index >= 0 && index < slots.Count ? slots[index] : null;
        }

        private VehicleColour? SelectedStoryModePropertyVehicleColour()
        {
            int index = StoryModePropertyVehicleColourCombo.SelectedIndex;
            return index >= 0 && index < VehicleColour.All.Count ? VehicleColour.All[index] : null;
        }

        private void StoryModePropertyVehicleSlotCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            PropertyVehicleSlot? slot = SelectedStoryModePropertyVehicleSlot();
            StoryModePropertyVehicleCombo.Items.Clear();
            if (slot != null)
                foreach (VehicleModel v in VehicleCatalog.OfClass(slot.VehicleClass))
                    StoryModePropertyVehicleCombo.Items.Add(v.Name);
            StoryModePropertyVehicleCombo.IsEnabled = StoryModePropertyVehicleCombo.Items.Count > 0;
            if (StoryModePropertyVehicleCombo.IsEnabled)
                StoryModePropertyVehicleCombo.SelectedIndex = 0;
            RefreshStoryModePropertyVehicleStatus();
        }

        private VehicleModel? SelectedStoryModePropertyVehicle()
        {
            PropertyVehicleSlot? slot = SelectedStoryModePropertyVehicleSlot();
            int index = StoryModePropertyVehicleCombo.SelectedIndex;
            if (slot == null)
                return null;
            IReadOnlyList<VehicleModel> options = VehicleCatalog.OfClass(slot.VehicleClass);
            return index >= 0 && index < options.Count ? options[index] : null;
        }

        private void RefreshStoryModePropertyVehicleStatus()
        {
            PropertyVehicleSlot? slot = SelectedStoryModePropertyVehicleSlot();
            if (slot == null)
            {
                StoryModePropertyVehicleStatusLabel.Text = "—";
                StoryModePropertyVehiclePlaceButton.IsEnabled = false;
                StoryModePropertyVehicleClearButton.IsEnabled = false;
                return;
            }
            StoryModePropertyVehicleStatusLabel.Text = slot.IsEmpty ? "Empty." : slot.VehicleName;
            StoryModePropertyVehiclePlaceButton.IsEnabled = true;
            StoryModePropertyVehicleClearButton.IsEnabled = !slot.IsEmpty;
        }

        /// <summary>Rebuilds the slot combo's text (to reflect [stored] changes) while keeping the selection.</summary>
        private void RefreshStoryModePropertyVehicleComboLabels()
        {
            IReadOnlyList<PropertyVehicleSlot>? slots = storyModeEditableDocument?.PropertyVehicles;
            if (slots == null)
                return;
            int selected = StoryModePropertyVehicleSlotCombo.SelectedIndex;
            StoryModePropertyVehicleSlotCombo.Items.Clear();
            foreach (PropertyVehicleSlot s in slots)
                StoryModePropertyVehicleSlotCombo.Items.Add(PropertyVehicleComboText(s));
            StoryModePropertyVehicleSlotCombo.SelectedIndex = selected >= 0 && selected < slots.Count ? selected : -1;
        }

        private void StoryModePropertyVehiclePlaceButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            PropertyVehicleSlot? slot = SelectedStoryModePropertyVehicleSlot();
            VehicleModel? vehicle = SelectedStoryModePropertyVehicle();
            VehicleColour? colour = SelectedStoryModePropertyVehicleColour();
            if (slot == null || vehicle == null || colour == null)
                return;
            try
            {
                slot.Place(vehicle, colour);
                RefreshStoryModePropertyVehicleComboLabels();
                RefreshStoryModePropertyVehicleStatus();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): stored a {colour.Name} {vehicle.Name} at {slot.Location}.";
                Log($"Story Mode: placed {vehicle.Model} at {slot.Location}/{slot.Owner} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Store vehicle failed: " + ex.Message;
                Log("Story Mode property-vehicle-place error: " + ex.Message);
            }
        }

        private void StoryModePropertyVehicleClearButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            PropertyVehicleSlot? slot = SelectedStoryModePropertyVehicleSlot();
            if (slot == null)
                return;
            try
            {
                slot.Clear();
                RefreshStoryModePropertyVehicleComboLabels();
                RefreshStoryModePropertyVehicleStatus();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): emptied {slot.Location} ({slot.Owner}).";
                Log($"Story Mode: cleared {slot.Location}/{slot.Owner} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Empty slot failed: " + ex.Message;
                Log("Story Mode property-vehicle-clear error: " + ex.Message);
            }
        }

        // ---- Story Mode Studio: business ownership editor -----------------------
        // Reads and writes the save's real business-ownership fields via Property
        // (AriseOutfitRtm.Core.StoryMode.SaveFormat).

        private void LoadStoryModePropertyList()
        {
            StoryModePropertyCombo.Items.Clear();
            StoryModePropertyCombo.IsEnabled = false;
            StoryModePropertyOwnerCombo.IsEnabled = false;
            RefreshStoryModePropertyStatus();

            if (storyModeEditableDocument == null)
                return;
            try
            {
                foreach (Property p in storyModeEditableDocument.Properties)
                    StoryModePropertyCombo.Items.Add(PropertyComboText(p));
                StoryModePropertyCombo.IsEnabled = StoryModePropertyCombo.Items.Count > 0;
                StoryModePropertyOwnerCombo.IsEnabled = true;
                if (StoryModePropertyCombo.IsEnabled)
                    StoryModePropertyCombo.SelectedIndex = 0;
                RefreshStoryModePropertyStatus();
            }
            catch (Exception ex)
            {
                StoryModePropertyStatusLabel.Text = "Business data unavailable for this save: " + ex.Message;
                Log("Story Mode property-load error: " + ex.Message);
            }
        }

        private static string PropertyComboText(Property p) =>
            p.Name + (p.OwnerIndex is { } o ? $" [{StatCatalog.Characters[o]}]" : "");

        private Property? SelectedStoryModeProperty()
        {
            int index = StoryModePropertyCombo.SelectedIndex;
            IReadOnlyList<Property>? properties = storyModeEditableDocument?.Properties;
            return properties != null && index >= 0 && index < properties.Count ? properties[index] : null;
        }

        private void StoryModePropertyCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshStoryModePropertyStatus();

        private void RefreshStoryModePropertyStatus()
        {
            Property? p = SelectedStoryModeProperty();
            if (p == null)
            {
                StoryModePropertyStatusLabel.Text = "—";
                StoryModePropertyApplyOwnerButton.IsEnabled = false;
                return;
            }
            StoryModePropertyStatusLabel.Text = $"{p.Kind}. Owner: " +
                (p.OwnerIndex is { } o ? StatCatalog.Characters[o] : "nobody") + ".";
            StoryModePropertyOwnerCombo.SelectedIndex = p.OwnerIndex is { } sel ? sel + 1 : 0;
            StoryModePropertyApplyOwnerButton.IsEnabled = true;
        }

        /// <summary>Rebuilds the business combo's text (to reflect owner changes) while keeping the selection.</summary>
        private void RefreshStoryModePropertyComboLabels()
        {
            IReadOnlyList<Property>? properties = storyModeEditableDocument?.Properties;
            if (properties == null)
                return;
            int selected = StoryModePropertyCombo.SelectedIndex;
            StoryModePropertyCombo.Items.Clear();
            foreach (Property p in properties)
                StoryModePropertyCombo.Items.Add(PropertyComboText(p));
            StoryModePropertyCombo.SelectedIndex = selected >= 0 && selected < properties.Count ? selected : -1;
        }

        private void StoryModePropertyApplyOwnerButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            Property? p = SelectedStoryModeProperty();
            if (p == null)
                return;
            int ownerSel = StoryModePropertyOwnerCombo.SelectedIndex;
            try
            {
                p.OwnerIndex = ownerSel <= 0 ? null : ownerSel - 1;
                RefreshStoryModePropertyComboLabels();
                RefreshStoryModePropertyStatus();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {p.Name} -> " +
                    (p.OwnerIndex is { } o ? $"bought by {StatCatalog.Characters[o]}." : "sold back.");
                Log($"Story Mode: set {p.Name} owner to {p.OwnerIndex} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Apply owner failed: " + ex.Message;
                Log("Story Mode property-owner error: " + ex.Message);
            }
        }

        // ---- Story Mode Studio: collectibles editor -----------------------------
        // Reads and writes the save's real collectible sets (letter scraps, spaceship
        // parts, For Sale signs, stunt jumps, ...) via Collectibles/CollectibleSet
        // (AriseOutfitRtm.Core.StoryMode.SaveFormat).

        private void LoadStoryModeCollectibleList()
        {
            StoryModeCollectibleCombo.Items.Clear();
            StoryModeCollectibleCombo.IsEnabled = false;
            RefreshStoryModeCollectibleStatus();

            if (storyModeEditableDocument == null)
                return;
            try
            {
                foreach (CollectibleSet s in storyModeEditableDocument.Collectibles)
                    StoryModeCollectibleCombo.Items.Add(CollectibleComboText(s));
                StoryModeCollectibleCombo.IsEnabled = StoryModeCollectibleCombo.Items.Count > 0;
                if (StoryModeCollectibleCombo.IsEnabled)
                    StoryModeCollectibleCombo.SelectedIndex = 0;
                RefreshStoryModeCollectibleStatus();
            }
            catch (Exception ex)
            {
                StoryModeCollectibleStatusLabel.Text = "Collectible data unavailable for this save: " + ex.Message;
                Log("Story Mode collectible-load error: " + ex.Message);
            }
        }

        private static string CollectibleComboText(CollectibleSet s) => $"{s.Name} ({s.Collected}/{s.Total})";

        private CollectibleSet? SelectedStoryModeCollectibleSet()
        {
            int index = StoryModeCollectibleCombo.SelectedIndex;
            Collectibles? sets = storyModeEditableDocument?.Collectibles;
            return sets != null && index >= 0 && index < sets.Count ? sets[index] : null;
        }

        private void StoryModeCollectibleCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            CollectibleSet? set = SelectedStoryModeCollectibleSet();
            StoryModeCollectibleItemCombo.Items.Clear();
            if (set != null && !set.CountOnly)
                foreach (CollectibleItem item in set.Items)
                    StoryModeCollectibleItemCombo.Items.Add($"#{item.Number}" + (item.Location != null ? " (location known)" : ""));
            StoryModeCollectibleItemCombo.IsEnabled = StoryModeCollectibleItemCombo.Items.Count > 0;
            if (StoryModeCollectibleItemCombo.IsEnabled)
                StoryModeCollectibleItemCombo.SelectedIndex = 0;
            RefreshStoryModeCollectibleStatus();
        }

        private void RefreshStoryModeCollectibleStatus()
        {
            CollectibleSet? set = SelectedStoryModeCollectibleSet();
            if (set == null)
            {
                StoryModeCollectibleStatusLabel.Text = "—";
                StoryModeCollectibleToggleButton.IsEnabled = false;
                StoryModeCollectibleCountBox.IsEnabled = false;
                StoryModeCollectibleSetCountButton.IsEnabled = false;
                StoryModeCollectibleAllButton.IsEnabled = false;
                StoryModeCollectibleNoneButton.IsEnabled = false;
                return;
            }
            StoryModeCollectibleStatusLabel.Text = set.CountOnly
                ? $"{set.Collected} of {set.Total} done (count only - the save does not track which ones)."
                : $"{set.Collected} of {set.Total} collected.";
            StoryModeCollectibleToggleButton.IsEnabled = !set.CountOnly && StoryModeCollectibleItemCombo.SelectedIndex >= 0;
            StoryModeCollectibleCountBox.IsEnabled = set.CountOnly;
            StoryModeCollectibleSetCountButton.IsEnabled = set.CountOnly;
            StoryModeCollectibleAllButton.IsEnabled = true;
            StoryModeCollectibleNoneButton.IsEnabled = true;
        }

        /// <summary>Rebuilds the kind combo's text (to reflect count changes) while keeping the selection.</summary>
        private void RefreshStoryModeCollectibleComboLabels()
        {
            Collectibles? sets = storyModeEditableDocument?.Collectibles;
            if (sets == null)
                return;
            int selected = StoryModeCollectibleCombo.SelectedIndex;
            StoryModeCollectibleCombo.Items.Clear();
            foreach (CollectibleSet s in sets)
                StoryModeCollectibleCombo.Items.Add(CollectibleComboText(s));
            StoryModeCollectibleCombo.SelectedIndex = selected >= 0 && selected < sets.Count ? selected : -1;
        }

        private void StoryModeCollectibleToggleButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CollectibleSet? set = SelectedStoryModeCollectibleSet();
            int itemIndex = StoryModeCollectibleItemCombo.SelectedIndex;
            if (set == null || set.CountOnly || itemIndex < 0 || itemIndex >= set.Items.Count)
                return;
            try
            {
                CollectibleItem item = set.Items[itemIndex];
                item.Collected = !item.Collected;
                RefreshStoryModeCollectibleComboLabels();
                RefreshStoryModeCollectibleStatus();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {set.Name} #{item.Number} -> {(item.Collected ? "collected" : "not collected")}.";
                Log($"Story Mode: toggled {set.Kind} item #{item.Number} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Toggle collectible failed: " + ex.Message;
                Log("Story Mode collectible-toggle error: " + ex.Message);
            }
        }

        private void StoryModeCollectibleSetCountButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CollectibleSet? set = SelectedStoryModeCollectibleSet();
            if (set == null || !set.CountOnly)
                return;
            if (!int.TryParse(StoryModeCollectibleCountBox.Text?.Trim(), out int count))
            {
                StoryModeActionResultLabel.Text = "Enter a whole number for the count.";
                return;
            }
            try
            {
                set.SetCount(count);
                RefreshStoryModeCollectibleComboLabels();
                RefreshStoryModeCollectibleStatus();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {set.Name} -> {count}/{set.Total}.";
                Log($"Story Mode: set {set.Kind} count to {count} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Set count failed: " + ex.Message;
                Log("Story Mode collectible-count error: " + ex.Message);
            }
        }

        private void StoryModeCollectibleAllButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CollectibleSet? set = SelectedStoryModeCollectibleSet();
            if (set == null)
                return;
            try
            {
                set.SetAll(true);
                RefreshStoryModeCollectibleComboLabels();
                RefreshStoryModeCollectibleStatus();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {set.Name} -> all {set.Total} collected.";
                Log($"Story Mode: collected all of {set.Kind} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Collect all failed: " + ex.Message;
                Log("Story Mode collectible-all error: " + ex.Message);
            }
        }

        private void StoryModeCollectibleNoneButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            CollectibleSet? set = SelectedStoryModeCollectibleSet();
            if (set == null)
                return;
            try
            {
                set.SetAll(false);
                RefreshStoryModeCollectibleComboLabels();
                RefreshStoryModeCollectibleStatus();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {set.Name} -> reset to 0/{set.Total}.";
                Log($"Story Mode: reset all of {set.Kind} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Reset all failed: " + ex.Message;
                Log("Story Mode collectible-reset error: " + ex.Message);
            }
        }

        // ---- Story Mode Studio: unlockable content editor -----------------------
        // Reads and writes Ammu-Nation weapon unlocks, clothing ownership, Director
        // Mode actor unlocks and Flight School medals via WeaponUnlocks/Wardrobe/
        // DirectorModeUnlocks/FlightSchool (AriseOutfitRtm.Core.StoryMode.SaveFormat).

        private void LoadStoryModeWeaponUnlockList()
        {
            StoryModeWeaponUnlockCombo.Items.Clear();
            StoryModeWeaponUnlockCharacterCombo.IsEnabled = false;
            StoryModeWeaponUnlockCombo.IsEnabled = false;
            RefreshStoryModeWeaponUnlockStatus();

            if (storyModeEditableDocument == null)
                return;
            try
            {
                IReadOnlyList<WeaponUnlock> unlocks = storyModeEditableDocument.WeaponUnlocks; // force load now
                foreach (WeaponInfo w in WeaponCatalog.All)
                    StoryModeWeaponUnlockCombo.Items.Add($"{w.Label} ({w.Category})");
                StoryModeWeaponUnlockCharacterCombo.IsEnabled = true;
                StoryModeWeaponUnlockCombo.IsEnabled = StoryModeWeaponUnlockCombo.Items.Count > 0;
                if (StoryModeWeaponUnlockCombo.IsEnabled)
                    StoryModeWeaponUnlockCombo.SelectedIndex = 0;
                RefreshStoryModeWeaponUnlockStatus();
            }
            catch (Exception ex)
            {
                StoryModeWeaponUnlockStatusLabel.Text = "Weapon unlock data unavailable for this save: " + ex.Message;
                Log("Story Mode weapon-unlock-load error: " + ex.Message);
            }
        }

        private WeaponUnlock? SelectedStoryModeWeaponUnlock()
        {
            if (storyModeEditableDocument == null)
                return null;
            int characterIndex = StoryModeWeaponUnlockCharacterCombo.SelectedIndex;
            int weaponIndex = StoryModeWeaponUnlockCombo.SelectedIndex;
            if (characterIndex < 0 || characterIndex >= StatCatalog.Characters.Length ||
                weaponIndex < 0 || weaponIndex >= WeaponCatalog.All.Count)
                return null;
            string character = StatCatalog.Characters[characterIndex];
            WeaponInfo weapon = WeaponCatalog.All[weaponIndex];
            try
            {
                return storyModeEditableDocument.WeaponUnlocks.FirstOrDefault(u => u.Character == character && u.Weapon.Id == weapon.Id);
            }
            catch (SaveFormatException)
            {
                return null;
            }
        }

        private void StoryModeWeaponUnlockPicker_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshStoryModeWeaponUnlockStatus();

        private void RefreshStoryModeWeaponUnlockStatus()
        {
            if (!windowInitialized)
                return;
            WeaponUnlock? unlock = SelectedStoryModeWeaponUnlock();
            if (unlock == null)
            {
                StoryModeWeaponUnlockStatusLabel.Text = "—";
                StoryModeWeaponUnlockToggleButton.IsEnabled = false;
                return;
            }
            StoryModeWeaponUnlockStatusLabel.Text = unlock.Unlocked ? "Unlocked for sale." : "Not yet unlocked.";
            StoryModeWeaponUnlockToggleButton.IsEnabled = true;
        }

        private void StoryModeWeaponUnlockToggleButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            WeaponUnlock? unlock = SelectedStoryModeWeaponUnlock();
            if (unlock == null)
                return;
            try
            {
                unlock.Unlocked = !unlock.Unlocked;
                RefreshStoryModeWeaponUnlockStatus();
                StoryModeActionResultLabel.Text =
                    $"Applied (not yet exported): {unlock.Character}'s {unlock.Weapon.Label} -> {(unlock.Unlocked ? "unlocked" : "locked")}.";
                Log($"Story Mode: toggled {unlock.Character} {unlock.Weapon.Id} unlock in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Toggle weapon unlock failed: " + ex.Message;
                Log("Story Mode weapon-unlock-toggle error: " + ex.Message);
            }
        }

        private void LoadStoryModeWardrobeList()
        {
            StoryModeWardrobeCombo.Items.Clear();
            StoryModeWardrobeCombo.IsEnabled = false;
            RefreshStoryModeWardrobeStatus();

            if (storyModeEditableDocument == null)
                return;
            try
            {
                foreach (Wardrobe w in storyModeEditableDocument.Wardrobes)
                    StoryModeWardrobeCombo.Items.Add(WardrobeComboText(w));
                StoryModeWardrobeCombo.IsEnabled = StoryModeWardrobeCombo.Items.Count > 0;
                if (StoryModeWardrobeCombo.IsEnabled)
                    StoryModeWardrobeCombo.SelectedIndex = 0;
                RefreshStoryModeWardrobeStatus();
            }
            catch (Exception ex)
            {
                StoryModeWardrobeStatusLabel.Text = "Clothing data unavailable for this save: " + ex.Message;
                Log("Story Mode wardrobe-load error: " + ex.Message);
            }
        }

        private static string WardrobeComboText(Wardrobe w) => $"{w.Character} ({w.Owned}/{w.Total})";

        private Wardrobe? SelectedStoryModeWardrobe()
        {
            int index = StoryModeWardrobeCombo.SelectedIndex;
            IReadOnlyList<Wardrobe>? wardrobes = storyModeEditableDocument?.Wardrobes;
            return wardrobes != null && index >= 0 && index < wardrobes.Count ? wardrobes[index] : null;
        }

        private void StoryModeWardrobeCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshStoryModeWardrobeStatus();

        private void RefreshStoryModeWardrobeStatus()
        {
            Wardrobe? wardrobe = SelectedStoryModeWardrobe();
            if (wardrobe == null)
            {
                StoryModeWardrobeStatusLabel.Text = "—";
                StoryModeWardrobeOwnAllButton.IsEnabled = false;
                return;
            }
            StoryModeWardrobeStatusLabel.Text = $"{wardrobe.Owned} of {wardrobe.Total} owned, across {wardrobe.Categories.Count} kind(s).";
            StoryModeWardrobeOwnAllButton.IsEnabled = wardrobe.Owned < wardrobe.Total;
        }

        private void StoryModeWardrobeOwnAllButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            Wardrobe? wardrobe = SelectedStoryModeWardrobe();
            if (wardrobe == null)
                return;
            try
            {
                wardrobe.OwnAll();
                int selected = StoryModeWardrobeCombo.SelectedIndex;
                StoryModeWardrobeCombo.Items.Clear();
                foreach (Wardrobe w in storyModeEditableDocument!.Wardrobes)
                    StoryModeWardrobeCombo.Items.Add(WardrobeComboText(w));
                StoryModeWardrobeCombo.SelectedIndex = selected;
                RefreshStoryModeWardrobeStatus();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {wardrobe.Character} now owns every offered clothing item.";
                Log($"Story Mode: gave {wardrobe.Character} every offered clothing item in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Own all failed: " + ex.Message;
                Log("Story Mode wardrobe-own-all error: " + ex.Message);
            }
        }

        private void LoadStoryModeDirectorStatus()
        {
            StoryModeDirectorUnlockAllButton.IsEnabled = false;
            if (storyModeEditableDocument == null)
            {
                StoryModeDirectorStatusLabel.Text = "Director Mode: —";
                return;
            }
            try
            {
                RefreshStoryModeDirectorStatus();
            }
            catch (Exception ex)
            {
                StoryModeDirectorStatusLabel.Text = "Director Mode data unavailable for this save: " + ex.Message;
                Log("Story Mode director-mode-load error: " + ex.Message);
            }
        }

        private void RefreshStoryModeDirectorStatus()
        {
            DirectorModeUnlocks director = storyModeEditableDocument!.DirectorModeUnlocks;
            StoryModeDirectorStatusLabel.Text = "Director Mode: " +
                string.Join(", ", director.Progress.Select(p => $"{p.Title} {p.Unlocked}/{p.Total}"));
            StoryModeDirectorUnlockAllButton.IsEnabled = !director.AllUnlocked;
        }

        private void StoryModeDirectorUnlockAllButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (storyModeEditableDocument == null)
                return;
            try
            {
                storyModeEditableDocument.DirectorModeUnlocks.UnlockAll();
                RefreshStoryModeDirectorStatus();
                StoryModeActionResultLabel.Text = "Applied (not yet exported): every Director Mode actor is now unlocked.";
                Log("Story Mode: unlocked every Director Mode actor in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Unlock all Director Mode actors failed: " + ex.Message;
                Log("Story Mode director-mode-unlock-all error: " + ex.Message);
            }
        }

        private void LoadStoryModeFlightSchoolList()
        {
            StoryModeFlightLessonCombo.Items.Clear();
            StoryModeFlightLessonCombo.IsEnabled = false;
            StoryModeFlightMedalCombo.IsEnabled = false;
            StoryModeFlightMedalButton.IsEnabled = false;

            if (storyModeEditableDocument == null)
                return;
            try
            {
                foreach (FlightLesson l in storyModeEditableDocument.FlightLessons)
                    StoryModeFlightLessonCombo.Items.Add($"{l.Name} ({FlightLesson.Medals[l.Medal]})");
                StoryModeFlightLessonCombo.IsEnabled = StoryModeFlightLessonCombo.Items.Count > 0;
                StoryModeFlightMedalCombo.IsEnabled = StoryModeFlightLessonCombo.IsEnabled;
                if (StoryModeFlightLessonCombo.IsEnabled)
                    StoryModeFlightLessonCombo.SelectedIndex = 0;
                RefreshStoryModeFlightSchoolStatus();
            }
            catch (Exception ex)
            {
                Log("Story Mode flight-school-load error: " + ex.Message);
            }
        }

        private FlightLesson? SelectedStoryModeFlightLesson()
        {
            int index = StoryModeFlightLessonCombo.SelectedIndex;
            IReadOnlyList<FlightLesson>? lessons = storyModeEditableDocument?.FlightLessons;
            return lessons != null && index >= 0 && index < lessons.Count ? lessons[index] : null;
        }

        private void StoryModeFlightLessonCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshStoryModeFlightSchoolStatus();

        private void RefreshStoryModeFlightSchoolStatus()
        {
            FlightLesson? lesson = SelectedStoryModeFlightLesson();
            StoryModeFlightMedalButton.IsEnabled = lesson != null;
            if (lesson != null)
                StoryModeFlightMedalCombo.SelectedIndex = lesson.Medal;
        }

        private void StoryModeFlightMedalButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            FlightLesson? lesson = SelectedStoryModeFlightLesson();
            int medal = StoryModeFlightMedalCombo.SelectedIndex;
            if (lesson == null || medal < 0)
                return;
            try
            {
                lesson.Medal = medal;
                int selected = StoryModeFlightLessonCombo.SelectedIndex;
                StoryModeFlightLessonCombo.Items.Clear();
                foreach (FlightLesson l in storyModeEditableDocument!.FlightLessons)
                    StoryModeFlightLessonCombo.Items.Add($"{l.Name} ({FlightLesson.Medals[l.Medal]})");
                StoryModeFlightLessonCombo.SelectedIndex = selected;
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {lesson.Name} -> {FlightLesson.Medals[medal]}.";
                Log($"Story Mode: set Flight School '{lesson.Name}' medal to {FlightLesson.Medals[medal]} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Set medal failed: " + ex.Message;
                Log("Story Mode flight-school-medal error: " + ex.Message);
            }
        }

        // ---- Story Mode Studio: Strangers and Freaks editor -----------------------
        // Reads and writes the 63 random-character missions via StrangersAndFreaks
        // (AriseOutfitRtm.Core.StoryMode.SaveFormat).

        private void LoadStoryModeStrangerList()
        {
            StoryModeStrangerCombo.Items.Clear();
            StoryModeStrangerCombo.IsEnabled = false;
            RefreshStoryModeStrangerStatus();

            if (storyModeEditableDocument == null)
                return;
            try
            {
                foreach (StrangerMission m in storyModeEditableDocument.StrangersAndFreaks)
                    StoryModeStrangerCombo.Items.Add(StrangerComboText(m));
                StoryModeStrangerCombo.IsEnabled = StoryModeStrangerCombo.Items.Count > 0;
                if (StoryModeStrangerCombo.IsEnabled)
                    StoryModeStrangerCombo.SelectedIndex = 0;
                RefreshStoryModeStrangerStatus();
            }
            catch (Exception ex)
            {
                StoryModeStrangerStatusLabel.Text = "Strangers and Freaks data unavailable for this save: " + ex.Message;
                Log("Story Mode strangers-load error: " + ex.Message);
            }
        }

        private static string StrangerComboText(StrangerMission m) => $"{m.Character} - {m.Name}" + (m.Completed ? " [done]" : "");

        private StrangerMission? SelectedStoryModeStranger()
        {
            int index = StoryModeStrangerCombo.SelectedIndex;
            IReadOnlyList<StrangerMission>? missions = storyModeEditableDocument?.StrangersAndFreaks;
            return missions != null && index >= 0 && index < missions.Count ? missions[index] : null;
        }

        private void StoryModeStrangerCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshStoryModeStrangerStatus();

        private void RefreshStoryModeStrangerStatus()
        {
            StrangerMission? mission = SelectedStoryModeStranger();
            StoryModeStrangerStatusLabel.Text = mission == null ? "—"
                : mission.Completed ? $"Completed (completion order {mission.Order})." : "Not completed.";
            StoryModeStrangerToggleButton.IsEnabled = mission != null;
        }

        /// <summary>Rebuilds the mission combo's text (to reflect [done] changes) while keeping the selection.</summary>
        private void RefreshStoryModeStrangerComboLabels()
        {
            if (storyModeEditableDocument == null)
                return;
            int selected = StoryModeStrangerCombo.SelectedIndex;
            StoryModeStrangerCombo.Items.Clear();
            foreach (StrangerMission m in storyModeEditableDocument.StrangersAndFreaks)
                StoryModeStrangerCombo.Items.Add(StrangerComboText(m));
            StoryModeStrangerCombo.SelectedIndex = selected;
        }

        private void StoryModeStrangerToggleButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            StrangerMission? mission = SelectedStoryModeStranger();
            if (storyModeEditableDocument == null || mission == null)
                return;
            try
            {
                bool completed = !mission.Completed;
                storyModeEditableDocument.StrangersAndFreaks.SetCompleted(mission, completed);
                RefreshStoryModeStrangerComboLabels();
                RefreshStoryModeStrangerStatus();
                RefreshStoryModeChecklistLabel();
                StoryModeActionResultLabel.Text = $"Applied (not yet exported): {mission.Name} -> {(completed ? "completed" : "not completed")}.";
                Log($"Story Mode: set {mission.Script} completed={completed} in memory.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Toggle Strangers and Freaks mission failed: " + ex.Message;
                Log("Story Mode strangers-toggle error: " + ex.Message);
            }
        }

        private async void StoryModeExportEditedButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (storyModeEditableDocument == null)
                return;

            IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export modified save as...",
                SuggestedFileName = Path.GetFileName(storyModeEditableDocument.FilePath),
            });
            string? destination = file?.TryGetLocalPath();
            if (destination == null)
                return;

            bool overwritingOriginal = string.Equals(
                Path.GetFullPath(destination), Path.GetFullPath(storyModeEditableDocument.FilePath), StringComparison.Ordinal);
            if (File.Exists(destination))
            {
                bool confirmed = await Dialogs.ConfirmAsync(this, "Export modified save",
                    overwritingOriginal
                        ? $"This will OVERWRITE your loaded save at '{destination}'. A backup of the original is made automatically first. Continue?"
                        : $"'{destination}' already exists and will be overwritten. Continue?");
                if (!confirmed)
                    return;
            }

            string? autoBackupPath = null;
            try
            {
                // Never overwrite the original without a backup first - automatic, not just advised.
                if (overwritingOriginal && File.Exists(destination))
                {
                    SaveFileInfo originalInfo = new()
                    {
                        FullPath = destination,
                        Name = Path.GetFileName(destination),
                        IsDirectory = false,
                    };
                    autoBackupPath = storyModeBackupManager.CreateBackup(originalInfo).BackupPath;
                    RefreshStoryModeBackupList();
                }

                storyModeEditableDocument.Save(destination);

                // Never report success without checking: reload what was actually written and
                // verify its checksum, instead of assuming Save() succeeded just because it returned.
                GtaVPs4SaveDocument reloaded = GtaVPs4SaveDocument.Load(destination);
                string backupNote = autoBackupPath != null ? $"\nOriginal backed up to:\n{autoBackupPath}" : "";
                StoryModeActionResultLabel.Text = reloaded.Integrity.IsValid
                    ? $"Exported and verified (checksum OK) to:\n{destination}{backupNote}"
                    : $"Exported to:\n{destination}{backupNote}\nWARNING: re-reading the exported file failed checksum verification ({reloaded.Integrity.Summary}). Do not trust this file - please report this.";
                Log($"Story Mode: exported modified save to '{destination}', re-verified checksum valid={reloaded.Integrity.IsValid}.");
            }
            catch (Exception ex)
            {
                StoryModeActionResultLabel.Text = "Export failed: " + ex.Message +
                    (autoBackupPath != null ? $"\n(The original is unharmed - it was backed up to:\n{autoBackupPath})" : "");
                Log("Story Mode export error: " + ex.Message);
            }
        }
    }
}
