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
    }
}
