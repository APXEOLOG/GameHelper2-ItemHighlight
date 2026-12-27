// <copyright file="Rules.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using System.ComponentModel;
    using System.Globalization;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Converters;

    /// <summary>How a mod counts in a rule.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum Need
    {
        /// <summary>The item must have it.</summary>
        Must,

        /// <summary>One of the group of which the item needs at least <see cref="Rule.AtLeast" />.</summary>
        Some,

        /// <summary>The item must not have it.</summary>
        Not,

        /// <summary>Its first number times <see cref="RuleMod.Weight" /> adds to the item's sum, see <see cref="Rule.MinSum" />.</summary>
        Sum,
    }

    /// <summary>An item type: one base, or a whole class ("class:Ring").</summary>
    public sealed class RuleItem
    {
        public const string ClassPrefix = "class:";

        [JsonProperty("id")]
        public string Id = string.Empty;

        /// <summary>The name, for people reading the rule; not used for matching.</summary>
        [JsonProperty("name")]
        public string Name = string.Empty;
    }

    /// <summary>A mod the rule asks for.</summary>
    public sealed class RuleMod
    {
        /// <summary>The game's code for the mod type.</summary>
        [JsonProperty("mod")]
        public string Mod = string.Empty;

        [JsonProperty("need")]
        public Need Need = Need.Must;

        /// <summary>The least each shown number may be, in the text's order; null or missing is anything.</summary>
        [JsonProperty("min", NullValueHandling = NullValueHandling.Ignore)]
        public List<double?>? Min;

        /// <summary>What each point of the mod adds to the sum; only for <see cref="Need.Sum" />.</summary>
        [DefaultValue(1.0)]
        [JsonProperty("weight", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public double Weight = 1;

        /// <summary>The mod's text, for people reading the rule; not used for matching.</summary>
        [JsonProperty("text")]
        public string Text = string.Empty;

        public double? MinOf(int number) => this.Min != null && number < this.Min.Count ? this.Min[number] : null;

        public void SetMin(int number, double? value)
        {
            this.Min ??= new List<double?>();
            while (this.Min.Count <= number) this.Min.Add(null);
            this.Min[number] = value;
            if (this.Min.All(v => v == null)) this.Min = null;
        }
    }

    /// <summary>What to look for and how to mark it.</summary>
    public sealed class Rule
    {
        [JsonProperty("name")]
        public string Name = string.Empty;

        [JsonProperty("on")]
        public bool Enabled = true;

        /// <summary>Border color as "#RRGGBB".</summary>
        [JsonProperty("color")]
        public string Color = "#40E060";

        /// <summary>Short text on the item; may be empty.</summary>
        [JsonProperty("label")]
        public string Label = string.Empty;

        /// <summary>The item types; empty is any.</summary>
        [JsonProperty("items")]
        public List<RuleItem> Items = new();

        /// <summary>The rarities (0 normal, 1 magic, 2 rare, 3 unique); empty is any.</summary>
        [JsonProperty("rarities")]
        public List<int> Rarities = new();

        /// <summary>The most prefixes and suffixes the item may have, to find ones with room left; null is any.</summary>
        [JsonProperty("maxAffixes", NullValueHandling = NullValueHandling.Ignore)]
        public int? MaxAffixes;

        /// <summary>The fewest prefixes and suffixes the item may have; null is any.</summary>
        [JsonProperty("minAffixes", NullValueHandling = NullValueHandling.Ignore)]
        public int? MinAffixes;

        /// <summary>The item must have room for another prefix.</summary>
        [JsonProperty("openPrefix", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool OpenPrefix;

        /// <summary>The item must have room for another suffix.</summary>
        [JsonProperty("openSuffix", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool OpenSuffix;

        /// <summary>
        ///     Why the rule marks an item, shown in its tooltip. <see cref="ModsPlaceholder" /> becomes the mods it was marked for.
        /// </summary>
        [DefaultValue("")]
        [JsonProperty("why", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string Description = string.Empty;

        /// <summary>The least uses a tablet must have left; null is any item.</summary>
        [JsonProperty("minUses", NullValueHandling = NullValueHandling.Ignore)]
        public int? MinUses;

        /// <summary>Only corrupted items, or only ones that aren't; null is any.</summary>
        [JsonProperty("corrupted", NullValueHandling = NullValueHandling.Ignore)]
        public bool? Corrupted;

        /// <summary>The least a waystone's totals may be, by the keys of <see cref="ItemHighlight.Totals.All" />; null is any item.</summary>
        [JsonProperty("totals", NullValueHandling = NullValueHandling.Ignore)]
        public Dictionary<string, int>? MinTotals;

        /// <summary>A heading in the rules list; rules with the same one are shown together.</summary>
        [DefaultValue("")]
        [JsonProperty("group", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string Group = string.Empty;

        /// <summary>
        ///     The orb to show (see <see cref="Marks.Icons" />). Such a rule draws only the icon, and is matched apart
        ///     from the others: an item can have both an icon and a border.
        /// </summary>
        [DefaultValue("")]
        [JsonProperty("icon", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string Icon = string.Empty;

        /// <summary>A price tier (see <see cref="Marks.Tiers" />): its colors are used instead of <see cref="Color" />.</summary>
        [DefaultValue("")]
        [JsonProperty("tier", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string Tier = string.Empty;

        /// <summary>Its text is shown at the bottom right along with the other marks, see <see cref="RuleSet.Tags" />.</summary>
        [DefaultValue(false)]
        [JsonProperty("also", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool Also;

        [JsonProperty("mods")]
        public List<RuleMod> Mods = new();

        /// <summary>How many of the <see cref="Need.Some" /> mods the item needs.</summary>
        [JsonProperty("atLeast")]
        public int AtLeast = 1;

        /// <summary>The least the weighted sum of the <see cref="Need.Sum" /> mods may be.</summary>
        [DefaultValue(0.0)]
        [JsonProperty("minSum", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public double MinSum;

        /// <summary>How its marks are drawn; comes from the filter it is in.</summary>
        [JsonIgnore]
        internal Look Look = Look.Default;

        /// <summary>Stands for the item's weighted sum, in the description or the text on the item.</summary>
        internal const string SumPlaceholder = "{sum}";

        /// <summary>Stands for the item's mods in a description.</summary>
        internal const string ModsPlaceholder = "{mods}";

        /// <summary>Stands for the item's totals that the rule asks for.</summary>
        internal const string TotalsPlaceholder = "{totals}";

        /// <summary>Gets whether it is matched apart from the border and orb rules.</summary>
        [JsonIgnore]
        public bool IsTag => this.Also && this.Icon.Length == 0;

        /// <summary>Gets whether the rule asks for anything; one that doesn't would mark every item.</summary>
        [JsonIgnore]
        public bool IsEmpty => this.Items.Count == 0 && this.Rarities.Count == 0 && this.Mods.Count == 0 && this.MaxAffixes == null &&
                               this.MinAffixes == null && !this.OpenPrefix && !this.OpenSuffix && this.MinUses == null && this.Corrupted == null && this.MinTotals == null;

        /// <summary>Gets what the rule asks for, to know it again when its name, price or colors changed.</summary>
        [JsonIgnore]
        internal string Conditions
        {
            get
            {
                static string Number(double? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                var mods = this.Mods.Select(m => $"{m.Mod}{m.Need}{string.Join('/', m.Min?.Select(Number) ?? Array.Empty<string>())}{(m.Need == Need.Sum ? $"*{Number(m.Weight)}" : string.Empty)}");
                var totals = this.MinTotals?.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => $"{t.Key}{t.Value}") ?? Array.Empty<string>();
                return $"{this.Icon}{(this.Also ? "+" : string.Empty)}|{string.Join(',', this.Rarities)}|{string.Join(',', this.Items.Select(i => i.Id))}|{string.Join(',', mods)}|" +
                       $"{this.AtLeast}|{this.MinAffixes}-{this.MaxAffixes}{(this.OpenPrefix ? "P" : string.Empty)}{(this.OpenSuffix ? "S" : string.Empty)}|{this.MinUses}|{this.Corrupted}|{Number(this.MinSum)}|{string.Join(',', totals)}";
            }
        }

        /// <summary>The text drawn on an item that the rule marks.</summary>
        internal string LabelFor(ItemInfo item) => this.WithSum(this.Label, item);

        /// <summary>The weighted sum of the item's mods.</summary>
        internal double SumOf(ItemInfo item) =>
            this.Mods.Where(m => m.Need == Need.Sum).Sum(m => m.Weight * item.Mods.Where(i => Has(m, i) && i.Numbers.Length > 0).Sum(i => i.Numbers[0]));

        private string WithSum(string text, ItemInfo item) => !text.Contains(SumPlaceholder, StringComparison.Ordinal)
            ? text
            : text.Replace(SumPlaceholder, this.SumOf(item).ToString("0.#", CultureInfo.InvariantCulture), StringComparison.Ordinal);

        /// <summary>The description for an item that the rule marks.</summary>
        internal string DescriptionFor(ItemInfo item, GameData data)
        {
            var text = this.WithSum(this.Description, item);
            if (text.Contains(TotalsPlaceholder, StringComparison.Ordinal))
            {
                var totals = Totals.All.Where(t => this.MinTotals?.ContainsKey(t.Key) == true)
                    .Select(t => $"{t.Name} {item.Totals.GetValueOrDefault(t.Key).ToString("0.#", CultureInfo.InvariantCulture)}%");
                text = text.Replace(TotalsPlaceholder, string.Join(", ", totals), StringComparison.Ordinal);
            }

            if (!text.Contains(ModsPlaceholder, StringComparison.Ordinal)) return text.Trim();

            // A rule's own short name for a mod is better than the game's text, which has places for numbers.
            var names = this.Mods.Where(m => m.Need != Need.Not)
                .Select(m => item.Mods.FirstOrDefault(i => Has(m, i)) is { } mod ? m.Text.Length > 0 && !m.Text.Contains('#') ? m.Text : mod.Text(data) : null)
                .OfType<string>();
            return text.Replace(ModsPlaceholder, string.Join(", ", names), StringComparison.Ordinal).Trim();
        }

        internal bool Matches(ItemInfo item)
        {
            if (this.IsEmpty) return false;
            if (this.Rarities.Count > 0 && !this.Rarities.Contains(item.Rarity)) return false;
            if (this.Items.Count > 0 && !this.Items.Any(i => i.Id == item.Path || i.Id == RuleItem.ClassPrefix + item.ClassId)) return false;
            if (this.Corrupted is { } corrupted && item.Corrupted != corrupted) return false;
            if (this.MinUses is { } uses && !(item.Uses >= uses)) return false;
            if (this.MaxAffixes is { } most && item.Affixes > most) return false;
            if (this.MinAffixes is { } least && item.Affixes < least) return false;
            if (this.MinTotals != null && this.MinTotals.Any(t => item.Totals.GetValueOrDefault(t.Key) < t.Value)) return false;
            if (this.OpenPrefix && !item.HasRoom('P')) return false;
            if (this.OpenSuffix && !item.HasRoom('S')) return false;
            if (this.Mods.Any(m => m.Need == Need.Sum))
            {
                // Without a minimum, any of the mods will do.
                if (!this.Mods.Any(m => m.Need == Need.Sum && item.Mods.Any(i => Has(m, i)))) return false;
                if (this.SumOf(item) < this.MinSum - 0.0005) return false;
            }

            int some = 0, found = 0;
            foreach (var mod in this.Mods)
            {
                var has = item.Mods.Any(m => Has(mod, m));
                if (mod.Need == Need.Must && !has) return false;
                if (mod.Need == Need.Not && has) return false;
                if (mod.Need != Need.Some) continue;
                some++;
                if (has) found++;
            }

            // Asking for more than are listed means all of them.
            return found >= Math.Min(some, Math.Max(1, this.AtLeast));
        }

        private static bool Has(RuleMod wanted, ItemMod mod)
        {
            if (wanted.Mod != mod.TypeId) return false;
            for (var i = 0; i < (wanted.Min?.Count ?? 0); i++)
            {
                // A little slack: some shown numbers are rounded.
                if (wanted.Min![i] is { } min && (i >= mod.Numbers.Length || mod.Numbers[i] < min - 0.0005)) return false;
            }

            return true;
        }
    }

    /// <summary>A mod on an item, with its numbers as the game shows them.</summary>
    /// <param name="IsAffix">Whether it is a prefix or suffix, rather than an implicit or a unique's mod.</param>
    /// <param name="Slot">P or S for a known prefix or suffix, O for anything else.</param>
    internal sealed record ItemMod(string Id, string TypeId, double[] Numbers, bool IsAffix, char Slot = 'O')
    {
        /// <summary>Makes the mod from the values the game stores.</summary>
        /// <param name="id">The mod's id.</param>
        /// <param name="gameType">Its type as read from the game, for mods the list doesn't have.</param>
        /// <param name="values">Its stored values.</param>
        /// <param name="data">The mod list.</param>
        /// <param name="isExplicit">Whether it is one of the item's explicit mods; decides for mods the list doesn't have.</param>
        public static ItemMod From(string id, string gameType, IReadOnlyList<int> values, GameData data, bool isExplicit = false) =>
            data.Mods.TryGetValue(id, out var info)
                ? new ItemMod(id, info.TypeId, info.Rolls.Select(r => r.Stat < values.Count ? Math.Round(values[r.Stat] * r.Scale, 2) : 0).ToArray(), info.Slot is 'P' or 'S', info.Slot)
                : new ItemMod(id, gameType, values.Select(v => (double)v).ToArray(), isExplicit);

        /// <summary>The mod's text with this item's numbers.</summary>
        public string Text(GameData data)
        {
            var parts = data.TextOf(this.TypeId).Split('#');
            var text = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                text += (i <= this.Numbers.Length ? this.Numbers[i - 1].ToString("0.##", CultureInfo.InvariantCulture) : "#") + parts[i];
            }

            return text;
        }
    }

    /// <summary>An item as the rules see it.</summary>
    internal sealed record ItemInfo(string Path, string Name, string ClassId, int Rarity, IReadOnlyList<ItemMod> Mods, bool Corrupted = false)
    {
        /// <summary>Gets a waystone's totals by their keys; empty for other items.</summary>
        public IReadOnlyDictionary<string, double> Totals { get; init; } = new Dictionary<string, double>();

        /// <summary>Gets how many prefixes and suffixes it has.</summary>
        public int Affixes => this.Mods.Count(m => m.IsAffix);

        /// <summary>Gets the uses a tablet has left; null for other items.</summary>
        public int? Uses =>
            this.Mods.FirstOrDefault(m => m.TypeId.StartsWith("TowerAdd", StringComparison.Ordinal) && m.TypeId.EndsWith("ToMaps", StringComparison.Ordinal)) is { Numbers.Length: > 0 } mod
                ? (int)mod.Numbers[0]
                : null;

        /// <summary>The item with its totals worked out, if it is a waystone.</summary>
        public ItemInfo WithTotals(GameData data) =>
            this.ClassId != "Map" ? this : this with { Totals = ItemHighlight.Totals.All.ToDictionary(t => t.Key, t => ItemHighlight.Totals.Of(this, t.Key, data)) };

        /// <summary>Whether another prefix ('P') or suffix ('S') fits. An unknown affix could be either, so it takes both places.</summary>
        public bool HasRoom(char slot)
        {
            var most = this.Rarity switch
            {
                0 or 1 => 1,
                2 => this.ClassId is "TowerAugmentation" or "Jewel" ? 2 : 3,
                _ => 0,
            };
            return this.Mods.Count(m => m.IsAffix && (m.Slot == slot || m.Slot is not ('P' or 'S'))) < most;
        }
    }

    /// <summary>Rules made by a program, to replace the ones it made before.</summary>
    internal sealed class RuleImport
    {
        /// <summary>The group the rules go to; everything in it and in its parts ("Tablets: Abyss") is replaced.</summary>
        [JsonProperty("group")]
        public string Group = string.Empty;

        /// <summary>Names of rules without a group that these take the place of.</summary>
        [JsonProperty("replaces")]
        public List<string>? Replaces = null;

        [JsonProperty("rules")]
        public List<Rule>? Rules = null;
    }

    /// <summary>The rules, in order: the first that matches an item marks it.</summary>
    internal static class RuleSet
    {
        private const int MaxTags = 2;

        /// <summary>The first rule that fits, among those that show an orb icon or among those that don't.</summary>
        public static Rule? FirstMatch(IEnumerable<Rule> rules, ItemInfo item, bool icon = false) =>
            rules.FirstOrDefault(r => r.Enabled && !r.IsTag && (r.Icon.Length > 0) == icon && r.Matches(item));

        /// <summary>
        ///     The rules whose text is shown along with the other marks, at most <see cref="MaxTags" />. One that only asks
        ///     for less of the same totals than a rule before it says nothing new, and is left out.
        /// </summary>
        public static List<Rule> Tags(IEnumerable<Rule> rules, ItemInfo item)
        {
            var found = new List<Rule>();
            foreach (var rule in rules)
            {
                if (!rule.Enabled || !rule.IsTag || !rule.Matches(item) || found.Exists(f => IsLooser(rule, f))) continue;
                found.Add(rule);
                if (found.Count == MaxTags) break;
            }

            return found;
        }

        private static bool IsLooser(Rule rule, Rule than) => rule.MinTotals != null && than.MinTotals != null && rule.Mods.Count == 0 &&
            rule.MinTotals.All(t => than.MinTotals.GetValueOrDefault(t.Key) >= t.Value);

        /// <summary>The rules with an import (<see cref="RuleImport" />) worked in; null when the text isn't one.</summary>
        public static List<Rule>? WithImport(List<Rule> rules, string text)
        {
            RuleImport? import;
            try
            {
                import = JsonConvert.DeserializeObject<RuleImport>(text);
            }
            catch (JsonException)
            {
                return null;
            }

            if (import?.Rules is not { Count: > 0 } || string.IsNullOrEmpty(import.Group)) return null;
            if (FromText(JsonConvert.SerializeObject(import.Rules)) is not { Count: > 0 } added) return null;
            bool InGroup(Rule r) => r.Group == import.Group || r.Group.StartsWith(import.Group + ":", StringComparison.Ordinal);
            bool IsOld(Rule r) => InGroup(r) || (r.Group.Length == 0 && import.Replaces?.Contains(r.Name) == true);

            // What was switched off by hand stays off.
            var off = rules.Where(r => InGroup(r) && !r.Enabled).Select(r => r.Conditions).ToHashSet(StringComparer.Ordinal);
            foreach (var rule in added)
            {
                if (!InGroup(rule)) rule.Group = import.Group;
                if (off.Contains(rule.Conditions)) rule.Enabled = false;
            }

            var place = Math.Max(0, rules.FindIndex(IsOld));
            var result = rules.Where(r => !IsOld(r)).ToList();
            result.InsertRange(place, added);
            return result;
        }

        public static string ToText(IEnumerable<Rule> rules) => JsonConvert.SerializeObject(rules, Formatting.Indented);

        /// <summary>Reads one rule or a list of them; null when the text is neither.</summary>
        public static List<Rule>? FromText(string? text)
        {
            text = text?.Trim();
            if (string.IsNullOrEmpty(text) || text[0] is not ('[' or '{')) return null;
            try
            {
                var rules = JsonConvert.DeserializeObject<List<Rule?>>(text[0] == '{' ? $"[{text}]" : text);
                if (rules == null) return null;
                foreach (var rule in rules.OfType<Rule>())
                {
                    rule.Name ??= string.Empty;
                    rule.Label ??= string.Empty;
                    rule.Color ??= "#40E060";
                    rule.Group ??= string.Empty;
                    rule.Icon ??= string.Empty;
                    rule.Tier ??= string.Empty;
                    rule.Description ??= string.Empty;
                    rule.Items = (rule.Items ?? new List<RuleItem>()).Where(i => !string.IsNullOrEmpty(i?.Id)).ToList();
                    rule.Rarities ??= new List<int>();
                    if (rule.MinTotals is { Count: 0 }) rule.MinTotals = null;
                    rule.Mods = (rule.Mods ?? new List<RuleMod>()).Where(m => !string.IsNullOrEmpty(m?.Mod)).ToList();
                    foreach (var item in rule.Items) item.Name ??= item.Id;
                    foreach (var mod in rule.Mods) mod.Text ??= string.Empty;
                }

                var read = rules.OfType<Rule>().Where(r => !r.IsEmpty || r.Name.Length > 0).ToList();
                return read.Count > 0 || text[0] == '[' ? read : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>A rule that asks for this item's type and its prefixes and suffixes, whatever they rolled.</summary>
        public static Rule FromItem(ItemInfo item, GameData data)
        {
            var rule = new Rule { Name = item.Name, Items = { new RuleItem { Id = item.Path, Name = item.Name } } };
            foreach (var mod in item.Mods)
            {
                if (data.Mods.TryGetValue(mod.Id, out var info) && info.Slot == 'O' && item.Rarity != 3) continue;
                if (rule.Mods.Any(m => m.Mod == mod.TypeId)) continue;
                rule.Mods.Add(new RuleMod { Mod = mod.TypeId, Text = data.TextOf(mod.TypeId) });
            }

            return rule;
        }

        /// <summary>The rules a new user starts with.</summary>
        public static List<Rule> Starter(GameData data)
        {
            RuleMod Mod(string type, Need need) => new() { Mod = type, Need = need, Text = data.TextOf(type) };
            List<RuleItem> Irradiated() => new() { new RuleItem { Id = "Metadata/Items/TowerAugment/GenericAugment", Name = "Irradiated Tablet" } };
            return new List<Rule>
            {
                new()
                {
                    Name = "Irradiated: extra modifier",
                    Color = "#FF3030",
                    Items = Irradiated(),
                    Mods = { Mod("MapAdditionalModifier", Need.Must) },
                },
                new()
                {
                    Name = "Irradiated: good combo",
                    Color = "#40E060",
                    Items = Irradiated(),
                    Mods =
                    {
                        Mod("MapMonsterEffectiveness", Need.Must),
                        Mod("MapDroppedItemRarityIncrease", Need.Some),
                        Mod("MapRarePackIncrease", Need.Some),
                    },
                },
                new()
                {
                    Name = "Irradiated: crafting base",
                    Color = "#60C8FF",
                    Items = Irradiated(),
                    Rarities = { 1, 2 },
                    MaxAffixes = 3,
                    Mods =
                    {
                        Mod("MapMonsterEffectiveness", Need.Some),
                        Mod("MapDroppedItemRarityIncrease", Need.Some),
                        Mod("MapRarePackIncrease", Need.Some),
                    },
                },
            };
        }
    }
}
