using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using AriseOutfitRtm.Core;
using AriseOutfitRtm.Core.Outfits;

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

        private readonly Dictionary<string, TextBox> drawBoxes = new();
        private readonly Dictionary<string, TextBox> texBoxes = new();

        private readonly OutfitRtmSession session;
        private readonly OutfitPresetStore presetStore;
        private readonly string payloadPath;

        private bool attached;

        public MainWindow()
        {
            InitializeComponent();

            string baseDirectory = AppContext.BaseDirectory;
            payloadPath = Path.Combine(baseDirectory, "payload", "ps4debug.bin");

            session = new OutfitRtmSession(Path.Combine(baseDirectory, "profile"));

            string presetsDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
                "arise-outfit-rtm", "presets");
            presetStore = new OutfitPresetStore(presetsDirectory);

            BuildComponentRows();
            RefreshPresetList();
            UpdatePreview();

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
            SetStatus("Connecting to PS4...", Brushes.Orange);
            try
            {
                (bool success, string message) = await session.ConnectToPs4Async(ip, payloadPath);
                Log(message);
                if (success)
                {
                    SetStatus("Connected to PS4 - now connect to GTA V", Brushes.LightGreen);
                    FirmwareLabel.Text = $"FW: {session.Connection.GetConsoleFirmwareText()}";
                    ConnectGameButton.IsEnabled = true;
                    DisconnectButton.IsEnabled = true;
                    AppSettings.SaveLastIp(ip);
                }
                else
                {
                    SetStatus("PS4 connection failed", Brushes.OrangeRed);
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

        private async void ConnectGameButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string ip = IpTextBox.Text?.Trim() ?? string.Empty;
            ConnectGameButton.IsEnabled = false;
            SetBusy(true);
            SetStatus("Connecting to GTA V...", Brushes.Orange);
            try
            {
                ConnectGameResult result = await session.ConnectToGameAsync(ip);
                TitleIdLabel.Text = $"Title ID: {result.TitleId}";
                if (result.Patch.Length > 0)
                    PatchLabel.Text = $"Patch: {result.Patch}";

                Log(result.Message);
                if (result.Success)
                {
                    SetStatus($"GTA V found (PID {result.Pid})", Brushes.LightGreen);
                    attached = true;
                    SetOutfitControlsEnabled(true);
                    await RefreshOutfitsAsync();
                }
                else
                {
                    SetStatus("GTA V connection failed", Brushes.OrangeRed);
                    ConnectGameButton.IsEnabled = true;
                }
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

        private void DisconnectButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            session.Disconnect();
            attached = false;
            SetOutfitControlsEnabled(false);
            ConnectPs4Button.IsEnabled = true;
            ConnectGameButton.IsEnabled = false;
            DisconnectButton.IsEnabled = false;
            SlotListBox.ItemsSource = null;
            NameBox.Text = string.Empty;
            FirmwareLabel.Text = "FW: —";
            TitleIdLabel.Text = "Title ID: —";
            PatchLabel.Text = "Patch: —";
            SetStatus("Disconnected", Brushes.Gray);
            Log("Disconnected.");
        }

        /// <summary>Clears the name and every component field so an outfit can be built from a blank slate, without touching the console or needing a slot selected.</summary>
        private void NewOutfitButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            NameBox.Text = string.Empty;
            foreach (TextBox box in drawBoxes.Values) box.Text = string.Empty;
            foreach (TextBox box in texBoxes.Values) box.Text = string.Empty;
            Log("Started a new blank outfit.");
        }

        private void SetOutfitControlsEnabled(bool enabled)
        {
            RefreshButton.IsEnabled = enabled;
            SaveNameButton.IsEnabled = enabled && SelectedSlot() >= 0;
            SaveComponentsButton.IsEnabled = enabled;
            ApplyBuiltOutfitButton.IsEnabled = enabled;
            ApplyImportButton.IsEnabled = enabled;
            ImportFileButton.IsEnabled = enabled;
            LoadPresetButton.IsEnabled = enabled;
        }

        // ---- component grid -----------------------------------------------------

        private void BuildComponentRows()
        {
            ComponentsPanel.Children.Add(BuildComponentSection("Clothes", ClothesParts));
            ComponentsPanel.Children.Add(BuildComponentSection("Props", PropParts));
        }

        private Control BuildComponentSection(string title, (string Label, string Key)[] parts)
        {
            StackPanel rows = new StackPanel { Spacing = 4 };
            foreach ((string label, string key) in parts)
                rows.Children.Add(BuildComponentRow(label, key));

            return new Expander
            {
                Header = title,
                IsExpanded = true,
                Content = rows,
                Margin = new Avalonia.Thickness(0, 4, 0, 2),
            };
        }

        private Control BuildComponentRow(string label, string key)
        {
            TextBox draw = new TextBox { Width = 70, Watermark = "draw" };
            TextBox tex = new TextBox { Width = 70, Watermark = "tex" };
            draw.TextChanged += (_, _) => UpdatePreview();
            tex.TextChanged += (_, _) => UpdatePreview();
            drawBoxes[key] = draw;
            texBoxes[key] = tex;

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(new TextBlock { Text = label, Width = 100, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            row.Children.Add(draw);
            row.Children.Add(tex);
            return row;
        }

        private void Fill(string key, int draw, int tex)
        {
            drawBoxes[key].Text = draw.ToString(CultureInfo.InvariantCulture);
            texBoxes[key].Text = tex.ToString(CultureInfo.InvariantCulture);
        }

        private int Draw(string key) => ParseOrZero(drawBoxes[key].Text);

        private int Tex(string key) => ParseOrZero(texBoxes[key].Text);

        // A box the user has cleared is an empty string, not null, so "?? 0" alone
        // doesn't catch it; treat "empty/whitespace" as 0 rather than failing the
        // whole save/export with "enter only integers" over one blank field.
        private static int ParseOrZero(string? text) =>
            string.IsNullOrWhiteSpace(text) ? 0 : int.Parse(text, CultureInfo.InvariantCulture);

        private void LoadComponentsIntoGrid(GTAOutfits.OutfitComponents c)
        {
            Fill("Mask", c.Mask, c.MaskTex); Fill("Hair", c.Hair, c.HairTex); Fill("Gloves", c.Gloves, c.GlovesTex);
            Fill("Legs", c.Legs, c.LegsTex); Fill("Bag", c.Bag, c.BagTex); Fill("Shoes", c.Shoes, c.ShoesTex);
            Fill("Misc", c.Misc, c.MiscTex); Fill("Undershirt", c.Undershirt, c.UndershirtTex); Fill("Armor", c.Armor, c.ArmorTex);
            Fill("Decals", c.Decals, c.DecalsTex); Fill("Top", c.Top, c.TopTex);
            Fill("Hat", c.Hat, c.HatTex); Fill("Glasses", c.Glasses, c.GlassesTex); Fill("Earring", c.Earring, c.EarringTex);
            Fill("Watches", c.Watches, c.WatchesTex); Fill("Bracelets", c.Bracelets, c.BraceletsTex);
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
        private void UpdatePreview()
        {
            if (PreviewText == null || PreviewStatusLabel == null)
                return;

            GTAOutfits.OutfitComponents c;
            try
            {
                c = ReadComponentsFromGrid();
            }
            catch (FormatException)
            {
                PreviewText.Text = string.Empty;
                PreviewStatusLabel.Text = "Enter only integer values in the draw/texture fields.";
                PreviewStatusLabel.Foreground = Brushes.OrangeRed;
                PreviewBorder.BorderBrush = Brushes.OrangeRed;
                return;
            }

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
                NameBox.Text = slot < names.Count ? names[slot] : string.Empty;
                LoadComponentsIntoGrid(components);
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

            GTAOutfits.OutfitComponents c;
            try
            {
                c = ReadComponentsFromGrid();
            }
            catch (FormatException)
            {
                Log("Enter only integer values in the component fields.");
                return;
            }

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
            GTAOutfits.OutfitComponents c;
            try
            {
                c = ReadComponentsFromGrid();
            }
            catch (FormatException)
            {
                Log("Enter only integer values in the component fields.");
                return;
            }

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

            if (imported.Name != null && !OutfitValidator.IsNameValid(imported.Name, out string? nameError))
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
                $"Overwrite slot {slot + 1} with the imported outfit?\n\nName: {imported.Name ?? "(unchanged)"}\nComponents: {imported.Parts.Count}");
            if (!confirmed)
                return;

            SetBusy(true);
            try
            {
                if (imported.Name != null)
                    await Task.Run(() => session.Outfits!.WriteName(slot, imported.Name));
                if (imported.Parts.Count > 0)
                    await Task.Run(() => session.Outfits!.WriteComponents(slot, preview));

                NotifyConsole($"Outfit {slot + 1} imported!");
                await RefreshOutfitsAsync();
                LoadComponentsIntoGrid(await Task.Run(() => session.Outfits!.ReadComponents(slot)));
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
            GTAOutfits.OutfitComponents c;
            try
            {
                c = ReadComponentsFromGrid();
            }
            catch (FormatException)
            {
                Log("Enter only integer values in the component fields.");
                return;
            }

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

        // ---- local presets -----------------------------------------------------------

        private void RefreshPresetList()
        {
            string filter = PresetSearchBox.Text?.Trim() ?? string.Empty;
            IEnumerable<string> names = presetStore.ListPresetNames();
            if (filter.Length > 0)
                names = names.Where(n => n.Contains(filter, StringComparison.OrdinalIgnoreCase));
            PresetListBox.ItemsSource = names.ToList();
        }

        private string? SelectedPresetName() => PresetListBox.SelectedItem as string;

        private void PresetListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            LoadPresetButton.IsEnabled = attached && SelectedPresetName() != null;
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
    }
}
