// <copyright file="PanelReader.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using System.Collections.Concurrent;
    using System.Numerics;
    using System.Reflection;
    using System.Text;
    using GameHelper;
    using GameHelper.Plugin;
    using GameHelper.RemoteObjects.Components;
    using GameHelper.RemoteObjects.States.InGameStateObjects;
    using GameOffsets.Natives;
    using GameOffsets.Objects.Components;
    using GameOffsets.Objects.UiElement;

    /// <summary>An item and where it is on the screen.</summary>
    internal sealed record SeenItem(ItemInfo Item, Vector2 Position, Vector2 Size);

    /// <summary>
    ///     Read-only access to the items shown in the game's side panels (stash, inventory, equipment) and in the War Spoils window.
    ///     An item's address is in the UI element that shows it, at <see cref="ItemOffset" />.
    /// </summary>
    internal static class PanelReader
    {
        private const int ItemOffset = 0x4E0;

        /// <summary>In the item's Base component; bit 0 is set on corrupted items (PoE2 1.0.1).</summary>
        private const int CorruptedOffset = 0xC7;
        private const int MaxElements = 10_000;
        private const int MaxItemMods = 64;

        // In a mod's row of the game's table: its id, and its type's row (whose first field is the type's id).
        private const int ModTypeOffset = 0xA;
        private static readonly ConcurrentDictionary<IntPtr, (string Id, string Type)> ModNames = new();
        private static long namesOf;

        /// <summary>What a scrolled list hides, and how far it is scrolled.</summary>
        private readonly record struct Scroll(float Offset, float Top, float Bottom)
        {
            public static readonly Scroll None = new(0, float.NegativeInfinity, float.PositiveInfinity);
        }

        /// <summary>The items visible in a panel.</summary>
        public static List<SeenItem> Read(IntPtr panel, Vector2 panelPosition, Vector2 panelSize, GameData data)
        {
            // The table moves when the game restarts.
            long process = Core.Process.Pid;
            if (Interlocked.Exchange(ref namesOf, process) != process) ModNames.Clear();

            var found = new List<SeenItem>();
            var queue = new Queue<(IntPtr Element, IntPtr Parent, Scroll Scroll)>();
            var visited = new HashSet<IntPtr>();
            var read = new HashSet<IntPtr>();
            queue.Enqueue((panel, IntPtr.Zero, Scroll.None));
            while (queue.Count > 0 && visited.Count < MaxElements)
            {
                var (element, parent, scroll) = queue.Dequeue();
                if (element == IntPtr.Zero || !visited.Add(element)) continue;
                if (!Mem.TryRead<UiElementBaseOffset>(element, out var ui) || !UiElementBaseFuncs.IsVisibleChecker(ui.Flags)) continue;
                var children = Mem.ReadPtrVector(ui.ChildrensPtr);
                var inner = FindScroll(children);
                for (var i = 0; i < children.Length; i++) queue.Enqueue((children[i], element, inner != null && i == 1 ? inner.Value : scroll));

                // Special tabs have hidden copies of their items, so only a usable place counts as read.
                if (!Mem.TryRead<IntPtr>(element + ItemOffset, out var address) || address == IntPtr.Zero || read.Contains(address)) continue;
                if (!PluginUiElementReflection.TryValidateItemAddress(address, out _, out _)) continue;
                if (!FindPlace(element, parent, scroll, out var position, out var size)) continue;
                var center = position + (size / 2);
                if (center.X < panelPosition.X || center.X > panelPosition.X + panelSize.X) continue;
                if (center.Y < Math.Max(panelPosition.Y, scroll.Top) || center.Y > Math.Min(panelPosition.Y + panelSize.Y, scroll.Bottom)) continue;
                if (ReadItem(address, data) is not { } item) continue;
                read.Add(address);
                found.Add(new SeenItem(item, position, size));
            }

            return found;
        }

        private static ItemInfo? ReadItem(IntPtr address, GameData data)
        {
            Item? item;
            try
            {
                item = Activator.CreateInstance(typeof(Item), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { address }, null) as Item;
            }
            catch (TargetInvocationException)
            {
                return null;
            }

            if (item is not { IsValid: true } || !item.Path.StartsWith("Metadata/Items", StringComparison.Ordinal)) return null;
            var info = data.Bases.GetValueOrDefault(item.Path);
            var name = info?.Name ?? (item.TryGetComponent<Base>(out var itemBase) ? itemBase.BaseItemName : item.Path);
            var rarity = 0;
            var corrupted = item.TryGetComponent<Base>(out var baseOfItem) && Mem.TryRead<byte>(baseOfItem.Address + CorruptedOffset, out var flags) && (flags & 1) != 0;
            var mods = new List<ItemMod>();
            if (item.TryGetComponent<Mods>(out var component) && Mem.TryRead<ModsOffsets>(component.Address, out var offsets))
            {
                rarity = offsets.Details0.Rarity;
                var all = offsets.Details0.Mods;
                AddMods(all.ExplicitMods, true, mods, data);
                foreach (var list in new[] { all.ImplicitMods, all.EnchantMods, all.HellscapeMods, all.CrucibleMods }) AddMods(list, false, mods, data);
            }

            return new ItemInfo(item.Path, name, info?.ClassId ?? string.Empty, rarity, mods, corrupted).WithTotals(data);
        }

        private static void AddMods(StdVector list, bool isExplicit, List<ItemMod> mods, GameData data)
        {
            foreach (var mod in ReadVector<ModArrayStruct>(list, 0x40))
            {
                if (mod.ModsPtr == IntPtr.Zero) continue;
                if (!ModNames.TryGetValue(mod.ModsPtr, out var name))
                {
                    var type = Mem.TryRead<IntPtr>(mod.ModsPtr + ModTypeOffset, out var row) ? ReadText(row) : string.Empty;
                    name = (ReadText(mod.ModsPtr), type);
                    if (name.Id.Length == 0) continue;
                    ModNames[mod.ModsPtr] = name;
                }

                mods.Add(ItemMod.From(name.Id, name.Type.Length > 0 ? name.Type : name.Id, ReadVector<int>(mod.Values, 4), data, isExplicit));
            }
        }

        private static T[] ReadVector<T>(StdVector vector, int size)
            where T : struct
        {
            var count = vector.TotalElements(size);
            return vector.First == IntPtr.Zero || count is <= 0 or > MaxItemMods ? Array.Empty<T>() : Mem.ReadArray<T>(vector.First, (int)count);
        }

        /// <summary>The text a row's first field points at.</summary>
        private static string ReadText(IntPtr row)
        {
            if (!Mem.TryRead<IntPtr>(row, out var address) || address == IntPtr.Zero) return string.Empty;
            var text = Encoding.Unicode.GetString(Mem.ReadArray<byte>(address, 256));
            var end = text.IndexOf('\0');
            return end is > 0 && text.AsSpan(0, end).IndexOfAnyExceptInRange(' ', '~') < 0 ? text[..end] : string.Empty;
        }

        private static bool FindPlace(IntPtr element, IntPtr parent, Scroll scroll, out Vector2 position, out Vector2 size)
        {
            if (!PluginUiElementReflection.TryGetAbsoluteRect(element, out position, out size)) return false;

            // Special tabs can keep the item on a small child while its parent is the visible cell.
            if (parent != IntPtr.Zero && PluginUiElementReflection.TryGetAbsoluteRect(parent, out var parentPosition, out var parentSize) &&
                parentSize.X >= 20f && parentSize.Y >= 20f &&
                ((parentSize.X <= 160f && parentSize.Y <= 256f) || (parentSize.X <= 256f && parentSize.Y <= 160f)))
            {
                (position, size) = (parentPosition, parentSize);
            }

            position.Y -= scroll.Offset;
            return true;
        }

        /// <summary>
        ///     If these are the parts of a scrolled list ([1] the content, [2] the scrollbar with its thumb
        ///     at [0]), how far it is scrolled: the game doesn't move the content's own position.
        /// </summary>
        private static Scroll? FindScroll(IntPtr[] parts)
        {
            if (parts.Length <= 2 || !Mem.TryRead<UiElementBaseOffset>(parts[2], out var bar) || !UiElementBaseFuncs.IsVisibleChecker(bar.Flags)) return null;
            var thumb = Mem.ReadPtrVector(bar.ChildrensPtr).FirstOrDefault();
            if (thumb == IntPtr.Zero ||
                !PluginUiElementReflection.TryGetAbsoluteRect(parts[1], out var contentPosition, out var contentSize) ||
                !PluginUiElementReflection.TryGetAbsoluteRect(parts[2], out var barPosition, out var barSize) ||
                !PluginUiElementReflection.TryGetAbsoluteRect(thumb, out var thumbPosition, out var thumbSize)) return null;

            // The shape of a scrollbar, so that other lists of three parts aren't taken for one.
            if (barSize.X is < 4f or > 64f || barSize.Y < 40f || thumbSize.X < 2f || thumbSize.X > barSize.X * 1.5f ||
                thumbSize.Y < 8f || thumbSize.Y >= barSize.Y || contentSize.Y <= barSize.Y + 1f || barPosition.X < contentPosition.X ||
                thumbPosition.Y < barPosition.Y - 2f || thumbPosition.Y + thumbSize.Y > barPosition.Y + barSize.Y + 2f) return null;
            var progress = Math.Clamp((thumbPosition.Y - barPosition.Y) / (barSize.Y - thumbSize.Y), 0f, 1f);
            return new Scroll(progress * (contentSize.Y - barSize.Y), barPosition.Y, barPosition.Y + barSize.Y);
        }
    }
}
