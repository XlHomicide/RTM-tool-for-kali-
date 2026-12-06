using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AriseOutfitRtm.Core.Outfits
{
    /// <summary>
    /// Ported from Arise RTM's Apparel/OutfitImport.cs. Keeps the exact same text
    /// format ("name = ...", "top = draw/tex", ...) so outfits stay interchangeable
    /// with the original Windows tool and with outfit_example.txt.
    /// </summary>
    public static class OutfitImport
    {
        public struct DrawTex
        {
            public int Draw;
            public int Tex;
        }

        public sealed class ImportedOutfit
        {
            public string? Name;
            public readonly Dictionary<string, DrawTex> Parts = new Dictionary<string, DrawTex>();
        }

        private static readonly Dictionary<string, string> KeyAliases = new Dictionary<string, string>
        {
            { "top", "top" },
            { "undershirt", "undershirt" },
            { "legs", "legs" },
            { "feet", "feet" }, { "shoes", "feet" },
            { "accessories", "accessories" }, { "misc", "accessories" },
            { "bags", "bags" }, { "bag", "bags" },
            { "mask", "mask" },
            { "gloves", "gloves" }, { "torso", "gloves" },
            { "decals", "decals" },
            { "armor", "armor" },
            { "hair", "hair" },
            { "hats", "hats" }, { "hat", "hats" },
            { "glasses", "glasses" },
            { "ears", "ears" }, { "earrings", "ears" },
            { "watches", "watches" }, { "watch", "watches" },
            { "bracelets", "bracelets" }, { "bracelet", "bracelets" },
        };

        private static readonly string[] CanonicalOrder =
        {
            "top", "undershirt", "legs", "feet", "accessories", "bags", "mask",
            "gloves", "decals", "armor", "hair", "hats", "glasses", "ears", "watches", "bracelets",
        };

        private static readonly Regex KeyPattern = new Regex(
            "(" + string.Join("|", KeyAliases.Keys.Concat(new[] { "name" })
                .OrderByDescending(k => k.Length).Select(Regex.Escape)) + @")\s*=",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool TryParse(string text, out ImportedOutfit outfit, out string? error)
        {
            outfit = new ImportedOutfit();
            error = null;

            if (string.IsNullOrWhiteSpace(text))
            {
                error = "Nothing to import.";
                return false;
            }

            MatchCollection matches = KeyPattern.Matches(text);
            if (matches.Count == 0)
            {
                error = "No 'field = value' pairs found.";
                return false;
            }

            for (int i = 0; i < matches.Count; i++)
            {
                Match m = matches[i];
                int start = m.Index + m.Length;
                int end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
                string value = text.Substring(start, end - start);
                string key = m.Groups[1].Value.ToLowerInvariant();

                if (key == "name")
                {
                    int lineEnd = value.IndexOfAny(new[] { '\r', '\n' });
                    if (lineEnd >= 0)
                        value = value.Substring(0, lineEnd);

                    outfit.Name = value.Trim();
                    if (outfit.Name.Length == 0)
                    {
                        error = "The name is empty.";
                        return false;
                    }
                    continue;
                }

                value = value.Trim();
                if (!TryParseDrawTex(value, out DrawTex part))
                {
                    error = $"'{key}' must be 'draw/texture' (e.g. 7/0), found '{value}'.";
                    return false;
                }

                outfit.Parts[KeyAliases[key]] = part;
            }

            return true;
        }

        private static bool TryParseDrawTex(string value, out DrawTex part)
        {
            part = new DrawTex();
            string[] pieces = value.Split('/');
            if (pieces.Length != 2)
                return false;

            return int.TryParse(pieces[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out part.Draw)
                && int.TryParse(pieces[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out part.Tex);
        }

        public static string Format(ImportedOutfit outfit)
        {
            StringBuilder sb = new StringBuilder();
            if (outfit.Name != null)
                sb.Append("name = ").Append(outfit.Name).Append('\n');

            foreach (string key in CanonicalOrder)
            {
                if (outfit.Parts.TryGetValue(key, out DrawTex part))
                    sb.Append(key).Append(" = ").Append(part.Draw).Append('/').Append(part.Tex).Append('\n');
            }

            return sb.ToString().TrimEnd();
        }

        /// <summary>Builds the full export text for a live outfit (all 16 components), for "Export to file".</summary>
        public static string FormatFull(string? name, GTAOutfits.OutfitComponents c)
        {
            ImportedOutfit outfit = new ImportedOutfit { Name = name };
            outfit.Parts["top"] = new DrawTex { Draw = c.Top, Tex = c.TopTex };
            outfit.Parts["undershirt"] = new DrawTex { Draw = c.Undershirt, Tex = c.UndershirtTex };
            outfit.Parts["legs"] = new DrawTex { Draw = c.Legs, Tex = c.LegsTex };
            outfit.Parts["feet"] = new DrawTex { Draw = c.Shoes, Tex = c.ShoesTex };
            outfit.Parts["accessories"] = new DrawTex { Draw = c.Misc, Tex = c.MiscTex };
            outfit.Parts["bags"] = new DrawTex { Draw = c.Bag, Tex = c.BagTex };
            outfit.Parts["mask"] = new DrawTex { Draw = c.Mask, Tex = c.MaskTex };
            outfit.Parts["gloves"] = new DrawTex { Draw = c.Gloves, Tex = c.GlovesTex };
            outfit.Parts["decals"] = new DrawTex { Draw = c.Decals, Tex = c.DecalsTex };
            outfit.Parts["armor"] = new DrawTex { Draw = c.Armor, Tex = c.ArmorTex };
            outfit.Parts["hair"] = new DrawTex { Draw = c.Hair, Tex = c.HairTex };
            outfit.Parts["hats"] = new DrawTex { Draw = c.Hat, Tex = c.HatTex };
            outfit.Parts["glasses"] = new DrawTex { Draw = c.Glasses, Tex = c.GlassesTex };
            outfit.Parts["ears"] = new DrawTex { Draw = c.Earring, Tex = c.EarringTex };
            outfit.Parts["watches"] = new DrawTex { Draw = c.Watches, Tex = c.WatchesTex };
            outfit.Parts["bracelets"] = new DrawTex { Draw = c.Bracelets, Tex = c.BraceletsTex };
            return Format(outfit);
        }

        public static GTAOutfits.OutfitComponents ApplyTo(ImportedOutfit outfit, GTAOutfits.OutfitComponents c)
        {
            foreach (KeyValuePair<string, DrawTex> entry in outfit.Parts)
            {
                int d = entry.Value.Draw;
                int t = entry.Value.Tex;
                switch (entry.Key)
                {
                    case "top": c.Top = d; c.TopTex = t; break;
                    case "undershirt": c.Undershirt = d; c.UndershirtTex = t; break;
                    case "legs": c.Legs = d; c.LegsTex = t; break;
                    case "feet": c.Shoes = d; c.ShoesTex = t; break;
                    case "accessories": c.Misc = d; c.MiscTex = t; break;
                    case "bags": c.Bag = d; c.BagTex = t; break;
                    case "mask": c.Mask = d; c.MaskTex = t; break;
                    case "gloves": c.Gloves = d; c.GlovesTex = t; break;
                    case "decals": c.Decals = d; c.DecalsTex = t; break;
                    case "armor": c.Armor = d; c.ArmorTex = t; break;
                    case "hair": c.Hair = d; c.HairTex = t; break;
                    case "hats": c.Hat = d; c.HatTex = t; break;
                    case "glasses": c.Glasses = d; c.GlassesTex = t; break;
                    case "ears": c.Earring = d; c.EarringTex = t; break;
                    case "watches": c.Watches = d; c.WatchesTex = t; break;
                    case "bracelets": c.Bracelets = d; c.BraceletsTex = t; break;
                }
            }
            return c;
        }

        // A flat DTO (rather than reusing ImportedOutfit's Parts dictionary) so
        // every one of the 16 components - including -1 values - round-trips
        // through JSON explicitly, with no dictionary lookup that could silently
        // omit a field.
        private sealed class OutfitJsonDto
        {
            public string? Name { get; set; }
            public int Top { get; set; } public int TopTex { get; set; }
            public int Undershirt { get; set; } public int UndershirtTex { get; set; }
            public int Legs { get; set; } public int LegsTex { get; set; }
            public int Shoes { get; set; } public int ShoesTex { get; set; }
            public int Misc { get; set; } public int MiscTex { get; set; }
            public int Bag { get; set; } public int BagTex { get; set; }
            public int Mask { get; set; } public int MaskTex { get; set; }
            public int Gloves { get; set; } public int GlovesTex { get; set; }
            public int Decals { get; set; } public int DecalsTex { get; set; }
            public int Armor { get; set; } public int ArmorTex { get; set; }
            public int Hair { get; set; } public int HairTex { get; set; }
            public int Hat { get; set; } public int HatTex { get; set; }
            public int Glasses { get; set; } public int GlassesTex { get; set; }
            public int Earring { get; set; } public int EarringTex { get; set; }
            public int Watches { get; set; } public int WatchesTex { get; set; }
            public int Bracelets { get; set; } public int BraceletsTex { get; set; }
        }

        /// <summary>JSON equivalent of FormatFull - same 16 components + name, same -1 support.</summary>
        public static string ToJsonFull(string? name, GTAOutfits.OutfitComponents c)
        {
            OutfitJsonDto dto = new OutfitJsonDto
            {
                Name = name,
                Top = c.Top, TopTex = c.TopTex, Undershirt = c.Undershirt, UndershirtTex = c.UndershirtTex,
                Legs = c.Legs, LegsTex = c.LegsTex, Shoes = c.Shoes, ShoesTex = c.ShoesTex,
                Misc = c.Misc, MiscTex = c.MiscTex, Bag = c.Bag, BagTex = c.BagTex,
                Mask = c.Mask, MaskTex = c.MaskTex, Gloves = c.Gloves, GlovesTex = c.GlovesTex,
                Decals = c.Decals, DecalsTex = c.DecalsTex, Armor = c.Armor, ArmorTex = c.ArmorTex,
                Hair = c.Hair, HairTex = c.HairTex, Hat = c.Hat, HatTex = c.HatTex,
                Glasses = c.Glasses, GlassesTex = c.GlassesTex, Earring = c.Earring, EarringTex = c.EarringTex,
                Watches = c.Watches, WatchesTex = c.WatchesTex, Bracelets = c.Bracelets, BraceletsTex = c.BraceletsTex,
            };
            return JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
        }

        /// <summary>JSON equivalent of TryParse+ApplyTo combined - parses a full 16-component outfit in one step.</summary>
        public static bool TryParseJsonFull(string json, out string? name, out GTAOutfits.OutfitComponents components, out string? error)
        {
            name = null;
            components = default;
            error = null;

            OutfitJsonDto? dto;
            try
            {
                dto = JsonSerializer.Deserialize<OutfitJsonDto>(json);
            }
            catch (JsonException ex)
            {
                error = ex.Message;
                return false;
            }

            if (dto == null)
            {
                error = "Empty or invalid JSON.";
                return false;
            }

            name = dto.Name;
            components = new GTAOutfits.OutfitComponents
            {
                Top = dto.Top, TopTex = dto.TopTex, Undershirt = dto.Undershirt, UndershirtTex = dto.UndershirtTex,
                Legs = dto.Legs, LegsTex = dto.LegsTex, Shoes = dto.Shoes, ShoesTex = dto.ShoesTex,
                Misc = dto.Misc, MiscTex = dto.MiscTex, Bag = dto.Bag, BagTex = dto.BagTex,
                Mask = dto.Mask, MaskTex = dto.MaskTex, Gloves = dto.Gloves, GlovesTex = dto.GlovesTex,
                Decals = dto.Decals, DecalsTex = dto.DecalsTex, Armor = dto.Armor, ArmorTex = dto.ArmorTex,
                Hair = dto.Hair, HairTex = dto.HairTex, Hat = dto.Hat, HatTex = dto.HatTex,
                Glasses = dto.Glasses, GlassesTex = dto.GlassesTex, Earring = dto.Earring, EarringTex = dto.EarringTex,
                Watches = dto.Watches, WatchesTex = dto.WatchesTex, Bracelets = dto.Bracelets, BraceletsTex = dto.BraceletsTex,
            };
            return true;
        }
    }
}
