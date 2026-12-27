// <copyright file="ItemHighlightSettings.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using ClickableTransparentOverlay.Win32;
    using GameHelper.Plugin;

    /// <summary><see cref="ItemHighlightCore" /> settings. The rules are in their own file, rules.json, and what they look like is part of each filter.</summary>
    public sealed class ItemHighlightSettings : IPSettings
    {
        /// <summary>Mark items in the left panel: the stash and other windows there.</summary>
        public bool MarkStash = true;

        /// <summary>Mark items in the right panel: the inventory and equipment.</summary>
        public bool MarkInventory = true;

        /// <summary>Mark items in the window where you choose War Spoils.</summary>
        public bool MarkWarSpoils = true;

        /// <summary>Don't draw over the game's tooltip.</summary>
        public bool KeepTooltipClear = true;

        /// <summary>Show the rules' descriptions in the game's tooltip.</summary>
        public bool ShowDescriptions = true;

        /// <summary>Show the button that opens the rules next to the inventory.</summary>
        public bool ShowButton = true;

        /// <summary>Text size in the rules window, as a share of the overlay's.</summary>
        public float TextScale = 0.85f;

        /// <summary>Whether <see cref="NewRuleKey" /> does anything; off, so that a key pressed for something else makes no rules.</summary>
        public bool UseNewRuleKey = false;

        /// <summary>Makes a rule from the hovered item.</summary>
        public VK NewRuleKey = VK.F6;
    }
}
