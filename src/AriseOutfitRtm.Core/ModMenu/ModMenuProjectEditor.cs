using System;
using System.Linq;

namespace AriseOutfitRtm.Core.ModMenu
{
    /// <summary>
    /// Pure, hardware-independent tree-editing operations for a ModMenuProject. None of this
    /// touches a PS4, a save file or live memory - it only edits the project's own data model.
    /// </summary>
    public static class ModMenuProjectEditor
    {
        public static ModMenuProject CreateNewProject(string name, string description = "")
        {
            var rootMenu = new MenuDefinition { Title = name };
            return new ModMenuProject
            {
                Name = name,
                Description = description,
                RootMenuId = rootMenu.Id,
                Menus = { rootMenu },
            };
        }

        public static MenuDefinition? FindMenu(ModMenuProject project, string menuId)
            => project.Menus.FirstOrDefault(m => m.Id == menuId);

        public static MenuOption? FindOption(ModMenuProject project, string menuId, string optionId)
            => FindMenu(project, menuId)?.Options.FirstOrDefault(o => o.Id == optionId);

        /// <summary>
        /// Finds the first menu with a Submenu-type option pointing at <paramref name="menuId"/>.
        /// Used by the Live Designer's preview "Back" action to walk up the tree without needing
        /// its own navigation-stack state. If a submenu is linked from more than one parent, this
        /// returns whichever parent appears first in <see cref="ModMenuProject.Menus"/>.
        /// </summary>
        public static MenuDefinition? FindParentMenu(ModMenuProject project, string menuId)
            => project.Menus.FirstOrDefault(m => m.Options.Any(o => o.Type == MenuOptionType.Submenu && o.SubmenuId == menuId));

        /// <summary>Adds a new submenu, and a Submenu-type option in the parent menu that opens it.</summary>
        public static MenuDefinition AddSubmenu(ModMenuProject project, string parentMenuId, string title)
        {
            MenuDefinition parent = FindMenu(project, parentMenuId)
                ?? throw new InvalidOperationException($"Menu '{parentMenuId}' not found.");

            var submenu = new MenuDefinition { Title = title };
            project.Menus.Add(submenu);

            parent.Options.Add(new MenuOption
            {
                Label = title,
                Type = MenuOptionType.Submenu,
                SubmenuId = submenu.Id,
            });

            Touch(project);
            return submenu;
        }

        public static MenuOption AddOption(ModMenuProject project, string menuId, MenuOption option)
        {
            MenuDefinition menu = FindMenu(project, menuId)
                ?? throw new InvalidOperationException($"Menu '{menuId}' not found.");

            menu.Options.Add(option);
            Touch(project);
            return option;
        }

        /// <summary>Removes an option. If it is a Submenu option, the child menu and anything it reaches is also removed.</summary>
        public static bool RemoveOption(ModMenuProject project, string menuId, string optionId)
        {
            MenuDefinition? menu = FindMenu(project, menuId);
            if (menu == null)
                return false;

            MenuOption? option = menu.Options.FirstOrDefault(o => o.Id == optionId);
            if (option == null)
                return false;

            menu.Options.Remove(option);

            if (option.Type == MenuOptionType.Submenu && option.SubmenuId != null)
                RemoveMenuRecursive(project, option.SubmenuId);

            Touch(project);
            return true;
        }

        private static void RemoveMenuRecursive(ModMenuProject project, string menuId)
        {
            MenuDefinition? menu = FindMenu(project, menuId);
            if (menu == null)
                return;

            foreach (MenuOption childOption in menu.Options.Where(o => o.Type == MenuOptionType.Submenu && o.SubmenuId != null).ToList())
                RemoveMenuRecursive(project, childOption.SubmenuId!);

            project.Menus.Remove(menu);
        }

        public static MenuOption DuplicateOption(ModMenuProject project, string menuId, string optionId)
        {
            MenuDefinition menu = FindMenu(project, menuId)
                ?? throw new InvalidOperationException($"Menu '{menuId}' not found.");
            MenuOption original = menu.Options.FirstOrDefault(o => o.Id == optionId)
                ?? throw new InvalidOperationException($"Option '{optionId}' not found.");

            var clone = new MenuOption
            {
                Label = original.Label + " (copy)",
                Description = original.Description,
                Type = original.Type,
                Enabled = original.Enabled,
                DefaultBool = original.DefaultBool,
                MinInt = original.MinInt,
                MaxInt = original.MaxInt,
                DefaultInt = original.DefaultInt,
                MinFloat = original.MinFloat,
                MaxFloat = original.MaxFloat,
                DefaultFloat = original.DefaultFloat,
                ListItems = new System.Collections.Generic.List<string>(original.ListItems),
                DefaultListIndex = original.DefaultListIndex,
                ConfirmPrompt = original.ConfirmPrompt,
                BoundFeatureActionId = original.BoundFeatureActionId,
                BoundActionScriptId = original.BoundActionScriptId,
                BoundCustomFunctionId = original.BoundCustomFunctionId,
                TimerSeconds = original.TimerSeconds,
                Prefix = original.Prefix,
                Suffix = original.Suffix,
                DecimalPlaces = original.DecimalPlaces,
                AllowManualEntry = original.AllowManualEntry,
                AllowControllerAdjustment = original.AllowControllerAdjustment,
                Persistent = original.Persistent,
                ResetOnExit = original.ResetOnExit,
                // Submenu options are not cloned with a shared child menu - duplicating a submenu
                // link without its own menu would create two options pointing at one structure.
                SubmenuId = null,
            };

            if (original.Type == MenuOptionType.Submenu)
                clone.Type = MenuOptionType.Button;

            int index = menu.Options.IndexOf(original);
            menu.Options.Insert(index + 1, clone);
            Touch(project);
            return clone;
        }

        public static bool ReorderOption(ModMenuProject project, string menuId, string optionId, int newIndex)
        {
            MenuDefinition? menu = FindMenu(project, menuId);
            if (menu == null)
                return false;

            MenuOption? option = menu.Options.FirstOrDefault(o => o.Id == optionId);
            if (option == null)
                return false;

            newIndex = Math.Clamp(newIndex, 0, menu.Options.Count - 1);
            menu.Options.Remove(option);
            menu.Options.Insert(newIndex, option);
            Touch(project);
            return true;
        }

        public static void Touch(ModMenuProject project)
        {
            project.ModifiedUtc = DateTime.UtcNow;
        }

        // ---- Custom functions (Feature Builder, section 5/8) ----

        public static CustomFunctionDefinition AddCustomFunction(ModMenuProject project, string name)
        {
            var function = new CustomFunctionDefinition { Name = name };
            project.CustomFunctions.Add(function);
            Touch(project);
            return function;
        }

        public static bool RemoveCustomFunction(ModMenuProject project, string functionId)
        {
            CustomFunctionDefinition? function = project.CustomFunctions.FirstOrDefault(f => f.Id == functionId);
            if (function == null)
                return false;

            project.CustomFunctions.Remove(function);
            Touch(project);
            return true;
        }

        public static CustomFunctionDefinition DuplicateCustomFunction(ModMenuProject project, string functionId)
        {
            CustomFunctionDefinition original = project.CustomFunctions.FirstOrDefault(f => f.Id == functionId)
                ?? throw new InvalidOperationException($"Function '{functionId}' not found.");

            var clone = new CustomFunctionDefinition
            {
                Name = original.Name + " (copy)",
                Description = original.Description,
                Parameters = original.Parameters.Select(p => new FunctionParameterDefinition { Name = p.Name, Type = p.Type, DefaultValue = p.DefaultValue }).ToList(),
                ReturnType = original.ReturnType,
                DependencyIds = new System.Collections.Generic.List<string>(original.DependencyIds),
                BackendFeatureId = original.BackendFeatureId,
                Documentation = original.Documentation,
            };
            project.CustomFunctions.Add(clone);
            Touch(project);
            return clone;
        }

        // ---- Themes (section 10) ----

        public static void ApplyTheme(ModMenuProject project, MenuTheme theme)
        {
            project.Appearance.BackgroundColorHex = theme.BackgroundColorHex;
            project.Appearance.TextColorHex = theme.TextColorHex;
            project.Appearance.HighlightColorHex = theme.HighlightColorHex;
            project.Appearance.SelectedTextColorHex = theme.SelectedTextColorHex;
            project.Appearance.HeaderColorHex = theme.HeaderColorHex;
            project.Appearance.FooterColorHex = theme.FooterColorHex;
            project.Appearance.BorderColorHex = theme.BorderColorHex;
            Touch(project);
        }

        public static MenuTheme SaveAppearanceAsTheme(ModMenuProject project, string themeName)
        {
            var theme = new MenuTheme
            {
                Name = themeName,
                BackgroundColorHex = project.Appearance.BackgroundColorHex,
                TextColorHex = project.Appearance.TextColorHex,
                HighlightColorHex = project.Appearance.HighlightColorHex,
                SelectedTextColorHex = project.Appearance.SelectedTextColorHex,
                HeaderColorHex = project.Appearance.HeaderColorHex,
                FooterColorHex = project.Appearance.FooterColorHex,
                BorderColorHex = project.Appearance.BorderColorHex,
            };
            project.SavedThemes.Add(theme);
            Touch(project);
            return theme;
        }
    }
}
