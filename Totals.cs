// <copyright file="Totals.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    /// <summary>
    ///     The bonuses a waystone shows at its top, such as "Monster Rarity: +41%". Each is the sum of what its mods
    ///     grant; the game keeps that in the mods, as lines it doesn't show ("#% more Pack size").
    /// </summary>
    internal static class Totals
    {
        /// <summary>The keys used in rules, the names the game shows, and the line of a mod that adds to it.</summary>
        public static readonly (string Key, string Name, string Line)[] All =
        {
            ("eff", "Monster Effectiveness", "Monsters have #% more Effectiveness"),
            ("mrar", "Monster Rarity", "#% more Magic and Rare Monsters"),
            ("iir", "Item Rarity", "#% more Rarity of Items found in this Area"),
            ("pack", "Pack Size", "#% more Pack size"),
            ("drop", "Waystone Drop Chance", "#% more Waystones found in Area"),
        };

        /// <summary>Adds up one bonus over the item's mods.</summary>
        public static double Of(ItemInfo item, string key, GameData data)
        {
            var line = Array.Find(All, t => t.Key == key).Line;
            return line == null ? 0 : item.Mods.Sum(m => Granted(m, line, data));
        }

        private static double Granted(ItemMod mod, string line, GameData data)
        {
            var number = data.NumberOf(mod.TypeId, line);
            return number >= 0 && number < mod.Numbers.Length ? mod.Numbers[number] : 0;
        }
    }
}
