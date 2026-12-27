// Checks the rules against sample tablets and real trade listings, then draws sample cells into marks.png. No game or overlay involved.
// Run in this folder: dotnet run -c Release -- <import.json> [<snapshot folder>]
using System.Drawing; using System.Numerics; using System.Reflection; using System.Text.RegularExpressions; using ImGuiNET; using ItemHighlight; using Newtonsoft.Json.Linq;
if (args.Length > 0 && args[0] == "filters") return FilterTests.Run(args[1..]);
if (args.Length > 0 && args[0] == "docs") return DocTests.Run();
const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
var data = GameData.LoadBuiltIn(); var bad = 0; var unreadStone = new Dictionary<string, int>();
var stoneTypes = data.Mods.Where(m => m.Value.Slot is 'P' or 'S' && data.TextOf(m.Value.TypeId).Contains("more Waystones found in Area")).GroupBy(m => Regex.Replace(data.TextOf(m.Value.TypeId).Split(" / ")[0], @"[+-]?#", "#")).ToDictionary(g => g.Key, g => g.Last().Key);
void Check(string what, object? got, object? want) { var ok = Equals(got, want); if (!ok) bad++; Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}: {got ?? "-"}{(ok ? "" : $" (wanted {want ?? "-"})")}"); }
var mine = RuleSet.FromText("""[{"name":"My rule","items":[{"id":"class:Map"}]},{"name":"Expedition: remnant","rarities":[2]},{"name":"Waystone: 2+","items":[{"id":"class:Map"}]}]""")!;
var importText = File.ReadAllText(args[0]); var rules = RuleSet.WithImport(mine, importText)!;
Check("own rules kept, old one replaced", string.Join(",", rules.Where(r => r.Group == "").Select(r => r.Name)), "My rule,Waystone: 2+");
var again = RuleSet.FromText(RuleSet.ToText(rules))!; Check("same after saving", RuleSet.ToText(again) == RuleSet.ToText(rules), true);
again.First(r => r.Icon == "regal").Enabled = false; var third = RuleSet.WithImport(again, importText)!;
Check("import twice keeps the count", third.Count, rules.Count); Check("switched off stays off", third.Count(r => !r.Enabled), 1);
Check("rules without a condition", rules.Count(r => r.IsEmpty), 0);
Check("unknown mods in rules", string.Join(",", rules.SelectMany(r => r.Mods).Where(m => !data.Types.ContainsKey(m.Mod)).Select(m => m.Mod).Distinct()), "");
Check("unknown bases in rules", string.Join(",", rules.SelectMany(r => r.Items).Where(i => !i.Id.StartsWith("class:") && !data.Bases.ContainsKey(i.Id)).Select(i => i.Id).Distinct()), "");
Check("broken import refused", RuleSet.WithImport(mine, "{\"group\":\"\"}"), null);
var bases = new Dictionary<string, string> { ["Ritual"] = "Ritual", ["Abyss"] = "Abyss", ["Breach"] = "Breach", ["Delirium"] = "Delirium", ["Expedition"] = "Expedition", ["Irradiated"] = "Generic", ["Temple"] = "Incursion", ["Overseer"] = "MapBoss" };
ItemInfo Tab(string type, int rarity, int uses, bool corrupted, params (string Type, double N)[] mods) {
    var info = data.Bases[$"Metadata/Items/TowerAugment/{bases[type]}Augment"];
    var list = mods.Select(m => new ItemMod(m.Type, m.Type, new[] { m.N }, true, data.Types[m.Type].Slot)).ToList();
    var implicitId = data.Mods.First(m => m.Key.StartsWith("TowerAdd") && m.Key.EndsWith("ToMapsImplicit") && m.Key.Contains(type == "Irradiated" ? "Irradiated" : type == "Overseer" ? "MapBoss" : type == "Temple" ? "Incursion" : type)).Key;
    list.Add(ItemMod.From(implicitId, "", new[] { uses }, data)); return new ItemInfo(info.Path, info.Name, info.ClassId, rarity, list, corrupted); }
string Marks_(ItemInfo i) => $"{RuleSet.FirstMatch(rules, i, true)?.Icon ?? "-"} {RuleSet.FirstMatch(rules, i) switch { null => "-", var r => $"{r.Tier}:{r.Label}" }}";
(string, double) rem = ("ExpeditionChanceForVerisiumRemnant", 35), eff = ("MapMonsterEffectiveness", 12), rar = ("MapRarePackIncrease", 30), gold = ("MapDroppedGoldIncrease", 30), pack = ("MapPackSizeIncrease", 6), ways = ("MapDroppedMapsIncrease", 35), sh = ("MapAdditionalShrineChance", 80), exi = ("MapAdditionalExileChance", 80), rnd = ("MapAdditionalModifier", 1);
Check("normal", Marks_(Tab("Abyss", 0, 10, false)), "transmute -");
Check("normal, corrupted", Marks_(Tab("Abyss", 0, 10, true)), "- -");
Check("normal, used", Marks_(Tab("Abyss", 0, 9, false)), "- -");
Check("magic prefix", Marks_(Tab("Expedition", 1, 10, false, gold)), "augment -");
Check("magic bad suffix", Marks_(Tab("Expedition", 1, 10, false, ways)), "alchemy -");
Check("magic key suffix", Marks_(Tab("Expedition", 1, 10, false, rem)), "augment -");
Check("magic key suffix + prefix", Marks_(Tab("Expedition", 1, 10, false, rem, gold)), "regal -");
Check("magic strong prefix + bad suffix", Marks_(Tab("Expedition", 1, 10, false, rar, ways)), "regal -");
Check("same on Ritual", Marks_(Tab("Ritual", 1, 10, false, rar, ways)), "alchemy -");
Check("random Modifier on Irradiated", Marks_(Tab("Irradiated", 1, 10, false, rnd, gold)), "regal -");
Check("random Modifier on Ritual", Marks_(Tab("Ritual", 1, 10, false, rnd, gold)), "alchemy -");
Check("Breach Rares 1", Marks_(Tab("Breach", 1, 10, false, ("BreachAdditionalRares", 1), gold)), "alchemy -");
Check("Breach Rares 2", Marks_(Tab("Breach", 1, 10, false, ("BreachAdditionalRares", 2), gold)), "regal -");
Check("rare 2P 1S", Marks_(Tab("Abyss", 2, 10, false, gold, pack, ways)), "exalt -");
Check("rare 1P 2 bad S", Marks_(Tab("Abyss", 2, 10, false, gold, ways, sh)), "- -");
Check("rare 3 mods with price", Marks_(Tab("Expedition", 2, 10, false, eff, rem, ways)), "exalt B:59");
Check("rare full", Marks_(Tab("Expedition", 2, 10, false, eff, rar, rem, ways)), "- S:675");
Check("rare full, used", Marks_(Tab("Expedition", 2, 9, false, eff, rar, rem, ways)), "- -");
Check("rare full, corrupted", Marks_(Tab("Expedition", 2, 10, true, eff, rar, rem, ways)), "- -");
Check("rare junk", Marks_(Tab("Temple", 2, 10, false, gold, pack, ways, exi)), "- -");
Check("Rerolls 3 + Pack Size", Marks_(Tab("Ritual", 2, 10, false, gold, pack, ("RitualAdditionalReroll", 3), ways)), "- S:250");
Check("no empty fields in saved rules", RuleSet.ToText(mine).Contains("\"tier\""), false);
Check("Rerolls 3", Marks_(Tab("Ritual", 2, 10, false, gold, ("MapMagicPackIncrease", 30), ("RitualAdditionalReroll", 3), ways)), "- A:240");
Check("Rerolls 1", Marks_(Tab("Ritual", 2, 10, false, gold, pack, ("RitualAdditionalReroll", 1), ways)), "- A:155");
if (args.Length > 1) {     // every listing of the snapshot: what does the overlay say, and what was asked?
    var types = data.Types.Values.Where(t => data.Mods.Any(m => m.Key.StartsWith("Tower") && m.Value.TypeId == t.Id)).Select(t => (t, new Regex("^" + Regex.Escape(t.Text).Replace("\\#", "#").Replace("#", @"\+?(-?[\d.]+)").Replace("Spirits", "Spirits?").Replace("Strongboxes", "Strongbox(?:es)?") + "$"))).ToList();
    var dear = new Dictionary<string, int>(); int bare = 0, all = 0, unknown = 0, none = 0, under = 0, over = 0, close = 0; var miss = new Dictionary<string, int>(); var list = new List<ItemInfo>(); double chaos = 24.5; foreach (var line in File.ReadLines(Path.Combine(args[1], "results.jsonl"))) {
        var r = JObject.Parse(line); var k = ((string)r["key"]!).Split('|', '~'); if (k[0] is "corr" or "uniq" or "base" || !bases.ContainsKey(k[1])) continue;
        foreach (var i in r["items"]!) {
            var p = ((string?)i["p"] ?? "").Split(' '); if (p.Length != 2) continue; var price = double.Parse(p[0]) * (p[1] == "divine" ? chaos : p[1] == "exalted" ? 0.07 : 1);
            var mods = new List<(string, double)>(); var ok = true;
            foreach (var m in i["m"]!.Select(m => Regex.Replace((string)m!, @"\[(?:[^\]|]*\|)?([^\]]*)\]", "$1"))) {
                var hit = types.Where(t => t.Item2.IsMatch(m)).ToList(); if (k[1] == "Overseer" && hit.Count > 1) hit = hit.Where(h => h.t.Id.StartsWith("MapBoss")).ToList();
                if (hit.Count == 0) { ok = false; miss[m] = miss.GetValueOrDefault(m) + 1; break; } var g = hit[0].Item2.Match(m); mods.Add((hit[0].t.Id, g.Groups.Count > 1 ? double.Parse(g.Groups[1].Value) : 1)); }
            all++; if (!ok) { unknown++; continue; } var item = Tab(k[1], 2, 10, false, mods.ToArray()); list.Add(item); var mark = RuleSet.FirstMatch(rules, item);
            if (mark == null) { none++; if (price >= 40) { under++; bare++; var n = k[1] + ": " + string.Join(", ", mods.Select(m => m.Item1).Order()) + " = " + price.ToString("0"); dear[n] = dear.GetValueOrDefault(n) + 1; } } else { var tag = mark.Label.TrimEnd('?'); var v = tag.EndsWith('k') ? double.Parse(tag[..^1]) * 1000 : double.Parse(tag); if (v > price * 2.5) over++; else if (v < price / 2.5) under++; else close++; } } }
    Console.WriteLine($"listings {all}: unread mods {unknown}, tag within 2.5x of the asking price {close}, no tag {none}, tag much lower than asked {under}, much higher {over}");
    foreach (var (m, n) in miss.OrderByDescending(m => m.Value).Take(8)) Console.WriteLine($"   unread {n}: {m}");
    Console.WriteLine($"asked 40+ without a tag: {bare}"); foreach (var (m, n) in dear.OrderByDescending(m => m.Value).Take(12)) Console.WriteLine($"   {n}x {m}");
    var w = System.Diagnostics.Stopwatch.StartNew(); foreach (var i in list.Take(576)) { RuleSet.FirstMatch(rules, i); RuleSet.FirstMatch(rules, i, true); } Console.WriteLine($"matching a full 24x24 tab: {w.Elapsed.TotalMilliseconds:0.0} ms"); }

// Waystones: the totals worked out from the mods against the ones the trade site shows, then the rules that use them.
ItemInfo? Stone(int tier, int rarity, bool corrupted, IEnumerable<string> lines) {
    var list = new List<ItemMod>(); foreach (var l in lines) { if (l.Contains("Critical Damage Bonus") || l.Contains("increased Ailment Threshold")) continue;
        if (!stoneTypes.TryGetValue(Regex.Replace(l, @"[+-]?\d+(\.\d+)?", "#"), out var id)) { unreadStone[l] = unreadStone.GetValueOrDefault(l) + 1; return null; }
        var info = data.Mods[id]; var stored = new int[info.Rolls.Max(r => r.Stat) + 1]; foreach (var r in info.Rolls) stored[r.Stat] = (int)Math.Round(r.Min / r.Scale); list.Add(ItemMod.From(id, "", stored, data)); }
    var b = data.Bases[$"Metadata/Items/Maps/MapKeyTier{tier}"]; return new ItemInfo(b.Path, b.Name, b.ClassId, rarity, list, corrupted).WithTotals(data); }
if (args.Length > 2) { int same = 0, off = 0; foreach (var line in File.ReadLines(Path.Combine(args[2], "results.jsonl"))) { var r = JObject.Parse(line); var tier = ((string)r["key"]!).Contains("|16") ? 16 : 15; foreach (var i in r["items"]!) {
        if (i["st"] is not { } st || Stone(tier, 2, (bool)i["c"]!, i["m"]!.Select(m => (string)m!)) is not { } item) continue;
        var wrong = Totals.All.Where(t => Math.Abs(item.Totals[t.Key] - (double)st[t.Key]!) > .5).ToList(); if (wrong.Count == 0) same++; else if (off++ < 5) Console.WriteLine($"   {wrong[0].Name} {item.Totals[wrong[0].Key]} but shows {st[wrong[0].Key]}: {string.Join("; ", i["m"]!)}"); } }
    Console.WriteLine($"waystones with the right totals: {same}, unread: {unreadStone.Values.Sum()}"); foreach (var (l, n) in unreadStone.OrderByDescending(u => u.Value).Take(6)) Console.WriteLine($"   unread {n}: {l}"); Check("waystones with wrong totals", off, 0); Check("many waystones checked", same > 1000, true); }
var stone = Stone(16, 2, true, new[] { "25% increased Monster Damage", "22% more Monster Life", "Monsters Break Armour equal to 30% of Physical Damage dealt", "Monsters are Armoured", "Players are periodically Cursed with Enfeeble" })!;
var need80 = RuleSet.FromText("""[{"name":"m","items":[{"id":"Metadata/Items/Maps/MapKeyTier16"}],"totals":{"mrar":80,"eff":10},"why":"Worth it: {totals}"}]""")![0];
Check("totals met", need80.Matches(stone), true); Check("totals text", need80.DescriptionFor(stone, data), "Worth it: Monster Effectiveness 16%, Monster Rarity 85%"); need80.MinTotals!["mrar"] = 86; Check("totals not met", need80.Matches(stone), false);
Check("totals saved", RuleSet.FromText(RuleSet.ToText(new[] { need80 }))![0].MinTotals!["mrar"], 86); Check("no totals on a tablet", need80.Matches(Tab("Abyss", 2, 10, false, eff)), false);

// Weighted sums, with the user's rule for pathing as the last one.
var pathing = RuleSet.FromText("""{"name":"Pathing","items":[{"id":"class:TowerAugmentation"}],"label":"{sum}","why":"Score {sum}: {mods}","mods":[{"mod":"MapMonsterEffectiveness","need":"Sum"},{"mod":"MapMonsterRarityIncrease","need":"Sum"},{"mod":"MapRarePackIncrease","need":"Sum","weight":0.5}],"minSum":10}""")![0];
(string, double) mr = ("MapMonsterRarityIncrease", 18), odd = ("MapRarePackIncrease", 27);
var both3 = Tab("Temple", 2, 10, false, eff, odd, ways, exi); Check("sum", pathing.SumOf(both3), 25.5); Check("sum on the item", pathing.LabelFor(both3), "25.5"); Check("sum met", pathing.Matches(both3), true); Check("sum, one mod is enough", pathing.Matches(Tab("Temple", 2, 10, false, mr)), true);
Check("sum too low", pathing.Matches(Tab("Temple", 2, 10, false, ("MapRarePackIncrease", 19))), false); Check("sum without the mods", pathing.Matches(Tab("Temple", 2, 10, false, gold)), false); pathing.MinSum = 25.6; Check("sum just short", pathing.Matches(both3), false); pathing.MinSum = 0; Check("no minimum still needs a mod", pathing.Matches(Tab("Temple", 2, 10, false, gold)), false); pathing.MinSum = 10;
Check("sum in the reason", pathing.DescriptionFor(Tab("Temple", 2, 10, false, eff), data), "Score 12: Monsters have 12% increased Effectiveness"); Check("sum saved", RuleSet.ToText(RuleSet.FromText(RuleSet.ToText(new[] { pathing }))!) == RuleSet.ToText(new[] { pathing }) && RuleSet.ToText(new[] { pathing }).Contains("\"weight\": 0.5"), true); Check("no sum fields in other rules", RuleSet.ToText(rules).Contains("minSum") || RuleSet.ToText(rules).Contains("weight\""), false);
var last = rules.Append(pathing).ToList(); Check("price goes first", RuleSet.FirstMatch(last, Tab("Expedition", 2, 10, false, eff, rar, rem, ways))?.Tier, "S"); Check("pathing takes the rest", RuleSet.FirstMatch(last, Tab("Temple", 2, 10, false, mr, gold, ways, exi))?.Name, "Pathing");

// The waystone rules themselves, when a fourth argument names their import file.
if (args.Length > 3) { var both = RuleSet.WithImport(rules, File.ReadAllText(args[3]))!; Check("waystone import keeps the tablet rules", both.Count(r => r.Group.StartsWith("Tablets")), rules.Count(r => r.Group.StartsWith("Tablets"))); var way = both.Where(r => r.Group.StartsWith("Waystones")).ToList();
    Check("waystone rules without a condition or reason", way.Count(r => r.IsEmpty || (r.Description == "" && r.Icon != Marks.NoOrb)), 0); var again2 = RuleSet.WithImport(both, File.ReadAllText(args[3]))!; Check("waystone import twice", RuleSet.ToText(again2) == RuleSet.ToText(both), true); Check("unknown waystone bases", way.SelectMany(r => r.Items).Count(i => !data.Bases.ContainsKey(i.Id)), 0);
    Console.WriteLine("order of groups: " + string.Join(", ", both.Select(r => r.Group == "" ? "own:" + r.Name : r.Group).Distinct())); Console.WriteLine($"sample: {RuleSet.FirstMatch(way, stone)?.Name ?? "no price"}");
    var tags = new Dictionary<string, int>(); int low = 0, high = 0, near = 0; foreach (var line in File.ReadLines(Path.Combine(args[2], "results.jsonl"))) { var r = JObject.Parse(line); var tier = ((string)r["key"]!).Contains("|16") ? 16 : 15; foreach (var i in r["items"]!) { if (Stone(tier, 2, (bool)i["c"]!, i["m"]!.Select(m => (string)m!)) is not { } item) continue; var hit = RuleSet.FirstMatch(way, item); var n = hit == null ? "nothing" : hit.Name; tags[n] = tags.GetValueOrDefault(n) + 1; } }
    foreach (var (n, c) in tags.OrderByDescending(t => t.Value)) Console.WriteLine($"   {c}x {n}"); rules = both.Append(pathing).ToList(); }

// Codes shown along with a price, and which maps to corrupt.
var codes = RuleSet.FromText("""[{"name":"a","items":[{"id":"class:Map"}],"totals":{"drop":120},"label":"Drop","also":true},{"name":"b","items":[{"id":"class:Map"}],"totals":{"drop":60},"label":"Way","also":true},{"name":"c","items":[{"id":"class:Map"}],"totals":{"mrar":20},"label":"Abys","also":true},{"name":"d","items":[{"id":"class:Map"}],"label":"x","color":"#FFFFFF"}]""")!;
Check("one code when the looser says the same", string.Join(",", RuleSet.Tags(codes.Take(1).Select(r => { r.MinTotals!["drop"] = 70; return r; }).Concat(codes.Skip(1)), stone).Select(r => r.Label)), "Drop,Abys"); Check("a code is not a border rule", RuleSet.FirstMatch(codes, stone)?.Name, "d"); Check("code saved", RuleSet.FromText(RuleSet.ToText(codes))![2].Also, true);
ItemInfo S15(bool c, params string[] l) => Stone(15, 2, c, l)!;
string fire = "Monsters deal 40% of Damage as Extra Fire", bleed = "Monsters have 25% chance to inflict Bleeding on Hit", dmg = "35% increased Monster Damage", life = "30% more Monster Life", arm = "Monsters are Armoured", eva = "Monsters are Evasive", enf = "Players are periodically Cursed with Enfeeble", chains = "Players are periodically Cursed with Temporal Chains", speed = "30% increased Monster Movement Speed";
var stones = new List<ItemInfo>(); foreach (var (what, l) in new[] { ("eff45 mrar18", new[] { fire, bleed, life, enf, arm, eva }), ("mrar43", new[] { life, bleed, arm, eva, chains, enf }), ("eff only", new[] { fire, enf, eva, chains }), ("junk", new[] { eva, chains }) }) { var s = S15(false, l); stones.Add(s); Console.WriteLine($"   {what}: {string.Join(" ", s.Totals.Select(t => t.Key + t.Value))} -> {Marks_(s)} [{string.Join(",", RuleSet.Tags(rules, s).Select(r => r.Label))}]"); }
stones.Add(stone);

// The picture: one row per border style, with the game's own frame around each cell.
const int W = 900, H = 420; const float cell = 53; ImGui.CreateContext(); var io = ImGui.GetIO(); io.DisplaySize = new(W, H); unsafe { io.NativePtr->IniFilename = null; }
io.Fonts.AddFontFromFileTTF(@"C:\Windows\Fonts\segoeui.ttf", 18); io.Fonts.GetTexDataAsAlpha8(out IntPtr px, out int fw, out int fh); io.Fonts.SetTexID(1);
var core = new ItemHighlightCore(); var C = typeof(ItemHighlightCore); C.GetField("rules", F)!.SetValue(core, rules); C.GetField("data", F)!.SetValue(core, data); foreach (var m in C.BaseType!.GetProperties(F)) if (m.Name == "DllDirectory" && m.CanWrite) m.SetValue(core, AppContext.BaseDirectory);
foreach (var m in C.BaseType!.GetFields(F)) if (m.Name == "DllDirectory") m.SetValue(core, AppContext.BaseDirectory);
var icons = (Dictionary<string, IntPtr>)C.GetField("icons", F)!.GetValue(core)!; var tx = new Dictionary<IntPtr, SkiaSharp.SKBitmap>();
foreach (var n in Marks.Icons.Where(n => C.Assembly.GetManifestResourceStream(n) != null)) { icons[n] = 10 + icons.Count; tx[icons[n]] = SkiaSharp.SKBitmap.Decode(C.Assembly.GetManifestResourceStream(n)); Console.WriteLine($"icon {n}: {tx[icons[n]].Width}x{tx[icons[n]].Height}"); }
var show = new[] { Tab("Abyss", 0, 10, false), Tab("Abyss", 1, 10, false, gold), Tab("Expedition", 1, 10, false, rem, gold), Tab("Ritual", 1, 10, false, ways), Tab("Abyss", 2, 10, false, gold, pack, ways), Tab("Expedition", 2, 10, false, eff, rem, ways),
    Tab("Expedition", 2, 10, false, eff, rar, rem, ways), Tab("Expedition", 2, 10, false, eff, rnd, rem), Tab("Ritual", 2, 10, false, gold, pack, ("RitualAdditionalReroll", 3), ways), Tab("Irradiated", 2, 10, false, gold, pack, rnd, ways), Tab("Ritual", 2, 10, false, gold, pack, ("RitualOmenChance", 70), ways), Tab("Abyss", 2, 10, false, eff, rar, ways, exi), Tab("Breach", 2, 10, false, gold, pack, ("BreachAdditionalRares", 2), ways), Tab("Temple", 2, 10, false, gold, pack, ways, exi) };
var buf = new Vector4[W * H]; Array.Fill(buf, new Vector4(.05f, .05f, .06f, 1)); var row = 0;
foreach (var style in Enum.GetValues<ItemHighlight.BorderStyle>()) { Look.Default.Border = style; var y = 20 + row++ * 70f;
    var seen = show.Select((s, i) => new SeenItem(s, new(20 + i * 61, y), new(cell, cell))).ToList(); C.GetField("seen", F)!.SetValue(core, seen);
    ImGui.NewFrame(); var bg = ImGui.GetBackgroundDrawList(); foreach (var s in seen) { bg.AddRectFilled(s.Position, s.Position + s.Size, 0xFF3A2A1E); bg.AddRect(s.Position + new Vector2(1), s.Position + s.Size - new Vector2(1), s.Item.Rarity switch { 0 => 0xFFB0B0B0, 1 => 0xFFFF8888, _ => 0xFF55E0E0 }, 0, 0, 2); }
    C.GetMethod("DrawMarks", F)!.Invoke(core, null); ImGui.Render(); Draw(); }
var counts = (Dictionary<Rule, int>)C.GetField("matches", F)!.GetValue(core)!; Check("marks counted", counts.Values.Sum(), 15);
// A tooltip over some cells: what it covers must stay untouched, the rest must look the same.
{ Look.Default.Border = ItemHighlight.BorderStyle.Line; var seen = show.Concat(stones).Select((s, i) => new SeenItem(s, i < show.Length ? new(20 + i * 61, 230 + (i % 2) * 70) : new(20 + (i - show.Length) * 61, 365), new(cell, cell))).ToList(); C.GetField("seen", F)!.SetValue(core, seen);
  Vector4[] Shot(params Area[] over) { var old = buf; buf = new Vector4[W * H]; C.GetField("tooltip", F)!.SetValue(core, over.Length == 0 ? null : new Tooltip(over[0], over.ToList(), null)); ImGui.NewFrame(); C.GetMethod("DrawMarks", F)!.Invoke(core, null); ImGui.Render(); Draw(); var got = buf; buf = old; return got; }
  var tip = new Area(new(60, 210), new(480, 262)); var hint = new Area(new(560, 320), new(700, 420)); var full = Shot(); var cut = Shot(tip, hint); int inside = 0, changed = 0, drawn = 0;
  Array.Fill(buf, new Vector4(.4f, .08f, .06f, 1), 360 * W, 60 * W);
  for (var i = 0; i < full.Length; i++) { var (x, y) = (i % W + .5f, i / W + .5f); bool In(Area a) => x > a.Min.X && x < a.Max.X && y > a.Min.Y && y < a.Max.Y; if (full[i] != default) drawn++; if (In(tip) || In(hint)) { if (cut[i] != default) inside++; } else if ((cut[i] - full[i]).Length() > .02f) changed++; if (cut[i] != default) buf[i] = (buf[i] * (1 - cut[i].W) + cut[i]) with { W = 1 }; else if (In(tip) || In(hint)) buf[i] = new(.25f, .2f, .15f, 1); }
  Check("pixels drawn under the tooltip", inside, 0); Check("pixels changed elsewhere", changed, 0); Check("something was drawn", drawn > 1000, true); }
// Descriptions in tooltips of the sizes the game uses: two lines of flavor text, one line, and none.
string Why(ItemInfo i, bool icon) => RuleSet.FirstMatch(rules, i, icon)?.DescriptionFor(i, data) ?? "-";
Check("orb reason", Why(Tab("Expedition", 1, 10, false, rem, gold), true), "Regal: Remnant is a good suffix"); Check("price reason", Why(Tab("Ritual", 2, 10, false, gold, ("MapMagicPackIncrease", 30), ("RitualAdditionalReroll", 3), ways), false).StartsWith("Worth 240 Chaos: Rerolls 3+"), true);
var own = new Rule { Description = "has {mods}", Mods = { new RuleMod { Mod = "ExpeditionChanceForVerisiumRemnant", Text = "+#% x" } } }; Check("reason with the game's text", own.DescriptionFor(Tab("Expedition", 1, 10, false, rem), data), "has Expeditions have +35% Surpassing chance to contain an additional Verisium Remnant");
Check("rules without a reason", rules.Count(r => r.Group != "" && r.Description == "" && r.Icon != Marks.NoOrb), 0);
{ var keepBuf = buf; buf = new Vector4[W * H]; Array.Fill(buf, new(.12f, .16f, .2f, 1)); io.MousePos = new(25, 25);
  var cases = new[] { (Tab("Expedition", 1, 10, false, rem, gold), new Area(new(100, 20), new(798, 299 - 180)), new Area(new(190, 55), new(708, 113))),
    (Tab("Delirium", 2, 10, false, eff, rar, ("DeliriumDoodadsIncrease", 20), ("DeliriumMonsterSplinterIncrease", 20)), new Area(new(100, 130), new(798, 200)), (Area?)new Area(new(190, 136), new(708, 194))),
    (Tab("Expedition", 2, 10, false, eff, rem, ways), new Area(new(20, 210), new(780, 260)), new Area(new(24, 220), new(776, 250))), (Tab("Abyss", 2, 10, false, eff, rar, ways, exi), new Area(new(200, 340), new(700, 410)), null) };
  foreach (var (it, box, flavor) in cases) { C.GetField("seen", F)!.SetValue(core, new List<SeenItem> { new(it, new(20, 20), new(cell, cell)) }); C.GetField("tooltip", F)!.SetValue(core, new Tooltip(box, new() { box }, flavor)); C.GetField("tooltipOf", F)!.SetValue(core, new Vector2(20, 20));
    ImGui.NewFrame(); var g = ImGui.GetBackgroundDrawList(); g.AddRectFilled(box.Min, box.Max, 0xFF101010); if (flavor is { } fl) g.AddText(fl.Min, 0xFF60A0A0, "Can be used in a personal Map Device to add modifiers to a Map."); C.GetMethod("MatchItems", F)!.Invoke(core, null); C.GetMethod("DrawDescription", F)!.Invoke(core, null); ImGui.Render(); Draw(); }
  Save(buf, "reasons.png"); buf = keepBuf; io.MousePos = new(-1, -1); C.GetField("tooltip", F)!.SetValue(core, null); }
var a0 = new Area(new(0, 0), new(10, 10)); float Size(IEnumerable<Area> l) => l.Sum(a => (a.Max.X - a.Min.X) * (a.Max.Y - a.Min.Y));
Check("nothing left when covered", a0.Without(new[] { new Area(new(-1, -1), new(11, 11)) }).Count, 0); Check("hole in the middle", Size(a0.Without(new[] { new Area(new(3, 3), new(6, 6)) })), 91f); Check("two covers", Size(a0.Without(new[] { new Area(new(0, 0), new(5, 10)), new Area(new(4, 0), new(6, 10)) })), 40f);
// The rules window, with a price rule selected.
C.GetField("selected", F)!.SetValue(core, rules.FirstOrDefault(r => r.MinSum > 0) ?? rules.First(r => r.Tier == "A")); C.GetField("windowOpen", F)!.SetValue(core, true); C.GetField("panelEdge", F)!.SetValue(core, new Vector2(790, 0));
var win = new Vector4[W * H]; Array.Fill(win, new Vector4(.2f, .2f, .2f, 1)); var keep = buf; for (var f = 0; f < 4; f++) { io.DeltaTime = .016f; ImGui.NewFrame(); C.GetMethod("DrawWindow", F)!.Invoke(core, null); ImGui.Render(); } buf = win; Draw(); Save(win, "window.png"); Save(keep, "marks.png");
// Deleting takes two clicks. The button is found by trying places from the right: Copy, left of it, would write to the real clipboard.
{ var own2 = RuleSet.FromText("""[{"name":"one","rarities":[2]},{"name":"two","rarities":[1]}]""")!; C.GetField("rules", F)!.SetValue(core, own2); C.GetField("selected", F)!.SetValue(core, own2[0]); C.GetField("windowOpen", F)!.SetValue(core, true);
  void Frame(Vector2 at, bool down) { io.MousePos = at; io.MouseDown[0] = down; ImGui.NewFrame(); C.GetMethod("DrawWindow", F)!.Invoke(core, null); ImGui.Render(); } void Press(Vector2 at) { Frame(at, false); Frame(at, false); Frame(at, true); Frame(at, false); }
  Vector2? hit = null; for (var y = 40f; y < 90 && hit == null; y += 8) for (var x = 520f; x > 330 && hit == null; x -= 12) { Press(new(x, y)); if (C.GetField("askedFor", F)!.GetValue(core) != null) hit = new(x, y); }
  Check("first click only asks", $"{hit != null} {own2.Count}", "True 2"); var kept_ = (Rule)C.GetField("selected", F)!.GetValue(core)!; if (hit is { } h) { C.GetField("askedUntil", F)!.SetValue(core, DateTime.UtcNow.AddSeconds(-1)); Press(h); Check("too late: asks again", own2.Count, 2); Press(h); } Check("second click deletes that rule", $"{own2.Count} {own2.Contains(kept_)}", "1 False"); io.MousePos = new(-1, -1); }
// Opened from the settings: in the middle of the screen, without an inventory.
{ C.GetField("windowOpen", F)!.SetValue(core, false); ImGui.NewFrame(); ImGui.Render(); foreach (var n in new[] { "windowOpen", "windowStays", "windowToFront" }) C.GetField(n, F)!.SetValue(core, true); for (var f = 0; f < 3; f++) { ImGui.NewFrame(); C.GetMethod("DrawWindow", F)!.Invoke(core, null); ImGui.Render(); }
  unsafe { var dd = ImGui.GetDrawData(); var clip = Enumerable.Range(0, dd.CmdListsCount).SelectMany(n => { var l = dd.CmdLists[n]; return Enumerable.Range(0, l.VtxBuffer.Size).Select(i => l.VtxBuffer[i].pos.X); }).ToList(); var mid = (clip.Min() + clip.Max()) / 2; Check("opens in the middle", Math.Abs(mid - (W / 2)) < 15, true); } C.GetField("windowStays", F)!.SetValue(core, false); }
// The same window with subscribed filters: a foreign rule selected, then the Filters tab.
{ var dir = Path.Join(Path.GetTempPath(), "ih-window"); if (Directory.Exists(dir)) Directory.Delete(dir, true); var store = new FilterStore(dir); FilterFile Made(string n, string group) => FilterFile.Parse(FilterFile.ToText(n, "APXEOLOG", new DateTime(2026, 12, 27), new Look { Border = ItemHighlight.BorderStyle.Corners, Thickness = 4 }, rules.Where(r => r.Group.StartsWith(group)).Take(60)), n);
  store.All.Insert(0, new Filter { Url = "https://example.com/tablets.json", File = Made("Tablets", "Tablets") with { League = "Conquerors of Wraeclast", Skipped = 12 }, Checked = DateTime.UtcNow.AddMinutes(-7), Changed = DateTime.UtcNow.AddHours(-5) }); store.All.Add(new Filter { Url = "https://example.com/other.json", Enabled = false, Error = "There is no file at this link.", File = Made("Other", "Tablets: A") });
  var own_ = rules.Where(r => r.Group == "").ToList(); C.GetField("rules", F)!.SetValue(core, own_); C.GetField("filters", F)!.SetValue(core, store); C.GetField("selected", F)!.SetValue(core, store.All[0].File!.Rules.First(r => r.Tier != "")); C.GetField("windowOpen", F)!.SetValue(core, true);
  void Window(string file, int frames, Action<int>? each = null) { for (var f = 0; f < frames; f++) { each?.Invoke(f); ImGui.NewFrame(); C.GetMethod("DrawWindow", F)!.Invoke(core, null); ImGui.Render(); } var b = new Vector4[W * H]; Array.Fill(b, new Vector4(.2f, .2f, .2f, 1)); buf = b; Draw(); Save(b, file); }
  void Click(int f, Vector2 at) { io.MousePos = at; io.MouseDown[0] = f is 2 or 3; }
  // Each filter draws in its own look: the same tablet marked by the filter, by the filter in my look, and by my rule.
  { var it = Tab("Ritual", 2, 10, false, gold, pack, ("RitualAdditionalReroll", 3), ways); var seen = Enumerable.Range(0, 1).Select(_ => new SeenItem(it, new(20, 20), new(cell, cell))).ToList(); C.GetField("seen", F)!.SetValue(core, seen); store.MyLook.Border = ItemHighlight.BorderStyle.Dotted;
    var b = new Vector4[W * H]; string Used() { C.GetField("matchedItems", F)!.SetValue(core, null); ImGui.NewFrame(); C.GetMethod("DrawMarks", F)!.Invoke(core, null); ImGui.Render(); buf = b; Draw(); return RuleSet.FirstMatch(store.Active(own_), it)!.Look.Border.ToString(); }
    Check("filter's own look", Used(), "Corners"); store.All[0].UseMyLook = true; Check("in my look", Used(), "Dotted"); store.All[0].UseMyLook = false; C.GetField("lookOpen", F)!.SetValue(core, true); }
  Window("window-foreign.png", 4); if (args.Contains("--click")) { var at = args[Array.IndexOf(args, "--click") + 1].Split(',').Select(float.Parse).ToArray(); Window("window-filters.png", 8, f => Click(f, new(at[0], at[1]))); } }
Console.WriteLine(bad == 0 ? "ALL PASSED" : $"{bad} FAILED"); return bad;
void Save(Vector4[] b, string name) { using var bmp = new Bitmap(W, H); for (int i = 0; i < b.Length; i++) bmp.SetPixel(i % W, i / W, Color.FromArgb((int)(Math.Clamp(b[i].X, 0, 1) * 255), (int)(Math.Clamp(b[i].Y, 0, 1) * 255), (int)(Math.Clamp(b[i].Z, 0, 1) * 255))); bmp.Save(name); }
unsafe void Draw() { byte* tex = (byte*)px; var dd = ImGui.GetDrawData(); for (int n = 0; n < dd.CmdListsCount; n++) { var cl = dd.CmdLists[n]; for (int c = 0; c < cl.CmdBuffer.Size; c++) { var cmd = cl.CmdBuffer[c]; for (int i = 0; i < cmd.ElemCount; i += 3) { var v = new ImDrawVertPtr[3]; for (int k = 0; k < 3; k++) v[k] = cl.VtxBuffer[(int)(cl.IdxBuffer[(int)cmd.IdxOffset + i + k] + cmd.VtxOffset)];
    Vector2 a = v[0].pos, b = v[1].pos, d = v[2].pos; float E(Vector2 p, Vector2 q, Vector2 r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X); float ar = E(a, b, d); if (ar == 0) continue; var clip = cmd.ClipRect;
    for (int y = (int)Math.Max(clip.Y, Math.Min(a.Y, Math.Min(b.Y, d.Y))); y <= Math.Min(clip.W - 1, Math.Max(a.Y, Math.Max(b.Y, d.Y))); y++) for (int x = (int)Math.Max(clip.X, Math.Min(a.X, Math.Min(b.X, d.X))); x <= Math.Min(clip.Z - 1, Math.Max(a.X, Math.Max(b.X, d.X))); x++) { var p = new Vector2(x + .5f, y + .5f); float w0 = E(b, d, p) / ar, w1 = E(d, a, p) / ar, w2 = 1 - w0 - w1; if (w0 < 0 || w1 < 0 || w2 < -1e-6 || x < 0 || x >= W || y < 0 || y >= H) continue;
        var uv = v[0].uv * w0 + v[1].uv * w1 + v[2].uv * w2; var col = ImGui.ColorConvertU32ToFloat4(v[0].col) * w0 + ImGui.ColorConvertU32ToFloat4(v[1].col) * w1 + ImGui.ColorConvertU32ToFloat4(v[2].col) * w2; ref var o = ref buf[y * W + x];
        if (tx.TryGetValue(cmd.TextureId, out var bm)) { var q = bm.GetPixel(Math.Clamp((int)(uv.X * bm.Width), 0, bm.Width - 1), Math.Clamp((int)(uv.Y * bm.Height), 0, bm.Height - 1)); o = o * (1 - q.Alpha / 255f * col.W) + new Vector4(q.Red / 255f * col.X, q.Green / 255f * col.Y, q.Blue / 255f * col.Z, 1) * (q.Alpha / 255f * col.W); continue; }
        float al = col.W * tex[Math.Clamp((int)(uv.Y * fh), 0, fh - 1) * fw + Math.Clamp((int)(uv.X * fw), 0, fw - 1)] / 255f; o = o * (1 - al) + new Vector4(col.X, col.Y, col.Z, 1) * al; } } } } }
