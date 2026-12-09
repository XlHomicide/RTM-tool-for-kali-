using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using AriseOutfitRtm.Core.ModMenu;

namespace AriseOutfitRtm.Gui
{
    public partial class MainWindow : Window
    {
        // ---- Mod Menu Creator state ----------------------------------------------
        private readonly ModMenuProjectStore modMenuProjectStore;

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

        private void InitializeModMenuCreator()
        {
            RefreshModMenuProjectList();
            ModMenuOptionTypeComboBox.ItemsSource = Enum.GetValues<MenuOptionType>();
            ModMenuStepFeatureCombo.ItemsSource = FeatureLibrary.All
                .Where(f => f.Status == FeatureStatus.Verified)
                .Select(f => new ModMenuFeatureComboItem { Id = f.Id, Display = f.Label })
                .ToList();
            ModMenuFeatureCategoryFilterCombo.ItemsSource = new List<string> { "All" }.Concat(Enum.GetNames<FeatureCategory>()).ToList();
            ModMenuFeatureCategoryFilterCombo.SelectedIndex = 0;
            RefreshModMenuThemeLists();
            RestoreModMenuWorkspaceLayout();
        }

        /// <summary>Applies the Explorer/Inspector/Output panel sizes saved last time the window
        /// closed, if any were saved - otherwise the XAML's own default sizes are kept.</summary>
        private void RestoreModMenuWorkspaceLayout()
        {
            if (userPreferences.ModMenuExplorerWidth is double explorerWidth && explorerWidth > 0)
                ModMenuMainAreaGrid.ColumnDefinitions[0].Width = new GridLength(explorerWidth);
            if (userPreferences.ModMenuInspectorWidth is double inspectorWidth && inspectorWidth > 0)
                ModMenuMainAreaGrid.ColumnDefinitions[4].Width = new GridLength(inspectorWidth);
            if (userPreferences.ModMenuOutputHeight is double outputHeight && outputHeight > 0)
                ModMenuCreatorPage.RowDefinitions[2].Height = new GridLength(outputHeight);
        }

        /// <summary>Called from the window's Closing handler: records the current Explorer/Inspector/
        /// Output panel sizes so the next launch can restore them (section 1 of the Mod Menu Creator
        /// 2.0 brief: "remember workspace preferences"). Only ever touches local preferences.</summary>
        private void SaveModMenuWorkspaceLayout()
        {
            userPreferences.ModMenuExplorerWidth = ModMenuMainAreaGrid.ColumnDefinitions[0].Width.Value;
            userPreferences.ModMenuInspectorWidth = ModMenuMainAreaGrid.ColumnDefinitions[4].Width.Value;
            userPreferences.ModMenuOutputHeight = ModMenuCreatorPage.RowDefinitions[2].Height.Value;
            userPreferencesStore.Save(userPreferences);
        }

        private void MainWindow_Closing(object? sender, WindowClosingEventArgs e)
        {
            SaveModMenuWorkspaceLayout();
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
                    int maxVisible = Math.Max(1, a.VisibleOptionCount);
                    int selectedIndex = ModMenuOptionsListBox.SelectedIndex;

                    // Keep the selected row inside the visible window, scrolling the minimum
                    // amount needed rather than always starting from option 0 - otherwise
                    // Up/Down navigation past the first page would select a row that isn't drawn.
                    int start = 0;
                    if (selectedIndex >= maxVisible)
                        start = Math.Min(selectedIndex - maxVisible + 1, Math.Max(0, menu.Options.Count - maxVisible));

                    int shown = 0;
                    for (int i = start; i < menu.Options.Count && shown < maxVisible; i++)
                    {
                        MenuOption option = menu.Options[i];
                        bool isSelected = i == selectedIndex;
                        int capturedIndex = i;

                        var row = new DockPanel();

                        string? valueText = FormatModMenuPreviewValue(option);
                        if (valueText != null && option.AllowControllerAdjustment)
                        {
                            MenuOption capturedOption = option;
                            var minus = new Button { Content = "−", Padding = new Avalonia.Thickness(6, 0), FontSize = Math.Max(9, a.FontSize - 3), Margin = new Avalonia.Thickness(4, 0, 0, 0) };
                            var plus = new Button { Content = "+", Padding = new Avalonia.Thickness(6, 0), FontSize = Math.Max(9, a.FontSize - 3), Margin = new Avalonia.Thickness(2, 0, 0, 0) };
                            minus.Click += (s, e) => AdjustModMenuPreviewValue(capturedOption, -1);
                            plus.Click += (s, e) => AdjustModMenuPreviewValue(capturedOption, 1);
                            DockPanel.SetDock(plus, Dock.Right);
                            DockPanel.SetDock(minus, Dock.Right);
                            row.Children.Add(plus);
                            row.Children.Add(minus);
                        }
                        if (valueText != null)
                        {
                            var valueBlock = new TextBlock { Text = valueText, Foreground = isSelected ? selectedText : text, FontSize = a.FontSize, Opacity = option.Enabled ? 1.0 : 0.5, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
                            DockPanel.SetDock(valueBlock, Dock.Right);
                            row.Children.Add(valueBlock);
                        }

                        row.Children.Add(new TextBlock
                        {
                            Text = option.Label.Length == 0 ? "(no label)" : option.Label,
                            Foreground = isSelected ? selectedText : text,
                            FontSize = a.FontSize,
                            TextAlignment = align,
                            Opacity = option.Enabled ? 1.0 : 0.5,
                            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                        });

                        var rowBorder = new Border
                        {
                            Background = isSelected ? highlight : Brushes.Transparent,
                            Padding = new Avalonia.Thickness(6, Math.Max(0, a.OptionSpacing / 2)),
                            Margin = new Avalonia.Thickness(0, Math.Max(0, a.OptionSpacing / 2), 0, 0),
                            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                            Child = row,
                        };
                        rowBorder.PointerPressed += (s, e) => { ModMenuOptionsListBox.SelectedIndex = capturedIndex; };
                        ModMenuPreviewPanel.Children.Add(rowBorder);
                        shown++;
                    }
                }
            }

            if (!string.IsNullOrEmpty(a.FooterText))
                ModMenuPreviewPanel.Children.Add(new TextBlock { Text = a.FooterText, FontSize = Math.Max(1, a.FontSize - 2), Foreground = text, Opacity = 0.6, TextAlignment = align, Margin = new Avalonia.Thickness(0, 6, 0, 0) });
        }

        /// <summary>The value text shown next to an option's label in the Live Designer preview, or
        /// null for option types with nothing to display (Button, Confirm, Submenu, TextDisplay, ...).</summary>
        private static string? FormatModMenuPreviewValue(MenuOption option) => option.Type switch
        {
            MenuOptionType.Toggle => option.DefaultBool ? "ON" : "OFF",
            MenuOptionType.IntSlider => $"{option.Prefix}{option.DefaultInt}{option.Suffix}",
            MenuOptionType.FloatSlider => $"{option.Prefix}{option.DefaultFloat.ToString("F" + Math.Clamp(option.DecimalPlaces, 0, 6))}{option.Suffix}",
            MenuOptionType.ManualNumberInput => $"{option.Prefix}{option.DefaultFloat.ToString("F" + Math.Clamp(option.DecimalPlaces, 0, 6))}{option.Suffix}",
            MenuOptionType.List or MenuOptionType.MultiSelect => option.ListItems.Count > 0
                ? option.ListItems[Math.Clamp(option.DefaultListIndex, 0, option.ListItems.Count - 1)]
                : "(no items)",
            _ => null,
        };

        /// <summary>
        /// Mutates an option's own default-value field and re-renders the preview immediately -
        /// this is the Live Designer's "change the preview, see it update" loop from section 9 of
        /// the brief. It only ever edits this project's own JSON data; nothing here reaches a PS4.
        /// </summary>
        private void AdjustModMenuPreviewValue(MenuOption option, int direction)
        {
            switch (option.Type)
            {
                case MenuOptionType.Toggle:
                    option.DefaultBool = !option.DefaultBool;
                    break;
                case MenuOptionType.IntSlider:
                    option.DefaultInt = Math.Clamp(option.DefaultInt + direction, option.MinInt, option.MaxInt);
                    break;
                case MenuOptionType.FloatSlider:
                case MenuOptionType.ManualNumberInput:
                    float step = Math.Max(0.01f, (option.MaxFloat - option.MinFloat) / 20f);
                    option.DefaultFloat = Math.Clamp(option.DefaultFloat + direction * step, option.MinFloat, option.MaxFloat);
                    break;
                case MenuOptionType.List:
                case MenuOptionType.MultiSelect:
                    if (option.ListItems.Count > 0)
                        option.DefaultListIndex = ((option.DefaultListIndex + direction) % option.ListItems.Count + option.ListItems.Count) % option.ListItems.Count;
                    break;
                default:
                    Log($"Mod Menu Creator preview: '{option.Type}' has no live value to adjust here.");
                    return;
            }

            if (modMenuCurrentProject != null)
                ModMenuProjectEditor.Touch(modMenuCurrentProject);

            int selectedIndex = ModMenuOptionsListBox.SelectedIndex;
            RefreshModMenuOptionsList();
            ModMenuOptionsListBox.SelectedIndex = selectedIndex;
        }

        private void ModMenuPreviewNavUpButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => MoveModMenuPreviewSelection(-1);

        private void ModMenuPreviewNavDownButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => MoveModMenuPreviewSelection(1);

        private void MoveModMenuPreviewSelection(int delta)
        {
            MenuDefinition? menu = CurrentModMenu();
            if (menu == null || menu.Options.Count == 0)
                return;

            int current = ModMenuOptionsListBox.SelectedIndex;
            int next = current < 0 ? 0 : Math.Clamp(current + delta, 0, menu.Options.Count - 1);
            ModMenuOptionsListBox.SelectedIndex = next;
        }

        private void ModMenuPreviewSelectButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            MenuOption? option = SelectedModMenuOption();
            if (option == null)
            {
                Log("Mod Menu Creator preview: select an option first (Up/Down, or click one in the preview).");
                return;
            }

            if (option.Type == MenuOptionType.Submenu)
            {
                if (option.SubmenuId == null)
                    return;
                string title = ModMenuProjectEditor.FindMenu(modMenuCurrentProject!, option.SubmenuId)?.Title ?? "(missing)";
                RefreshModMenuMenuCombo(option.SubmenuId);
                Log($"Mod Menu Creator preview: opened submenu '{title}'.");
                return;
            }

            AdjustModMenuPreviewValue(option, 1);
        }

        private void ModMenuPreviewBackButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (modMenuCurrentProject == null || modMenuCurrentMenuId == null)
                return;

            MenuDefinition? parent = ModMenuProjectEditor.FindParentMenu(modMenuCurrentProject, modMenuCurrentMenuId);
            if (parent == null)
            {
                Log("Mod Menu Creator preview: already at the root menu.");
                return;
            }

            RefreshModMenuMenuCombo(parent.Id);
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
    }
}
