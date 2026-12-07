using System.Collections.Generic;

namespace AriseOutfitRtm.Core.ModMenu
{
    public enum FeatureCategory
    {
        Player,
        Weapons,
        Vehicles,
        World,
        Gameplay,
    }

    public enum FeatureStatus
    {
        /// <summary>This action maps to backend logic that already exists and has been tested elsewhere in ENKISH RTM.</summary>
        Verified,

        /// <summary>No verified backend exists for this yet (e.g. no known Story Mode live-memory address). Listed for roadmap visibility only - never bindable.</summary>
        Unfinished,
    }

    /// <summary>
    /// One catalogued feature a mod-menu option can be bound to. Every Verified entry names the
    /// exact existing ENKISH RTM capability it reuses (BackendReference) - nothing here invents a
    /// new PS4 capability; it only exposes what the rest of this app can already do, through a
    /// menu option. Unfinished entries are kept visible (per the brief) but can never be bound.
    /// </summary>
    public sealed class FeatureActionDefinition
    {
        public string Id { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public FeatureCategory Category { get; init; }
        public FeatureStatus Status { get; init; }
        public string BackendReference { get; init; } = string.Empty;

        /// <summary>Parameter names this action expects when used from an ActionScript step, e.g. "character", "amount".</summary>
        public IReadOnlyList<string> ParameterNames { get; init; } = new List<string>();
    }

    public static class FeatureLibrary
    {
        public static IReadOnlyList<FeatureActionDefinition> All { get; } = new List<FeatureActionDefinition>
        {
            // ---- PLAYER ----
            new()
            {
                Id = "player.setcash",
                Label = "Set character cash",
                Description = "Sets a story character's cash balance in a loaded save.",
                Category = FeatureCategory.Player,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio money editor (offline save, AES-verified format)",
                ParameterNames = new List<string> { "character", "amount" },
            },
            new()
            {
                Id = "player.setstat",
                Label = "Set character ability stat",
                Description = "Sets one of the seven per-character ability stats (stamina, shooting, strength, stealth, flying, driving, lung capacity).",
                Category = FeatureCategory.Player,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio character-stats editor (offline save)",
                ParameterNames = new List<string> { "character", "stat", "value" },
            },
            new()
            {
                Id = "player.outfit",
                Label = "Apply GTA Online outfit",
                Description = "Writes a saved outfit preset to the connected GTA Online process's live memory.",
                Category = FeatureCategory.Player,
                Status = FeatureStatus.Verified,
                BackendReference = "Outfit Studio / GTAOutfits (live memory, requires an active ps4debug connection)",
                ParameterNames = new List<string> { "presetName" },
            },
            new()
            {
                Id = "player.appearance",
                Label = "Edit vehicle-owner-style character appearance",
                Description = "Blocked: this project has no verified live-memory or save-field mapping for Story Mode character body/face appearance - only outfit clothing is supported, and only for GTA Online.",
                Category = FeatureCategory.Player,
                Status = FeatureStatus.Unfinished,
                BackendReference = string.Empty,
            },

            // ---- WEAPONS ----
            new()
            {
                Id = "weapons.give",
                Label = "Give weapon",
                Description = "Adds a weapon to a character's inventory in a loaded save.",
                Category = FeatureCategory.Weapons,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio weapons & inventory editor (offline save)",
                ParameterNames = new List<string> { "character", "weapon" },
            },
            new()
            {
                Id = "weapons.remove",
                Label = "Remove weapon",
                Description = "Removes a weapon from a character's inventory in a loaded save.",
                Category = FeatureCategory.Weapons,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio weapons & inventory editor (offline save)",
                ParameterNames = new List<string> { "character", "weapon" },
            },
            new()
            {
                Id = "weapons.ammo",
                Label = "Set ammo",
                Description = "Sets ammo count for a character's currently selected weapon in a loaded save.",
                Category = FeatureCategory.Weapons,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio weapons & inventory editor (offline save)",
                ParameterNames = new List<string> { "character", "weapon", "amount" },
            },
            new()
            {
                Id = "weapons.fitattachments",
                Label = "Fit all attachments",
                Description = "Marks every known attachment for a weapon as fitted in a loaded save.",
                Category = FeatureCategory.Weapons,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio weapons & inventory editor (offline save)",
                ParameterNames = new List<string> { "character", "weapon" },
            },

            // ---- VEHICLES ----
            new()
            {
                Id = "vehicles.garage.park",
                Label = "Park vehicle in safehouse garage slot",
                Description = "Sets a parking space's stored vehicle in a loaded save.",
                Category = FeatureCategory.Vehicles,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio safehouse garages editor (offline save)",
                ParameterNames = new List<string> { "parkingSpace", "vehicle", "colour" },
            },
            new()
            {
                Id = "vehicles.garage.empty",
                Label = "Empty safehouse garage slot",
                Description = "Clears a parking space in a loaded save.",
                Category = FeatureCategory.Vehicles,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio safehouse garages editor (offline save)",
                ParameterNames = new List<string> { "parkingSpace" },
            },
            new()
            {
                Id = "vehicles.tint",
                Label = "Apply window tint",
                Description = "Sets a parked vehicle's window tint in a loaded save.",
                Category = FeatureCategory.Vehicles,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio safehouse garages editor (offline save)",
                ParameterNames = new List<string> { "parkingSpace", "tint" },
            },
            new()
            {
                Id = "vehicles.hangar.store",
                Label = "Store vehicle in hangar/dock/helipad slot",
                Description = "Sets a hangar, dock or helipad slot's stored vehicle in a loaded save.",
                Category = FeatureCategory.Vehicles,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio hangars/docks/helipads editor (offline save)",
                ParameterNames = new List<string> { "slot", "vehicle", "colour" },
            },
            new()
            {
                Id = "vehicles.spawn.live",
                Label = "Spawn a vehicle near the player in-world",
                Description = "Blocked: this project has no verified Story Mode live-memory address for world vehicle spawning - only offline save-file garage/hangar slots are supported.",
                Category = FeatureCategory.Vehicles,
                Status = FeatureStatus.Unfinished,
                BackendReference = string.Empty,
            },

            // ---- WORLD ----
            new()
            {
                Id = "world.weather",
                Label = "Change weather",
                Description = "Blocked: no verified Story Mode live-memory address for weather state has been found.",
                Category = FeatureCategory.World,
                Status = FeatureStatus.Unfinished,
                BackendReference = string.Empty,
            },
            new()
            {
                Id = "world.time",
                Label = "Set time of day",
                Description = "Blocked: no verified Story Mode live-memory address for the game clock has been found.",
                Category = FeatureCategory.World,
                Status = FeatureStatus.Unfinished,
                BackendReference = string.Empty,
            },
            new()
            {
                Id = "world.teleport",
                Label = "Teleport player",
                Description = "Blocked: no verified Story Mode live-memory address for player world position has been found.",
                Category = FeatureCategory.World,
                Status = FeatureStatus.Unfinished,
                BackendReference = string.Empty,
            },

            // ---- GAMEPLAY ----
            new()
            {
                Id = "gameplay.mission.setstate",
                Label = "Mark mission completed / not completed",
                Description = "Sets a story mission's completion state in a loaded save.",
                Category = FeatureCategory.Gameplay,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio mission progression editor (offline save)",
                ParameterNames = new List<string> { "mission", "completed" },
            },
            new()
            {
                Id = "gameplay.collectible.toggle",
                Label = "Toggle collectible",
                Description = "Sets a collectible item's collected state (or count, for count-only kinds) in a loaded save.",
                Category = FeatureCategory.Gameplay,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio collectibles editor (offline save)",
                ParameterNames = new List<string> { "kind", "item", "value" },
            },
            new()
            {
                Id = "gameplay.business.setowner",
                Label = "Set business owner",
                Description = "Sets ownership of one of the fifteen ownable businesses in a loaded save.",
                Category = FeatureCategory.Gameplay,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio businesses editor (offline save)",
                ParameterNames = new List<string> { "business", "owner" },
            },
            new()
            {
                Id = "gameplay.unlock.toggle",
                Label = "Toggle unlockable content",
                Description = "Toggles Ammu-Nation unlocks, wardrobe items, Director Mode actors or Flight School medals in a loaded save.",
                Category = FeatureCategory.Gameplay,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio unlockable-content editor (offline save)",
                ParameterNames = new List<string> { "kind", "item" },
            },
            new()
            {
                Id = "gameplay.strangerfreak.toggle",
                Label = "Toggle Strangers & Freaks mission completion",
                Description = "Sets a Strangers & Freaks mission's completion state in a loaded save.",
                Category = FeatureCategory.Gameplay,
                Status = FeatureStatus.Verified,
                BackendReference = "Story Mode Studio Strangers & Freaks editor (offline save)",
                ParameterNames = new List<string> { "mission", "completed" },
            },
        };

        public static FeatureActionDefinition? Find(string id)
        {
            foreach (FeatureActionDefinition action in All)
            {
                if (action.Id == id)
                    return action;
            }
            return null;
        }
    }
}
