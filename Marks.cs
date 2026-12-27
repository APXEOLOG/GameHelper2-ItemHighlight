// <copyright file="Marks.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using System.Numerics;

    /// <summary>The colors of a price tier.</summary>
    /// <param name="Text">The tag's text.</param>
    /// <param name="Border">The tag's border.</param>
    /// <param name="Back">The tag's background.</param>
    /// <param name="Line">The border around the item.</param>
    internal sealed record TierStyle(Vector3 Text, Vector3 Border, Vector3 Back, Vector3 Line);

    /// <summary>The fixed looks a rule can choose.</summary>
    internal static class Marks
    {
        private static readonly Vector3 Black = Vector3.Zero;
        private static readonly Vector3 White = Vector3.One;
        private static readonly Vector3 Red = Rgb(255, 0, 0);

        /// <summary>NeverSink's currency tiers, so that a tablet's price looks like a drop of that value.</summary>
        public static readonly IReadOnlyDictionary<string, TierStyle> Tiers = new Dictionary<string, TierStyle>(StringComparer.Ordinal)
        {
            ["S"] = new(Red, Red, White, Red),
            ["A"] = new(White, White, Rgb(245, 105, 90), White),
            ["B"] = new(Black, Black, Rgb(245, 105, 90), Rgb(245, 105, 90)),
            ["C"] = new(Black, Black, Rgb(245, 139, 87), Rgb(245, 139, 87)),
            ["D"] = new(Black, Black, Rgb(240, 180, 100), Rgb(240, 180, 100)),
        };

        /// <summary>Shows nothing, and keeps the orb rules below it from marking the item.</summary>
        public const string NoOrb = "novaal";

        /// <summary>The orbs a rule can show; also the names of the embedded pictures.</summary>
        public static readonly string[] Icons = { "transmute", "augment", "regal", "alchemy", "exalt", "vaal", NoOrb };

        private static Vector3 Rgb(int r, int g, int b) => new Vector3(r, g, b) / 255f;
    }
}
