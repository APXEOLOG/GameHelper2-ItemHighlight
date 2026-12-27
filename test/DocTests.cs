// Checks docs/FILTERS.md against the plugin: its examples, its list of fields, and what it says about matching.
// Run in this folder: dotnet run -c Release -- docs
using System.Reflection;
using System.Text.RegularExpressions;
using ItemHighlight;
using Newtonsoft.Json;

internal static class DocTests
{
    public static int Run()
    {
        var bad = 0; void Check(string what, object? got, object? want) { var ok = Equals(got, want); if (!ok) bad++; Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}: {got ?? "-"}{(ok ? "" : $" (wanted {want ?? "-"})")}"); }
        var docs = Path.GetFullPath("../docs"); var text = File.ReadAllText(Path.Join(docs, "FILTERS.md")); var data = GameData.LoadBuiltIn();
        var rules = new Dictionary<string, Rule>();
        foreach (Match m in Regex.Matches(text, "```json\n(.*?)```", RegexOptions.Singleline))
        {
            var json = m.Groups[1].Value; var file = FilterFile.Parse(json.Contains("\"rules\"") ? json : $"{{\"rules\":[{json}]}}", "x"); var rule = file.Rules[0]; rules[rule.Name] = rule;
            Check(rule.Name, $"{file.Rules.Count}+{file.Skipped}", "1+0");
            foreach (var i in rule.Items) Check("   item " + i.Id, data.Bases.ContainsKey(i.Id) || data.Bases.Values.Any(b => "class:" + b.ClassId == i.Id), true);
            var pool = data.PoolOf(data.BasesOf(rule.Items)); foreach (var mod in rule.Mods) { Check("   mod " + mod.Mod, data.Types.ContainsKey(mod.Mod) && pool.Contains(mod.Mod), true); var r = data.RangesOf(mod.Mod); for (var i = 0; i < (mod.Min?.Count ?? 0); i++) Check($"   {mod.Min![i]} can be rolled", mod.Min[i] == null || mod.Min[i] <= r[i].Max, true); }
        }

        // Every field is described, and nothing else is.
        string Section(string from, string to) { var a = text.IndexOf("\n" + from + "\n"); return text[a..text.IndexOf("\n" + to + "\n", a)]; }
        IEnumerable<string> Fields(Type t) => t.GetFields().Select(f => f.GetCustomAttribute<JsonPropertyAttribute>()?.PropertyName).OfType<string>().Order();
        IEnumerable<string> Listed(string s) => Regex.Matches(s, @"^\| `(\w+)` \|", RegexOptions.Multiline).Select(m => m.Groups[1].Value).Order();
        Check("rule fields", string.Join(",", Listed(Section("## Rules", "## Mods"))), string.Join(",", Fields(typeof(Rule))));
        Check("mod fields", string.Join(",", Listed(Section("## Mods", "## Waystone totals")).Except(Enum.GetNames<Need>())), string.Join(",", Fields(typeof(RuleMod))));
        Check("needs", string.Join(",", Listed(Section("## Mods", "## Waystone totals")).Intersect(Enum.GetNames<Need>())), string.Join(",", Enum.GetNames<Need>().Order()));
        Check("totals", string.Join(",", Listed(Section("## Waystone totals", "## What is drawn"))), string.Join(",", Totals.All.Select(t => t.Key).Order()));
        Check("look fields", string.Join(",", Listed(Section("### The look", "## Finding ids"))), string.Join(",", Fields(typeof(Look))));
        foreach (var i in Marks.Icons) Check("orb " + i, text.Contains($"`{i}`"), true);
        foreach (Match link in Regex.Matches(text, @"\]\(#([\w-]+)\)")) { var id = link.Groups[1].Value; if (!Regex.Matches(text, @"^#+ (.+)$", RegexOptions.Multiline).Any(h => Regex.Replace(h.Groups[1].Value.Trim().ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-') == id)) Check("link #" + id, "missing", "there"); }

        // What it says about matching.
        const string ring = "Metadata/Items/Rings/FourRing6"; ItemMod Mod(string type, char slot, params double[] n) => new(type, type, n, slot is 'P' or 'S', slot);
        ItemInfo Item(string cls, int rarity, bool corrupted, params ItemMod[] mods) => new ItemInfo(cls == "Ring" ? ring : "x", "x", cls, rarity, mods, corrupted);
        bool Fits(string rule, ItemInfo item) => FilterFile.Parse($"[{rule}]", "x").Rules[0].Matches(item); ItemMod life = Mod("IncreasedLife", 'P', 80), fire = Mod("FireResistance", 'S', 35), imp = Mod("Implicit", 'O', 5), cor = Mod("Corrupted", 'C', 5);
        var small = rules["Life and a resistance"]; Check("small filter: fits", small.Matches(Item("Ring", 2, false, life, fire)), true); Check("small filter: no resistance", small.Matches(Item("Ring", 2, false, life)), false); Check("small filter: magic", small.Matches(Item("Ring", 1, false, life, fire)), false);
        Check("implicit and corrupted mods aren't affixes", Item("Ring", 2, true, life, imp, cor).Affixes, 1); Check("normal has room", Fits("""{"openPrefix":true}""", Item("Ring", 0, false)), true); Check("unique has no room", Fits("""{"openPrefix":true}""", Item("Ring", 3, false)), false);
        Check("rare tablet has two", $"{Item("TowerAugmentation", 2, false, life, life).HasRoom('P')} {Item("Jewel", 2, false, life, life).HasRoom('P')} {Item("Ring", 2, false, life, life).HasRoom('P')}", "False False True");
        Check("Not with a minimum", $"{Fits("""{"rarities":[2],"mods":[{"mod":"IncreasedLife","need":"Not","min":[90]}]}""", Item("Ring", 2, false, life))} {Fits("""{"rarities":[2],"mods":[{"mod":"IncreasedLife","need":"Not","min":[70]}]}""", Item("Ring", 2, false, life))}", "True False");
        Check("null in min", Fits("""{"mods":[{"mod":"D","min":[10,null]}]}""", Item("Ring", 2, false, Mod("D", 'P', 12, 1))), true); Check("negative sum without minSum", Fits("""{"mods":[{"mod":"IncreasedLife","need":"Sum","weight":-1}]}""", Item("Ring", 2, false, life)), false);
        Check("sum with none of its mods", Fits("""{"mods":[{"mod":"X","need":"Sum"}]}""", Item("Ring", 2, false, life)), false); Check("no condition", FilterFile.Parse("""[{"name":"a","rarities":[2]},{"name":"b"}]""", "x").Skipped, 1); Check("minUses on a ring", Fits("""{"minUses":1}""", Item("Ring", 2, false, life)), false);
        var sum = rules["Resistances 80+"]; var good = Item("Ring", 2, false, fire, Mod("AllResistances", 'S', 16)); Check("weighted sum and its label", $"{sum.Matches(good)} {sum.LabelFor(good)}", "True 83");
        Check("a wrong id is no error", FilterFile.Parse("""[{"mods":[{"mod":"NoSuchMod"}]}]""", "x").Skipped, 0); Check("id that misleads", data.TextOf("RitualRareMonsters").Contains("Magic"), true); Check("tiers 1 to 16", Enumerable.Range(1, 16).All(n => data.Bases.ContainsKey($"Metadata/Items/Maps/MapKeyTier{n}")), true);
        foreach (var (name, known) in new[] { ("mods.tsv", data.Types.Keys.ToHashSet()), ("other-mods.tsv", data.Types.Keys.ToHashSet()), ("items.tsv", data.Bases.Keys.ToHashSet()) }) { var ids = File.ReadLines(Path.Join(docs, name)).Skip(1).Select(l => l.Split('\t')[0]).ToList(); Check($"{name}: {ids.Count} ids known", ids.All(known.Contains), true); }
        Check("all mods are listed", File.ReadLines(Path.Join(docs, "mods.tsv")).Concat(File.ReadLines(Path.Join(docs, "other-mods.tsv"))).Count() - 2, data.Types.Count);
        Console.WriteLine(bad == 0 ? "ALL PASSED" : $"{bad} FAILED"); return bad;
    }
}
