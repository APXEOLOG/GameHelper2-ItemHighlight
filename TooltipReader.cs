// <copyright file="TooltipReader.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using System.Numerics;
    using GameHelper.Plugin;
    using GameHelper.RemoteObjects.UiElement;
    using GameOffsets.Objects.UiElement;

    /// <summary>A rectangle on the screen.</summary>
    internal readonly record struct Area(Vector2 Min, Vector2 Max)
    {
        /// <summary>The parts of this area that none of the others cover.</summary>
        public List<Area> Without(IEnumerable<Area> others)
        {
            var left = new List<Area> { this };
            foreach (var other in others) left = left.SelectMany(a => a.Without(other)).ToList();
            return left;
        }

        private IEnumerable<Area> Without(Area other)
        {
            var min = Vector2.Max(this.Min, other.Min);
            var max = Vector2.Min(this.Max, other.Max);
            if (min.X >= max.X || min.Y >= max.Y)
            {
                yield return this;
                yield break;
            }

            if (min.Y > this.Min.Y) yield return new Area(this.Min, new Vector2(this.Max.X, min.Y));
            if (max.Y < this.Max.Y) yield return new Area(new Vector2(this.Min.X, max.Y), this.Max);
            if (min.X > this.Min.X) yield return new Area(new Vector2(this.Min.X, min.Y), new Vector2(min.X, max.Y));
            if (max.X < this.Max.X) yield return new Area(new Vector2(max.X, min.Y), new Vector2(this.Max.X, max.Y));
        }
    }

    /// <summary>The game's tooltip.</summary>
    /// <param name="Box">The tooltip itself.</param>
    /// <param name="Covered">Everything that is over the panels: the tooltip, one next to it, and the list of keys.</param>
    /// <param name="Flavor">The place of the item's flavor text or instructions, at the bottom; null when it has none.</param>
    internal sealed record Tooltip(Area Box, List<Area> Covered, Area? Flavor);

    /// <summary>Finds what the game shows over its panels for the hovered item: the tooltip and the list of keys next to it.</summary>
    internal static class TooltipReader
    {
        // PoE2 1.0.1. The tooltip isn't a child of the UI's root; the hovered element links to it, and it names that element as its parent.
        private const int UiContext = 0x90;
        private const int HoveredElement = 0x770;
        private const int KeyHints = 0x7E0;
        private const int TooltipLink = 0x120;

        /// <summary>Shorter texts are notes such as "Corrupted", which must stay readable.</summary>
        private const int MinFlavorLength = 25;

        /// <summary>The open tooltip, or null.</summary>
        public static Tooltip? Read(IntPtr gameUi)
        {
            var areas = new List<Area>();
            if (!Pointer(gameUi, UiContext, out var context) || !Pointer(context, HoveredElement, out var hovered) ||
                !Pointer(hovered, TooltipLink, out var link) || !Pointer(link, 0, out var tooltip) ||
                !Visible(tooltip, out var ui) || ui.ParentPtr != hovered) return null;
            Add(tooltip);
            if (areas.Count == 0) return null;
            var box = areas[0];

            // Gear can show the equipped item next to it.
            var children = Mem.ReadPtrVector(ui.ChildrensPtr);
            foreach (var child in children.Take(8))
            {
                if (Visible(child, out _)) Add(child);
            }

            if (Pointer(context, KeyHints, out var hints) && Visible(hints, out _)) Add(hints);
            return new Tooltip(box, areas, children.Length > 0 ? FindFlavor(children[0]) : null);

            void Add(IntPtr element)
            {
                if (PluginUiElementReflection.TryGetAbsoluteRect(element, out var position, out var size)) areas.Add(new Area(position, position + size));
            }
        }

        /// <summary>
        ///     An item's tooltip has a heading and a body. In the body, lists of mods have parts of their own; the flavor
        ///     text is the last long text without any. No words are looked at, so it works in every language.
        /// </summary>
        private static Area? FindFlavor(IntPtr item)
        {
            if (!Visible(item, out var ui) || Mem.ReadPtrVector(ui.ChildrensPtr) is not { Length: >= 2 and <= 8 } parts || !Visible(parts[1], out var body)) return null;
            foreach (var line in Mem.ReadPtrVector(body.ChildrensPtr).Take(40).Reverse())
            {
                if (!Visible(line, out var label) || label.ChildrensPtr.First != label.ChildrensPtr.Last) continue;
                if (UiElementBase.ReadLabelText(line).Length < MinFlavorLength) continue;
                return PluginUiElementReflection.TryGetAbsoluteRect(line, out var position, out var size) ? new Area(position, position + size) : null;
            }

            return null;
        }

        private static bool Pointer(IntPtr address, int offset, out IntPtr value) =>
            Mem.TryRead(address + offset, out value) && value != IntPtr.Zero;

        private static bool Visible(IntPtr element, out UiElementBaseOffset ui) =>
            Mem.TryRead(element, out ui) && ui.Self == element && UiElementBaseFuncs.IsVisibleChecker(ui.Flags);
    }
}
