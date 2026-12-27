// <copyright file="ItemHighlightCore.Marks.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using System.Numerics;
    using GameHelper;
    using ImGuiNET;
    using SkiaSharp;

    /// <content>What is drawn on the items: borders, price tags and orb icons.</content>
    public sealed partial class ItemHighlightCore
    {
        private const string IconKey = "ItemHighlight/";

        /// <summary>Hides the game's text; the color of its tooltips.</summary>
        private const uint TooltipBack = 0xFF060606u;
        private const float MinDescriptionSize = 12f;
        private const float MaxDescriptionSize = 22f;
        private static readonly Vector3 DescriptionColor = new(0.88f, 0.82f, 0.66f);

        /// <summary>The game can drop the tooltip for a moment; without this the marks would flash over it.</summary>
        private static readonly TimeSpan TooltipGrace = TimeSpan.FromMilliseconds(120);
        private readonly Dictionary<string, IntPtr> icons = new(StringComparer.Ordinal);
        private bool iconsLoaded;
        private Tooltip? tooltip;
        private Vector2? tooltipOf;
        private DateTime tooltipSeen;
        private List<(SeenItem Item, Rule? Mark, Rule? Orb, List<Rule> Tags)> marks = new();
        private List<SeenItem>? matchedItems;
        private List<Rule>? matchedRules;

        private static uint Color(Vector3 color) => ImGui.ColorConvertFloat4ToU32(new Vector4(color, 1f));

        private static Vector3 LineColor(Rule rule) => Marks.Tiers.TryGetValue(rule.Tier, out var tier) ? tier.Line : ParseColor(rule.Color);

        // Pictures are optional: without one the orb's first letter is drawn.
        private void LoadIcons()
        {
            if (this.iconsLoaded) return;
            this.iconsLoaded = true;
            foreach (var name in Marks.Icons)
            {
                try
                {
                    using var stream = typeof(ItemHighlightCore).Assembly.GetManifestResourceStream(name);
                    if (stream == null) continue;
                    using var codec = SKCodec.Create(stream);
                    if (codec == null) continue;
                    var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
                    using var image = SKBitmap.Decode(codec, info);
                    Core.Overlay.AddOrGetImagePointer(IconKey + name, image, false, out var handle);
                    this.icons[name] = handle;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ItemHighlight] icon {name} could not be loaded: {ex.Message}");
                }
            }
        }

        private void UnloadIcons()
        {
            foreach (var name in this.icons.Keys) Core.Overlay.RemoveImage(IconKey + name);
            this.icons.Clear();
            this.iconsLoaded = false;
        }

        // Only when the items or the rules changed: hundreds of rules on a full tab are too much for every frame.
        private void MatchItems()
        {
            if (ReferenceEquals(this.matchedItems, this.seen) && ReferenceEquals(this.matchedRules, this.rules)) return;
            var active = this.filters?.Active(this.rules) ?? this.rules;
            this.marks = this.seen.Select(i => (i, RuleSet.FirstMatch(active, i.Item), RuleSet.FirstMatch(active, i.Item, true), RuleSet.Tags(active, i.Item)))
                .Where(m => m.Item2 != null || m.Item3 != null || m.Item4.Count > 0).ToList();
            this.matches.Clear();
            foreach (var rule in this.marks.SelectMany(m => m.Tags.Concat(new[] { m.Mark, m.Orb })))
            {
                if (rule != null) this.matches[rule] = this.matches.GetValueOrDefault(rule) + 1;
            }

            (this.matchedItems, this.matchedRules) = (this.seen, this.rules);
        }

        private void FindTooltip()
        {
            var now = DateTime.UtcNow;
            var found = this.marks.Count > 0 && (this.Settings.KeepTooltipClear || this.Settings.ShowDescriptions)
                ? TooltipReader.Read(Core.States.InGameStateObject.GameUi.Address)
                : null;
            if (found == null && now - this.tooltipSeen < TooltipGrace) return;
            if (found != null) this.tooltipSeen = now;
            this.tooltip = found;

            // Items are read again and again, so the place tells whether it is still the same one.
            this.tooltipOf = found == null ? null : this.Hovered()?.Position;
        }

        private void DrawMarks()
        {
            this.MatchItems();
            var draw = ImGui.GetBackgroundDrawList();
            var covered = this.Settings.KeepTooltipClear && this.tooltip != null ? this.tooltip.Covered : new List<Area>();
            foreach (var (item, mark, orb, tags) in this.marks)
            {
                // What a tooltip covers partly is drawn in pieces, each cut off at the tooltip's edge.
                foreach (var part in new Area(item.Position, item.Position + item.Size).Without(covered))
                {
                    draw.PushClipRect(part.Min, part.Max, true);
                    if (mark != null) this.DrawMark(draw, item, mark);
                    this.DrawTags(draw, item, tags, mark == null);
                    if (orb != null) this.DrawOrb(draw, item, orb);
                    draw.PopClipRect();
                }
            }
        }

        /// <summary>Writes why the hovered item is marked where the game shows its flavor text, or above the tooltip when it has none.</summary>
        private void DrawDescription()
        {
            if (!this.Settings.ShowDescriptions || this.tooltip is not { } tip || this.Hovered() is not { } hovered || hovered.Position != this.tooltipOf) return;
            var (_, mark, orb, tags) = this.marks.FirstOrDefault(m => ReferenceEquals(m.Item, hovered));
            var lines = new List<(string Text, Vector3 Color)>();
            if (mark != null) lines.Add((mark.DescriptionFor(hovered.Item, this.data!), LineColor(mark)));
            foreach (var tag in tags ?? new List<Rule>()) lines.Add((tag.DescriptionFor(hovered.Item, this.data!), LineColor(tag)));
            if (orb != null) lines.Add((orb.DescriptionFor(hovered.Item, this.data!), DescriptionColor));
            lines.RemoveAll(l => l.Text.Length == 0);
            if (lines.Count > 0) DrawLines(ImGui.GetBackgroundDrawList(), tip, lines);
        }

        private static void DrawLines(ImDrawListPtr draw, Tooltip tip, List<(string Text, Vector3 Color)> texts)
        {
            const float margin = 12f;
            var normal = ImGui.GetFontSize();
            var room = tip.Box.Max.X - tip.Box.Min.X - (margin * 2);
            float Width(string text, float size) => ImGui.CalcTextSize(text).X / normal * size;
            List<(string Text, Vector3 Color)> Wrap(float size) => texts.SelectMany(t => Split(t.Text, line => Width(line, size) <= room).Select(l => (l, t.Color))).ToList();

            // The biggest letters that still fit the place of the game's text.
            var size = tip.Flavor == null ? normal : MaxDescriptionSize;
            var lines = Wrap(size);
            while (tip.Flavor is { } place && size > MinDescriptionSize && lines.Count * size > place.Max.Y - place.Min.Y) lines = Wrap(--size);
            var height = lines.Count * size;
            var center = (tip.Box.Min.X + tip.Box.Max.X) / 2;
            var half = (lines.Max(l => Width(l.Text, size)) / 2) + 6;
            Area box;
            if (tip.Flavor is { } flavor)
            {
                box = new Area(new Vector2(Math.Min(flavor.Min.X, center - half), flavor.Min.Y),
                    new Vector2(Math.Max(flavor.Max.X, center + half), Math.Max(flavor.Max.Y, flavor.Min.Y + height)));
            }
            else
            {
                var top = tip.Box.Min.Y - height - 8 >= 0 ? tip.Box.Min.Y - height - 8 : tip.Box.Max.Y;
                box = new Area(new Vector2(center - half, top), new Vector2(center + half, top + height + 8));
            }

            draw.AddRectFilled(box.Min, box.Max, TooltipBack);
            var y = ((box.Min.Y + box.Max.Y) - height) / 2;
            foreach (var (text, color) in lines)
            {
                draw.AddText(ImGui.GetFont(), size, new Vector2(center - (Width(text, size) / 2), y), Color(color), text);
                y += size;
            }
        }

        private static IEnumerable<string> Split(string text, Func<string, bool> fits)
        {
            var line = string.Empty;
            foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var longer = line.Length == 0 ? word : $"{line} {word}";
                if (line.Length > 0 && !fits(longer))
                {
                    yield return line;
                    line = word;
                }
                else
                {
                    line = longer;
                }
            }

            if (line.Length > 0) yield return line;
        }

        private void DrawMark(ImDrawListPtr draw, SeenItem item, Rule rule)
        {
            var look = rule.Look;
            var thickness = look.Thickness;
            var inset = new Vector2(look.Inset + (thickness / 2));
            var (min, max) = (item.Position + inset, item.Position + item.Size - inset);
            DrawBorder(draw, min, max, look, Color(LineColor(rule)));
            var label = rule.LabelFor(item.Item);
            if (label.Length == 0) return;
            var scale = look.TextSize;
            var fontSize = ImGui.GetFontSize() * scale;
            var text = new Vector2(ImGui.CalcTextSize(label).X * scale, fontSize);
            var corner = min - new Vector2(thickness / 2);
            var end = corner + text + new Vector2(6, 1);
            if (Marks.Tiers.TryGetValue(rule.Tier, out var tier))
            {
                draw.AddRectFilled(corner, end, Color(tier.Back));
                draw.AddRect(corner, end, Color(tier.Border));
                draw.AddText(ImGui.GetFont(), fontSize, corner + new Vector2(3, 0), Color(tier.Text), label);
                return;
            }

            draw.AddRectFilled(corner, end, 0xC0000000u);
            draw.AddText(ImGui.GetFont(), fontSize, corner + new Vector2(3, 0), Color(ParseColor(rule.Color)), label);
        }

        /// <summary>Short texts at the bottom right, one above the other; the first one also gives an unmarked item its border.</summary>
        private void DrawTags(ImDrawListPtr draw, SeenItem item, List<Rule> tags, bool border)
        {
            if (tags.Count == 0) return;
            var look = tags[0].Look;
            var thickness = look.Thickness;
            var inset = new Vector2(look.Inset + (thickness / 2));
            var (min, max) = (item.Position + inset, item.Position + item.Size - inset);
            if (border) DrawBorder(draw, min, max, look, Color(LineColor(tags[0])));
            var scale = look.TextSize * 0.85f;
            var end = max + new Vector2(thickness / 2);
            foreach (var tag in tags)
            {
                var label = tag.LabelFor(item.Item);
                if (label.Length == 0) continue;
                var start = end - new Vector2((ImGui.CalcTextSize(label).X * scale) + 4, ImGui.GetFontSize() * scale);
                draw.AddRectFilled(start, end, 0xD0000000u);
                draw.AddText(ImGui.GetFont(), ImGui.GetFontSize() * scale, start + new Vector2(2, 0), Color(LineColor(tag)), label);
                end.Y = start.Y - 1;
            }
        }

        private static void DrawBorder(ImDrawListPtr draw, Vector2 min, Vector2 max, Look look, uint color)
        {
            var thickness = look.Thickness;
            switch (look.Border)
            {
                case BorderStyle.Dotted:
                    var gap = Math.Max(4f, thickness * 3f);
                    var side = new Vector2(thickness / 2);
                    void Dots(Vector2 from, Vector2 to)
                    {
                        var steps = Math.Max(1, (int)MathF.Round((to - from).Length() / gap));
                        for (var i = 0; i < steps; i++)
                        {
                            var at = Vector2.Lerp(from, to, i / (float)steps);
                            draw.AddRectFilled(at - side, at + side, color);
                        }
                    }

                    var (right, left) = (new Vector2(max.X, min.Y), new Vector2(min.X, max.Y));
                    Dots(min, right);
                    Dots(right, max);
                    Dots(max, left);
                    Dots(left, min);
                    break;
                case BorderStyle.Corners:
                    var length = Math.Min(max.X - min.X, max.Y - min.Y) * 0.25f;
                    foreach (var (corner, x, y) in new[] { (min, 1f, 1f), (new Vector2(max.X, min.Y), -1f, 1f), (max, -1f, -1f), (new Vector2(min.X, max.Y), 1f, -1f) })
                    {
                        draw.AddLine(corner, corner + new Vector2(length * x, 0), color, thickness);
                        draw.AddLine(corner, corner + new Vector2(0, length * y), color, thickness);
                    }

                    break;
                default:
                    draw.AddRect(min, max, color, 0f, ImDrawFlags.None, thickness);
                    break;
            }
        }

        /// <summary>The orb goes to the bottom left: the game writes stack sizes at the bottom right, and prices are at the top.</summary>
        private void DrawOrb(ImDrawListPtr draw, SeenItem item, Rule rule)
        {
            if (rule.Icon == Marks.NoOrb) return;
            // Tall items such as gear get the same size as one-slot ones.
            var size = Math.Min(item.Size.X, item.Size.Y) * rule.Look.OrbSize;
            var from = new Vector2(item.Position.X + 3, item.Position.Y + item.Size.Y - size - 3);
            var middle = from + new Vector2(size / 2);
            if (this.icons.TryGetValue(rule.Icon, out var picture) && picture != IntPtr.Zero)
            {
                // A black outline of one pixel: a Vaal Orb is as red as the waystones it is shown on.
                for (var x = -1; x <= 1; x++)
                {
                    for (var y = -1; y <= 1; y++)
                    {
                        var shifted = from + new Vector2(x, y);
                        if (x != 0 || y != 0) draw.AddImage(picture, shifted, shifted + new Vector2(size), Vector2.Zero, Vector2.One, 0xFF000000u);
                    }
                }

                draw.AddImage(picture, from, from + new Vector2(size));
                return;
            }

            var letter = rule.Icon[..1].ToUpperInvariant();
            draw.AddText(middle - (ImGui.CalcTextSize(letter) / 2), Color(Vector3.One), letter);
        }
    }
}
