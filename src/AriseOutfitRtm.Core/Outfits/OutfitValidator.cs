using System;
using System.Collections.Generic;
using System.Text;

namespace AriseOutfitRtm.Core.Outfits
{
    /// <summary>
    /// Validates outfit values before they are written to the game. The original
    /// Arise RTM tool only guards the name length (31 bytes, enforced in
    /// Ui/OutfitsPanel.cs) and otherwise writes whatever integers are typed in.
    /// This adds a conservative sanity range for draw/texture indices on top of
    /// that, since nothing in the source repositories documents the real max
    /// draw/texture index per component (that table lives in the game's own
    /// clothing data, not in this tool), to catch obvious typos (huge numbers,
    /// negative texture indices) before a write is attempted. It does not,
    /// and cannot, know whether a given draw/texture pair is "a real piece of
    /// clothing" in-game - only the game does.
    /// </summary>
    public static class OutfitValidator
    {
        public const int MaxOutfitNameBytes = 31;

        /// <summary>-1 means "no item" for a component; the game does not use larger negative values.</summary>
        public const int MinDrawIndex = -1;

        /// <summary>Generous upper bound: no shipped GTA Online clothing component is anywhere near this high.</summary>
        public const int MaxDrawIndex = 1024;

        /// <summary>-1 is also valid for texture: it pairs with a -1 draw index to mean "no item" and is otherwise passed through unchanged.</summary>
        public const int MinTexIndex = -1;
        public const int MaxTexIndex = 64;

        public static bool IsNameValid(string name, out string? error)
        {
            error = null;
            int bytes = Encoding.UTF8.GetByteCount(name ?? string.Empty);
            if (bytes > MaxOutfitNameBytes)
            {
                error = $"Name too long: {bytes}/{MaxOutfitNameBytes} bytes.";
                return false;
            }
            return true;
        }

        public static bool IsDrawTexValid(string component, int draw, int tex, out string? error)
        {
            error = null;
            if (draw < MinDrawIndex || draw > MaxDrawIndex)
            {
                error = $"{component}: draw index {draw} is out of the expected range ({MinDrawIndex}..{MaxDrawIndex}).";
                return false;
            }
            if (tex < MinTexIndex || tex > MaxTexIndex)
            {
                error = $"{component}: texture index {tex} is out of the expected range ({MinTexIndex}..{MaxTexIndex}).";
                return false;
            }
            return true;
        }

        /// <summary>Validates every field of a full component set; returns all problems found (empty = valid).</summary>
        public static List<string> Validate(GTAOutfits.OutfitComponents c)
        {
            List<string> errors = new List<string>();
            void Check(string name, int draw, int tex)
            {
                if (!IsDrawTexValid(name, draw, tex, out string? error) && error != null)
                    errors.Add(error);
            }

            Check("Mask", c.Mask, c.MaskTex);
            Check("Hair", c.Hair, c.HairTex);
            Check("Gloves", c.Gloves, c.GlovesTex);
            Check("Legs", c.Legs, c.LegsTex);
            Check("Bag", c.Bag, c.BagTex);
            Check("Shoes", c.Shoes, c.ShoesTex);
            Check("Misc", c.Misc, c.MiscTex);
            Check("Undershirt", c.Undershirt, c.UndershirtTex);
            Check("Armor", c.Armor, c.ArmorTex);
            Check("Decals", c.Decals, c.DecalsTex);
            Check("Top", c.Top, c.TopTex);
            Check("Hat", c.Hat, c.HatTex);
            Check("Glasses", c.Glasses, c.GlassesTex);
            Check("Earring", c.Earring, c.EarringTex);
            Check("Watches", c.Watches, c.WatchesTex);
            Check("Bracelets", c.Bracelets, c.BraceletsTex);
            return errors;
        }
    }
}
