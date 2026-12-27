// <copyright file="ItemHighlightCore.Filters.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using System.Numerics;
    using ImGuiNET;

    /// <content>The tab with the filters the player subscribed to.</content>
    public sealed partial class ItemHighlightCore
    {
        /// <summary>Offered to everyone; nothing is downloaded before the player asks for it.</summary>
        private static readonly (string Name, string Url)[] Suggested =
        {
            ("Tablets", "https://raw.githubusercontent.com/APXEOLOG/poe2-item-filters/main/tablets.json"),
            ("Waystones", "https://raw.githubusercontent.com/APXEOLOG/poe2-item-filters/main/waystones.json"),
        };

        private FilterStore? filters;
        private string link = string.Empty;
        private bool lookOpen;

        private static string Escaped(string text, int length) => Escape(text.Length <= length ? text : text[..length] + "...");

        // "Tablets by APXEOLOG"
        private string TitleOf(Filter filter) => filter.IsMine
            ? this.T("filters.mine", "My rules")
            : filter.File is { Author.Length: > 0 } file ? this.PluginText.F("filters.by", "{0} by {1}", file.Name, file.Author) : filter.Title;

        private string Ago(DateTime? time)
        {
            if (time is not { } then) return this.T("ago.never", "never");
            var past = DateTime.UtcNow - then;
            return past.TotalMinutes < 1 ? this.T("ago.now", "just now")
                : past.TotalHours < 1 ? this.PluginText.F("ago.minutes", "{0} min ago", (int)past.TotalMinutes)
                : past.TotalDays < 1 ? this.PluginText.F("ago.hours", "{0} h ago", (int)past.TotalHours)
                : this.PluginText.F("ago.days", "{0} days ago", (int)past.TotalDays);
        }

        /// <summary>Marks the items again after something about the filters changed.</summary>
        private void FiltersChanged() => this.matchedItems = null;

        // An update brings new rule objects, so the selected one is found again by what it asks for.
        private void TickFilters(DateTime now)
        {
            if (this.filters == null) return;
            var source = this.selected == null ? null : this.filters.SourceOf(this.selected);
            if (!this.filters.Tick(now)) return;
            if (source != null && this.filters.SourceOf(this.selected!) == null)
            {
                this.selected = source.File?.Rules.Find(r => r.Conditions == this.selected!.Conditions) ?? this.rules.FirstOrDefault();
            }

            this.FiltersChanged();
        }

        private void DrawFilters()
        {
            var store = this.filters!;
            this.DrawAddFilter(store);
            ImGui.Spacing();
            if (store.Problem.Length > 0) this.DrawWarning(store.Problem);
            ImGui.TextWrapped(this.T("filters.order", "When several rules fit an item, the one from the upper row marks it."));
            Action? act = null;
            if (ImGui.BeginTable("filters", 4, ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.BordersOuterH))
            {
                ImGui.TableSetupColumn("on", ImGuiTableColumnFlags.WidthFixed);
                ImGui.TableSetupColumn("move", ImGuiTableColumnFlags.WidthFixed);
                ImGui.TableSetupColumn("filter", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableSetupColumn("buttons", ImGuiTableColumnFlags.WidthFixed);
                for (var i = 0; i < store.All.Count; i++)
                {
                    ImGui.PushID(store.All[i].IsMine ? "mine" : store.All[i].Url);
                    act = this.DrawFilterRow(store, store.All[i], i) ?? act;
                    ImGui.PopID();
                }

                ImGui.EndTable();
            }

            // After the table: these change the list it shows.
            if (act != null)
            {
                act();
                this.FiltersChanged();
            }

            ImGui.Spacing();
            ImGui.BeginDisabled(this.rules.Count == 0);
            if (ImGui.Button(this.PluginText.Label("filters.share", "Copy my rules as a filter", "ShareRules"))) ImGui.SetClipboardText(FilterFile.ToText("My filter", string.Empty, DateTime.Now, store.MyLook, this.rules));
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("filters.share_help", "To share them: save the text as a .json file, fill in the name and author, and put it on GitHub."));
        }

        private void DrawAddFilter(FilterStore store)
        {
            var add = this.PluginText.Label("filters.look_up", "Look up", "LookUpFilter");
            ImGui.SetNextItemWidth(-ImGui.CalcTextSize(this.T("filters.look_up", "Look up")).X - (ImGui.GetStyle().FramePadding.X * 2) - ImGui.GetStyle().ItemSpacing.X);
            var enter = ImGui.InputTextWithHint("##link", this.T("filters.link", "Link to a filter, for example on GitHub"), ref this.link, 500, ImGuiInputTextFlags.EnterReturnsTrue);
            ImGui.SameLine();
            ImGui.BeginDisabled(store.LookingUp || string.IsNullOrWhiteSpace(this.link));
            if (ImGui.Button(add) || (enter && !store.LookingUp && !string.IsNullOrWhiteSpace(this.link))) store.LookUp(this.link);
            ImGui.EndDisabled();
            if (store.LookingUp) ImGui.TextDisabled(this.T("filters.looking", "Downloading..."));
            else if (store.Found is { } found) this.DrawFound(store, found);
            else this.DrawSuggested(store);
        }

        private void DrawSuggested(FilterStore store)
        {
            var left = Suggested.Where(s => !store.All.Exists(f => f.Url == s.Url)).ToList();
            if (left.Count == 0) return;
            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled(this.T("filters.suggested", "By this plugin's author:"));
            foreach (var (name, url) in left)
            {
                ImGui.SameLine();
                if (ImGui.Button($"{this.T($"filters.suggested.{name}", name)}###{url}")) store.LookUp(url);
                if (ImGui.IsItemHovered()) ImGui.SetTooltip(Escape(url));
            }
        }

        // What it is, before anything of it is used.
        private void DrawFound(FilterStore store, Download found)
        {
            if (found.File is not { } file)
            {
                this.DrawWarning(found.Error);
                return;
            }

            ImGui.TextColored(Orange, Escape(file.Author.Length > 0 ? this.PluginText.F("filters.by", "{0} by {1}", file.Name, file.Author) : file.Name));
            this.DrawFacts(file);
            if (file.About.Length > 0) ImGui.TextWrapped(Escape(file.About));
            ImGui.TextDisabled(Escaped(found.Url, 110));
            if (FilterLink.IsFixed(found.Url)) this.DrawWarning(this.T("filters.fixed", "This link names one version of the file, so it will never be updated."));
            if (ImGui.Button(this.PluginText.Label("filters.subscribe", "Subscribe", "Subscribe")))
            {
                store.Subscribe(DateTime.UtcNow);
                this.link = string.Empty;
                this.FiltersChanged();
            }

            ImGui.SameLine();
            if (ImGui.Button(this.PluginText.Label("filters.cancel", "Cancel", "CancelFilter"))) store.Forget();
        }

        private void DrawFacts(FilterFile file)
        {
            var facts = new List<string> { this.PluginText.F("filters.rules", "{0} rules", file.Rules.Count) };
            if (file.Updated.Length > 0) facts.Add(this.PluginText.F("filters.updated", "updated {0}", file.Updated));
            if (file.League.Length > 0) facts.Add(file.League);
            ImGui.TextDisabled(Escape(string.Join(", ", facts)));
            if (file.Skipped > 0) this.DrawWarning(this.PluginText.F("filters.skipped", "{0} rules are left out: they need a newer version of this plugin.", file.Skipped));
        }

        private Action? DrawFilterRow(FilterStore store, Filter filter, int index)
        {
            Action? act = null;
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            if (ImGui.Checkbox("##on", ref filter.Enabled)) act = store.Save;
            ImGui.TableNextColumn();
            ImGui.BeginDisabled(index == 0);
            if (ImGui.ArrowButton("up", ImGuiDir.Up)) act = () => store.Move(filter, -1);
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(index == store.All.Count - 1);
            if (ImGui.ArrowButton("down", ImGuiDir.Down)) act = () => store.Move(filter, 1);
            ImGui.EndDisabled();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(this.TitleOf(filter));
            if (filter.IsMine)
            {
                ImGui.TextDisabled(this.PluginText.F("filters.rules", "{0} rules", this.rules.Count));
                if (this.lookOpen) this.DrawLook(store);
                ImGui.TableNextColumn();
                if (ImGui.Button(this.PluginText.Label("filters.look", "Look", "MyLook"))) this.lookOpen = !this.lookOpen;
                if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("filters.look_help", "Border, text and orb size of your rules. It is shared along with them."));
                return act;
            }

            if (filter.File is { } file)
            {
                if (file.About.Length > 0 && ImGui.IsItemHovered()) DrawLongTooltip(file.About);
                this.DrawFacts(file);
            }

            if (ImGui.Checkbox(this.PluginText.Label("filters.use_my_look", "Use my look", "UseMyLook"), ref filter.UseMyLook)) act = store.Save;
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("filters.use_my_look_help", "Draws its borders, text and orbs like those of your own rules, not as its author chose."));
            ImGui.TextDisabled(store.IsChecking(filter)
                ? this.T("filters.checking", "Checking...")
                : Escape(this.PluginText.F("filters.times", "checked {0}, new version {1}", this.Ago(filter.Checked), this.Ago(filter.Changed))));
            if (filter.Error.Length > 0) this.DrawWarning(filter.File == null ? filter.Error : this.PluginText.F("filters.kept", "{0} The last good version stays in use.", filter.Error));
            ImGui.TableNextColumn();
            ImGui.BeginDisabled(store.IsChecking(filter));
            if (ImGui.Button(this.PluginText.Label("filters.check", "Check now", "CheckFilter"))) store.Check(filter);
            ImGui.EndDisabled();
            ImGui.SameLine();
            if (ImGui.Button(this.PluginText.Label("filters.copy_link", "Copy link", "CopyLink"))) ImGui.SetClipboardText(filter.Url);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(Escape(filter.Url));
            ImGui.SameLine();
            if (this.SureButton(filter, "RemoveFilter", this.T("filters.remove", "Remove")))
            {
                act = () =>
                {
                    if (this.selected != null && store.SourceOf(this.selected) == filter) this.selected = this.rules.FirstOrDefault();
                    store.Remove(filter);
                };
            }

            return act;
        }

        private void DrawLook(FilterStore store)
        {
            var look = store.MyLook;
            var width = ImGui.GetFrameHeight() * 8;
            var styles = new[] { this.T("border.line", "Line"), this.T("border.dotted", "Dotted"), this.T("border.corners", "Corners") };
            var style = (int)look.Border;
            ImGui.SetNextItemWidth(width);
            if (ImGui.Combo(this.PluginText.Label("look.border", "Border", "Border"), ref style, styles, styles.Length))
            {
                look.Border = (BorderStyle)style;
                store.Save();
            }

            // Saved when the slider is let go.
            void Slider(string label, ref float value, float min, float max, string format)
            {
                ImGui.SetNextItemWidth(width);
                ImGui.SliderFloat(label, ref value, min, max, format, ImGuiSliderFlags.AlwaysClamp);
                if (ImGui.IsItemDeactivatedAfterEdit()) store.Save();
            }

            Slider(this.PluginText.Label("look.thickness", "Border thickness", "Thickness"), ref look.Thickness, Look.MinThickness, Look.MaxThickness, "%.1f");
            Slider(this.PluginText.Label("look.inset", "Distance from the edge", "Inset"), ref look.Inset, Look.MinInset, Look.MaxInset, "%.0f");
            Slider(this.PluginText.Label("look.text_size", "Text size on items", "TextSize"), ref look.TextSize, Look.MinText, Look.MaxText, "%.2f");
            Slider(this.PluginText.Label("look.orb_size", "Size of the orb icons", "OrbSize"), ref look.OrbSize, Look.MinOrb, Look.MaxOrb, "%.2f");
        }

        /// <summary>What stands in place of the buttons for a rule that belongs to someone else.</summary>
        private void DrawForeignRule(Rule rule, Filter source)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Orange);
            ImGui.TextWrapped(Escape(this.PluginText.F("filters.foreign", "From {0}. Its author can change it, you can only switch it off.", this.TitleOf(source))));
            ImGui.PopStyleColor();
            if (ImGui.Button(this.PluginText.Label("filters.take", "Copy to my rules", "TakeRule")) && RuleSet.FromText(RuleSet.ToText(new[] { rule })) is { Count: 1 } copy)
            {
                copy[0].Enabled = true;
                this.filters!.Switch(source, new[] { rule }, false);
                this.rules.Insert(0, copy[0]);
                this.selected = copy[0];
                this.Changed();
            }

            if (ImGui.IsItemHovered()) ImGui.SetTooltip(this.T("filters.take_help", "Makes a copy you can change, and switches this one off."));
            ImGui.SameLine();
            if (ImGui.Button(this.PluginText.Label("rule.copy", "Copy", "RuleCopy"))) ImGui.SetClipboardText(RuleSet.ToText(new[] { rule }));
        }

        private void DrawWarning(string text)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Orange);
            ImGui.TextWrapped(Escape(text));
            ImGui.PopStyleColor();
        }

        private static void DrawLongTooltip(string text)
        {
            ImGui.BeginTooltip();
            ImGui.PushTextWrapPos(ImGui.GetFontSize() * 24);
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }
    }
}
