// <copyright file="ItemHighlightCore.Window.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using System.Globalization;
    using System.Numerics;
    using ImGuiNET;

    /// <content>The button next to the inventory and the window with the rules.</content>
    public sealed partial class ItemHighlightCore
    {
        private const int MaxSearchResults = 200;
        private static readonly Vector4 Orange = new(1f, 0.7f, 0.3f, 1f);
        private static readonly Vector4 BoxColor = new(0.34f, 0.36f, 0.44f, 1f);
        private static readonly string[] RarityNames = { "Normal", "Magic", "Rare", "Unique" };
        private readonly Dictionary<Rule, int> matches = new();
        private readonly Dictionary<string, List<(double Min, double Max)>> ranges = new(StringComparer.Ordinal);
        private static readonly Vector4 DangerColor = new(0.7f, 0.15f, 0.12f, 1f);
        private static readonly TimeSpan AskFor = TimeSpan.FromSeconds(4);
        private object? askedFor;
        private DateTime askedUntil;
        private Rule? selected;
        private Vector2 panelEdge;
        private string search = string.Empty;
        private bool pasteFailed;

        private void DrawButton()
        {
            ImGui.SetNextWindowPos(this.panelEdge + new Vector2(-12, 0), ImGuiCond.Always, new Vector2(1, 0));
            ImGui.SetNextWindowBgAlpha(0.88f);
            const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.AlwaysAutoResize |
                                           ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing |
                                           ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove;
            if (ImGui.Begin("##ItemHighlightOpen", flags) && ImGui.Button(this.PluginText.Label("window.button", "Highlight", "ItemHighlightOpenButton"))) this.windowOpen = true;
            ImGui.End();
        }

        private void DrawWindow()
        {
            if (this.windowStays) ImGui.SetNextWindowPos(ImGui.GetIO().DisplaySize / 2, ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
            else ImGui.SetNextWindowPos(this.panelEdge + new Vector2(-12, 0), ImGuiCond.Appearing, new Vector2(1, 0));
            if (this.windowToFront) ImGui.SetNextWindowFocus();
            this.windowToFront = false;
            ImGui.SetNextWindowSizeConstraints(new Vector2(480, 240), new Vector2(float.MaxValue, float.MaxValue));
            ImGui.SetNextWindowSize(new Vector2(760, 460), ImGuiCond.FirstUseEver);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(6, 5));
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(4, 1));
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(5, 3));
            ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(4, 1));
            ImGui.PushStyleColor(ImGuiCol.FrameBg, BoxColor);
            if (ImGui.Begin(this.PluginText.Title("window.title", "Item highlight", "ItemHighlightRules"), ref this.windowOpen, ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav))
            {
                // The children take this scale over; a popup doesn't, so BeginSearch sets it again.
                ImGui.SetWindowFontScale(Math.Clamp(this.Settings.TextScale, 0.6f, 1.2f));
                var tabs = this.filters != null && ImGui.BeginTabBar("tabs");
                var rulesTab = !tabs || ImGui.BeginTabItem(this.PluginText.Label("tab.rules", "Rules", "RulesTab"));
                if (rulesTab && ImGui.BeginTable("layout", 2, ImGuiTableFlags.Resizable | ImGuiTableFlags.BordersInnerV, ImGui.GetContentRegionAvail()))
                {
                    ImGui.TableSetupColumn("list", ImGuiTableColumnFlags.WidthStretch, 0.34f);
                    ImGui.TableSetupColumn("rule", ImGuiTableColumnFlags.WidthStretch, 0.66f);
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    this.DrawRuleList();
                    ImGui.TableNextColumn();
                    if (ImGui.BeginChild("editor"))
                    {
                        if (this.selected != null) this.DrawRule(this.selected);
                        else ImGui.TextWrapped(this.T("window.no_rule", "Add a rule on the left."));
                    }

                    ImGui.EndChild();
                    ImGui.EndTable();
                }

                if (tabs)
                {
                    if (rulesTab) ImGui.EndTabItem();
                    var count = this.filters!.All.Count - 1;
                    if (ImGui.BeginTabItem($"{this.T("tab.filters", "Filters")}{(count > 0 ? $" ({count})" : string.Empty)}###FiltersTab"))
                    {
                        if (ImGui.BeginChild("filters")) this.DrawFilters();
                        ImGui.EndChild();
                        ImGui.EndTabItem();
                    }

                    ImGui.EndTabBar();
                }
            }

            ImGui.End();
            ImGui.PopStyleColor();
            ImGui.PopStyleVar(4);
        }

        private void DrawRuleList()
        {
            if (ImGui.Button(this.PluginText.Label("list.new", "New", "NewRule")))
            {
                this.selected = new Rule { Name = this.T("list.new_name", "New rule") };
                this.rules.Add(this.selected);
                this.Changed();
            }

            ImGui.SameLine();
            if (ImGui.Button(this.PluginText.Label("list.paste", "Paste", "PasteRules")))
            {
                var pasted = RuleSet.FromText(ImGui.GetClipboardText());
                this.pasteFailed = pasted is not { Count: > 0 };
                if (!this.pasteFailed)
                {
                    this.rules.AddRange(pasted!);
                    this.selected = pasted![0];
                    this.Changed();
                }
            }

            if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("list.paste_help", "Add the rules that were copied as text."));
            ImGui.SameLine();
            ImGui.BeginDisabled(this.rules.Count == 0);
            if (ImGui.Button(this.PluginText.Label("list.copy_all", "Copy all", "CopyAll"))) ImGui.SetClipboardText(RuleSet.ToText(this.rules));
            ImGui.EndDisabled();
            if (this.pasteFailed) ImGui.TextColored(Orange, this.T("list.paste_failed", "The clipboard holds no rules."));
            if (ImGui.BeginChild("rules"))
            {
                this.DrawSections();
                ImGui.Spacing();
                ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]);
                ImGui.TextWrapped(Escape(this.T("list.help", "The first border rule and the first orb rule that fit an item mark it.")));
                if (this.Settings.UseNewRuleKey) ImGui.TextWrapped(Escape(this.PluginText.F("list.key_help", "Press {0} over an item to make a rule from it.", this.Settings.NewRuleKey)));
                ImGui.PopStyleColor();
            }

            ImGui.EndChild();
        }

        // The player's rules, and under a heading of its own each filter, in the order in which they count.
        private void DrawSections()
        {
            if (this.filters is not { All.Count: > 1 } store)
            {
                this.DrawRuleRows(this.rules, null);
                return;
            }

            foreach (var filter in store.All)
            {
                var list = filter.IsMine ? this.rules : filter.File?.Rules ?? new List<Rule>();
                ImGui.PushID(filter.IsMine ? "mine" : filter.Url);
                if (ImGui.Checkbox("##filter", ref filter.Enabled))
                {
                    store.Save();
                    this.FiltersChanged();
                }

                ImGui.SameLine();
                ImGui.PushStyleColor(ImGuiCol.Text, filter.Enabled ? Orange : ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]);
                var open = ImGui.TreeNodeEx($"{this.TitleOf(filter)}  [{list.Count}]###section", ImGuiTreeNodeFlags.NoTreePushOnOpen | ImGuiTreeNodeFlags.SpanAvailWidth | ImGuiTreeNodeFlags.DefaultOpen);
                ImGui.PopStyleColor();
                if (open)
                {
                    ImGui.Indent(8);
                    ImGui.BeginDisabled(!filter.Enabled);
                    this.DrawRuleRows(list, filter.IsMine ? null : filter);
                    ImGui.EndDisabled();
                    ImGui.Unindent(8);
                }

                ImGui.PopID();
            }
        }

        private void Switch(List<Rule> list, bool on, Filter? source, string? group = null)
        {
            foreach (var rule in list) rule.Enabled = on;
            if (source != null && group != null) this.filters!.SwitchGroup(source, group, on);
            else if (source != null) this.filters!.Switch(source, list, on);
            if (source != null) this.FiltersChanged();
            else this.Changed();
        }

        // Rules of one group that stand together get a heading that folds them away.
        private void DrawRuleRows(List<Rule> list, Filter? source)
        {
            for (var i = 0; i < list.Count;)
            {
                var group = list[i].Group;
                var end = i + 1;
                while (end < list.Count && list[end].Group == group) end++;
                if (group.Length == 0)
                {
                    for (; i < end; i++) this.DrawRuleRow(list[i], i, source);
                    continue;
                }

                var members = list.GetRange(i, end - i);
                var marked = members.Sum(r => this.matches.GetValueOrDefault(r));
                ImGui.PushID(group + i);
                var all = members.TrueForAll(r => r.Enabled);
                if (ImGui.Checkbox("##all", ref all)) this.Switch(members, all, source, group);

                ImGui.SameLine();
                var open = ImGui.TreeNodeEx($"{group}  [{members.Count}]{(marked > 0 ? $"  ({marked})" : string.Empty)}###group", ImGuiTreeNodeFlags.NoTreePushOnOpen | ImGuiTreeNodeFlags.SpanAvailWidth);
                ImGui.PopID();
                if (open)
                {
                    ImGui.Indent(8);
                    for (var j = i; j < end; j++) this.DrawRuleRow(list[j], j, source);
                    ImGui.Unindent(8);
                }

                i = end;
            }
        }

        private void DrawRuleRow(Rule rule, int index, Filter? source)
        {
            ImGui.PushID(index);
            var on = rule.Enabled;
            if (ImGui.Checkbox("##on", ref on)) this.Switch(new List<Rule> { rule }, on, source);
            ImGui.SameLine();
            var side = ImGui.GetFrameHeight();
            if (rule.Icon.Length > 0 && this.icons.TryGetValue(rule.Icon, out var picture)) ImGui.Image(picture, new Vector2(side));
            else ImGui.ColorButton("##color", new Vector4(LineColor(rule), 1f), ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoPicker | ImGuiColorEditFlags.NoDragDrop, new Vector2(side * 0.6f, side));
            ImGui.SameLine();
            var count = this.matches.GetValueOrDefault(rule);
            var name = rule.Name.Length == 0 ? "-" : rule.Name;
            if (ImGui.Selectable($"{name}{(count > 0 ? $"  ({count})" : string.Empty)}###rule", rule == this.selected)) this.selected = rule;
            if (count > 0 && ImGui.IsItemHovered()) ImGui.SetTooltip(this.PluginText.F("list.matches", "Marks {0} of the items on screen", count));
            ImGui.PopID();
        }

        private void DrawRule(Rule rule)
        {
            // Otherwise a text box being typed in would keep the last rule's text.
            ImGui.PushID(rule.GetHashCode());
            var source = this.filters?.SourceOf(rule);
            if (source != null) this.DrawForeignRule(rule, source);
            ImGui.BeginDisabled(source != null);
            var color = ParseColor(rule.Color);
            if (ImGui.ColorEdit3("##color", ref color, ImGuiColorEditFlags.NoInputs))
            {
                rule.Color = $"#{(int)Math.Round(color.X * 255):X2}{(int)Math.Round(color.Y * 255):X2}{(int)Math.Round(color.Z * 255):X2}";
                this.Changed();
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * 0.62f);
            if (ImGui.InputTextWithHint("##name", this.T("rule.name", "Name"), ref rule.Name, 80)) this.Changed();
            ImGui.SameLine();
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputTextWithHint("##label", this.T("rule.label", "Text on the item"), ref rule.Label, 16)) this.Changed();
            if (source == null) this.DrawRuleButtons(rule);
            this.DrawLook(rule);
            ImGui.SeparatorText(this.T("rule.items", "Item"));
            this.DrawItems(rule);
            this.DrawRarities(rule);
            this.DrawAffixLimit(rule);
            this.DrawState(rule);
            ImGui.SeparatorText(this.T("rule.mods", "Mods"));
            this.DrawMods(rule);
            if (rule.IsEmpty)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Orange);
                ImGui.TextWrapped(this.T("rule.empty", "Choose an item type, a rarity or a mod. An empty rule marks nothing."));
                ImGui.PopStyleColor();
            }

            ImGui.EndDisabled();

            ImGui.PopID();
        }

        private void DrawRuleButtons(Rule rule)
        {
            var index = this.rules.IndexOf(rule);
            ImGui.BeginDisabled(index <= 0);
            if (ImGui.Button(this.PluginText.Label("rule.up", "Up", "RuleUp"))) this.Swap(index, index - 1);
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(index < 0 || index >= this.rules.Count - 1);
            if (ImGui.Button(this.PluginText.Label("rule.down", "Down", "RuleDown"))) this.Swap(index, index + 1);
            ImGui.EndDisabled();
            ImGui.SameLine();
            if (ImGui.Button(this.PluginText.Label("rule.copy", "Copy", "RuleCopy"))) ImGui.SetClipboardText(RuleSet.ToText(new[] { rule }));
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("rule.copy_help", "Copy this rule as text, to share it or to paste a second one."));
            ImGui.SameLine();
            if (this.SureButton(rule, "RuleDelete", this.T("rule.delete", "Delete")) && index >= 0)
            {
                this.rules.RemoveAt(index);
                this.selected = this.rules.Count == 0 ? null : this.rules[Math.Min(index, this.rules.Count - 1)];
                this.Changed();
            }
        }

        /// <summary>
        ///     A button that has to be clicked twice: one slip shouldn't cost a rule. A held key wouldn't do, the overlay
        ///     doesn't get keys while the game has the focus.
        /// </summary>
        private bool SureButton(object what, string id, string text)
        {
            var asking = ReferenceEquals(this.askedFor, what) && DateTime.UtcNow < this.askedUntil;
            if (asking) ImGui.PushStyleColor(ImGuiCol.Button, DangerColor);
            var clicked = ImGui.Button($"{(asking ? this.T("sure", "Click again") : text)}###{id}");
            if (asking) ImGui.PopStyleColor();
            if (!clicked) return false;
            this.askedFor = asking ? null : what;
            this.askedUntil = DateTime.UtcNow + AskFor;
            return asking;
        }

        private void Swap(int from, int to)
        {
            (this.rules[from], this.rules[to]) = (this.rules[to], this.rules[from]);
            this.Changed();
        }

        private void DrawItems(Rule rule)
        {
            RuleItem? removed = null;
            foreach (var item in rule.Items)
            {
                ImGui.PushID(item.Id);
                if (ImGui.SmallButton("x")) removed = item;
                ImGui.SameLine();
                ImGui.TextUnformatted(item.Name);
                ImGui.PopID();
            }

            if (removed != null)
            {
                rule.Items.Remove(removed);
                this.Changed();
            }

            if (rule.Items.Count == 0)
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextDisabled(this.T("rule.any_item", "Any item type"));
                ImGui.SameLine();
            }

            if (ImGui.Button(this.PluginText.Label("rule.add_item", "Add type", "AddItem")))
            {
                this.search = string.Empty;
                ImGui.OpenPopup("items");
            }

            if (!this.BeginSearch("items")) return;
            var classes = this.data!.Bases.Values.Where(b => b.ClassName.Length > 0).Select(b => (b.ClassId, b.ClassName)).Distinct()
                .Select(c => new RuleItem { Id = RuleItem.ClassPrefix + c.ClassId, Name = this.PluginText.F("rule.all_of", "All: {0}", c.ClassName) });
            var bases = this.data.Bases.Values.Select(b => new RuleItem { Id = b.Path, Name = b.Name });

            // Some bases share a name; the end of the path tells them apart.
            var found = classes.Concat(bases).Where(i => this.IsFound(i.Name)).OrderBy(i => !i.Id.StartsWith(RuleItem.ClassPrefix, StringComparison.Ordinal))
                .ThenBy(i => i.Name, StringComparer.Ordinal).Take(MaxSearchResults).ToList();
            var twice = found.GroupBy(f => f.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            foreach (var item in found)
            {
                var on = rule.Items.Any(i => i.Id == item.Id);
                if (ImGui.Checkbox($"{item.Name}###{item.Id}", ref on))
                {
                    if (on) rule.Items.Add(item);
                    else rule.Items.RemoveAll(i => i.Id == item.Id);
                    this.Changed();
                }

                if (!twice.Contains(item.Name)) continue;
                ImGui.SameLine();
                ImGui.TextDisabled(Escape(item.Id[(item.Id.LastIndexOf('/') + 1)..]));
            }

            if (found.Count == MaxSearchResults) ImGui.TextDisabled(this.T("search.more", "More: type to narrow the list"));
            EndSearch();
        }

        private void DrawRarities(Rule rule)
        {
            for (var rarity = 0; rarity < RarityNames.Length; rarity++)
            {
                if (rarity > 0) ImGui.SameLine();
                var on = rule.Rarities.Contains(rarity);
                if (!ImGui.Checkbox(this.PluginText.Label($"rarity.{rarity}", RarityNames[rarity], $"Rarity{rarity}"), ref on)) continue;
                if (on) rule.Rarities.Add(rarity);
                else rule.Rarities.Remove(rarity);
                rule.Rarities.Sort();
                this.Changed();
            }

            if (rule.Rarities.Count > 0) return;
            ImGui.SameLine();
            ImGui.TextDisabled(this.T("rule.any_rarity", "(any)"));
        }

        // What the rule shows: a border (in its color or a price tier's), or an orb.
        private void DrawLook(Rule rule)
        {
            var width = ImGui.GetFrameHeight() * 6.5f;
            var orbs = Marks.Icons.Select(i => this.T($"orb.{i}", char.ToUpperInvariant(i[0]) + i[1..])).Prepend(this.T("orb.none", "Border")).ToArray();
            var orb = Array.IndexOf(Marks.Icons, rule.Icon) + 1;
            ImGui.SetNextItemWidth(width);
            if (ImGui.Combo("##orb", ref orb, orbs, orbs.Length))
            {
                rule.Icon = orb <= 0 ? string.Empty : Marks.Icons[orb - 1];
                this.Changed();
            }

            if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("orb.help", "Draw a border, or show an orb to use on the item. An item can get one of each."));
            if (rule.Icon.Length == 0)
            {
                if (ImGui.Checkbox(this.PluginText.Label("rule.also", "Show along with other marks", "Also"), ref rule.Also)) this.Changed();
                if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("rule.also_help", "The text goes to the bottom right of the item, and a border or price from another rule stays."));
                var keys = Marks.Tiers.Keys.ToArray();
                var tiers = keys.Select(k => this.PluginText.F("tier.one", "Tier {0}", k)).Prepend(this.T("tier.none", "Own color")).ToArray();
                var tier = Array.IndexOf(keys, rule.Tier) + 1;
                ImGui.SameLine();
                ImGui.SetNextItemWidth(width);
                if (ImGui.Combo("##tier", ref tier, tiers, tiers.Length))
                {
                    rule.Tier = tier <= 0 ? string.Empty : keys[tier - 1];
                    this.Changed();
                }
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputTextWithHint("##group", this.T("rule.group", "Group"), ref rule.Group, 40)) this.Changed();
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputTextWithHint("##why", this.T("rule.why", "Description, shown in the item's tooltip"), ref rule.Description, 200)) this.Changed();
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("rule.why_help", "{mods} in the text becomes the mods the item was marked for, {totals} a waystone's totals that the rule asks for."));
        }

        private void DrawState(Rule rule)
        {
            if (ImGui.Checkbox(this.PluginText.Label("rule.open_prefix", "Open prefix", "OpenPrefix"), ref rule.OpenPrefix)) this.Changed();
            ImGui.SameLine();
            if (ImGui.Checkbox(this.PluginText.Label("rule.open_suffix", "Open suffix", "OpenSuffix"), ref rule.OpenSuffix)) this.Changed();
            ImGui.SameLine();
            var choices = new[] { this.T("corrupted.any", "Corrupted or not"), this.T("corrupted.no", "Not corrupted"), this.T("corrupted.yes", "Corrupted") };
            var choice = rule.Corrupted switch { null => 0, false => 1, true => 2 };
            ImGui.SetNextItemWidth(-1);
            if (ImGui.Combo("##corrupted", ref choice, choices, choices.Length))
            {
                rule.Corrupted = choice switch { 1 => false, 2 => true, _ => null };
                this.Changed();
            }

            var on = rule.MinUses != null;
            if (ImGui.Checkbox(this.PluginText.Label("rule.min_uses", "Tablet uses left, at least", "MinUses"), ref on))
            {
                rule.MinUses = on ? 10 : null;
                this.Changed();
            }

            this.DrawTotals(rule);
            if (rule.MinUses is not { } uses) return;
            ImGui.SameLine();
            ImGui.SetNextItemWidth(ImGui.GetFrameHeight() * 4.5f);
            if (!ImGui.InputInt("##minUses", ref uses)) return;
            rule.MinUses = Math.Clamp(uses, 1, 50);
            this.Changed();
        }

        // Only waystones have these; a rule for something else would never match with one.
        private void DrawTotals(Rule rule)
        {
            if (rule.MinTotals == null && !this.data!.BasesOf(rule.Items).Any(b => b.ClassId == "Map")) return;
            ImGui.TextUnformatted(this.T("rule.totals", "Waystone totals, at least (0 is any)"));
            foreach (var (key, name, _) in Totals.All)
            {
                var least = rule.MinTotals?.GetValueOrDefault(key) ?? 0;
                ImGui.SetNextItemWidth(ImGui.GetFrameHeight() * 4.5f);
                if (!ImGui.InputInt($"{this.T($"total.{key}", name)}##{key}", ref least)) continue;
                rule.MinTotals ??= new Dictionary<string, int>();
                if (least > 0) rule.MinTotals[key] = Math.Min(least, 999);
                else rule.MinTotals.Remove(key);
                if (rule.MinTotals.Count == 0) rule.MinTotals = null;
                this.Changed();
            }
        }

        private void DrawAffixLimit(Rule rule)
        {
            var least = rule.MinAffixes != null;
            if (ImGui.Checkbox(this.PluginText.Label("rule.min_affixes", "Prefixes and suffixes, at least", "MinAffixes"), ref least))
            {
                rule.MinAffixes = least ? 1 : null;
                this.Changed();
            }

            if (rule.MinAffixes is { } fewest)
            {
                ImGui.SameLine();
                ImGui.SetNextItemWidth(ImGui.GetFrameHeight() * 4.5f);
                if (ImGui.InputInt("##minAffixes", ref fewest))
                {
                    rule.MinAffixes = Math.Clamp(fewest, 0, 10);
                    this.Changed();
                }
            }

            var on = rule.MaxAffixes != null;
            if (ImGui.Checkbox(this.PluginText.Label("rule.max_affixes", "Prefixes and suffixes, at most", "MaxAffixes"), ref on))
            {
                rule.MaxAffixes = on ? 3 : null;
                this.Changed();
            }

            if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("rule.max_affixes_help", "Finds items with room for more. A rare tablet is full at 4, rare gear at 6."));
            if (rule.MaxAffixes is not { } most) return;
            ImGui.SameLine();
            ImGui.SetNextItemWidth(ImGui.GetFrameHeight() * 4.5f);
            if (!ImGui.InputInt("##maxAffixes", ref most)) return;
            rule.MaxAffixes = Math.Clamp(most, 0, 10);
            this.Changed();
        }

        private void DrawMods(Rule rule)
        {
            RuleMod? removed = null;
            if (rule.Mods.Count > 0 && ImGui.BeginTable("mods", 4, ImGuiTableFlags.BordersInnerH))
            {
                var needs = new[] { this.T("need.must", "must have"), this.T("need.some", "one of"), this.T("need.not", "must not"), this.T("need.sum", "adds to sum") };
                ImGui.TableSetupColumn("need", ImGuiTableColumnFlags.WidthFixed, needs.Max(n => ImGui.CalcTextSize(n).X) + (ImGui.GetFrameHeight() * 1.6f));
                ImGui.TableSetupColumn("text", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableSetupColumn("min", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize("min 0000 (000-000)").X + 8);
                ImGui.TableSetupColumn("x", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize("x").X + 8);
                for (var i = 0; i < rule.Mods.Count; i++)
                {
                    var mod = rule.Mods[i];
                    ImGui.PushID(mod.Mod);
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    var need = (int)mod.Need;
                    ImGui.SetNextItemWidth(-1);
                    if (ImGui.Combo("##need", ref need, needs, needs.Length))
                    {
                        mod.Need = (Need)need;
                        if (mod.Need == Need.Sum) mod.Min = null;
                        this.Changed();
                    }

                    ImGui.TableNextColumn();
                    ImGui.TextWrapped(Escape(this.data!.TextOf(mod.Mod)));
                    ImGui.TableNextColumn();
                    if (mod.Need == Need.Sum) this.DrawWeight(mod);
                    else this.DrawMinimums(mod);
                    ImGui.TableNextColumn();
                    if (ImGui.SmallButton("x")) removed = mod;
                    ImGui.PopID();
                }

                ImGui.EndTable();
            }

            if (removed != null)
            {
                rule.Mods.Remove(removed);
                this.Changed();
            }

            var some = rule.Mods.Count(m => m.Need == Need.Some);
            if (some > 1)
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(this.PluginText.F("rule.at_least", "Of the {0} \"one of\" mods, at least", some));
                ImGui.SameLine();
                ImGui.SetNextItemWidth(ImGui.GetFrameHeight() * 4.5f);
                var atLeast = Math.Clamp(rule.AtLeast, 1, some);
                if (ImGui.InputInt("##atLeast", ref atLeast))
                {
                    rule.AtLeast = Math.Clamp(atLeast, 1, some);
                    this.Changed();
                }
            }

            if (rule.Mods.Any(m => m.Need == Need.Sum))
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(this.T("rule.min_sum", "Weighted sum, at least"));
                if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("rule.min_sum_help", "Each \"adds to sum\" mod counts its number times its weight. {sum} in the item text or the description becomes the result."));
                ImGui.SameLine();
                ImGui.SetNextItemWidth(ImGui.GetFrameHeight() * 4.5f);
                if (ImGui.InputDouble("##minSum", ref rule.MinSum, 1, 0, "%.6g")) this.Changed();
            }

            if (ImGui.Button(this.PluginText.Label("rule.add_mod", "Add mod", "AddMod")))
            {
                this.search = string.Empty;
                ImGui.OpenPopup("mods");
            }

            this.DrawModSearch(rule);
        }

        private void DrawWeight(RuleMod mod)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("x");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(ImGui.CalcTextSize("min 0000").X);
            if (ImGui.InputDouble("##weight", ref mod.Weight, 0, 0, "%.6g")) this.Changed();
            if (this.RangesOf(mod.Mod) is not { Count: > 0 } rolls) return;
            ImGui.SameLine();
            ImGui.TextDisabled(string.Create(CultureInfo.InvariantCulture, $"({rolls[0].Min:0.##}-{rolls[0].Max:0.##})"));
        }

        private void DrawMinimums(RuleMod mod)
        {
            var rolls = this.RangesOf(mod.Mod);
            for (var i = 0; i < rolls.Count; i++)
            {
                var (low, high) = rolls[i];
                var text = mod.MinOf(i)?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty;
                ImGui.SetNextItemWidth(ImGui.CalcTextSize("min 0000").X);

                // ImGui keeps what is being typed, so writing the number back each frame doesn't disturb it.
                if (ImGui.InputTextWithHint($"##min{i}", this.T("rule.min", "min"), ref text, 10, ImGuiInputTextFlags.CharsDecimal))
                {
                    mod.SetMin(i, double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var min) ? min : null);
                    this.Changed();
                }

                ImGui.SameLine();
                ImGui.TextDisabled(string.Create(CultureInfo.InvariantCulture, $"({low:0.##}-{high:0.##})"));
            }
        }

        /// <summary>What each shown number of a mod type can be, over all its tiers.</summary>
        private List<(double Min, double Max)> RangesOf(string typeId)
        {
            if (!this.ranges.TryGetValue(typeId, out var known)) this.ranges[typeId] = known = this.data!.RangesOf(typeId);
            return known;
        }

        private void DrawModSearch(Rule rule)
        {
            if (!this.BeginSearch("mods")) return;
            var pool = this.data!.PoolOf(this.data.BasesOf(rule.Items));
            var all = this.data.Types.Values.Where(t => this.IsFound(t.Text)).OrderBy(t => t.Text, StringComparer.Ordinal).ToList();
            this.DrawModGroup(rule, this.T("slot.prefix", "Prefixes"), all.Where(t => t.Slot == 'P' && pool.Contains(t.Id)));
            this.DrawModGroup(rule, this.T("slot.suffix", "Suffixes"), all.Where(t => t.Slot == 'S' && pool.Contains(t.Id)));
            this.DrawModGroup(rule, this.T("slot.corrupted", "From corruption"), all.Where(t => t.Slot == 'C' && pool.Contains(t.Id)));

            // Essences, uniques and crafting can give mods that don't roll normally, so nothing is left out.
            if (pool.Count == 0) this.DrawModGroup(rule, this.T("slot.all", "All mods"), all);
            else if (this.search.Trim().Length > 0) this.DrawModGroup(rule, this.T("slot.other", "Doesn't roll normally on these items"), all.Where(t => !pool.Contains(t.Id)));
            EndSearch();
        }

        private void DrawModGroup(Rule rule, string title, IEnumerable<ModType> types)
        {
            var shown = types.Take(MaxSearchResults + 1).ToList();
            if (shown.Count == 0) return;
            ImGui.SeparatorText(title);
            foreach (var type in shown.Take(MaxSearchResults))
            {
                var on = rule.Mods.Any(m => m.Mod == type.Id);
                if (ImGui.Checkbox($"{type.Text} ###{type.Id}", ref on))
                {
                    if (on) rule.Mods.Add(new RuleMod { Mod = type.Id, Text = type.Text });
                    else rule.Mods.RemoveAll(m => m.Mod == type.Id);
                    this.Changed();
                }

                if (ImGui.IsItemHovered()) ImGui.SetTooltip(Escape(type.Id));
            }

            if (shown.Count > MaxSearchResults) ImGui.TextDisabled(this.T("search.more", "More: type to narrow the list"));
        }

        private bool IsFound(string text) =>
            this.search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));

        private bool BeginSearch(string id)
        {
            ImGui.SetNextWindowSize(new Vector2(560, 420), ImGuiCond.Appearing);
            if (!ImGui.BeginPopup(id)) return false;
            ImGui.SetWindowFontScale(Math.Clamp(this.Settings.TextScale, 0.6f, 1.2f));
            if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##search", this.T("search.hint", "Search"), ref this.search, 80);
            ImGui.BeginChild("results");
            return true;
        }

        private static void EndSearch()
        {
            ImGui.EndChild();
            ImGui.EndPopup();
        }
    }
}
