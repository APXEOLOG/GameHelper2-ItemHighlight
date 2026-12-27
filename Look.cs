// <copyright file="Look.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using Newtonsoft.Json;
    using Newtonsoft.Json.Converters;
    using Newtonsoft.Json.Linq;

    /// <summary>How a border is drawn.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum BorderStyle
    {
        /// <summary>A thin line all around.</summary>
        Line,

        /// <summary>Dots all around.</summary>
        Dotted,

        /// <summary>Only the four corners.</summary>
        Corners,
    }

    /// <summary>How the marks of a filter are drawn. It is part of the filter, so its author decides.</summary>
    internal sealed class Look
    {
        public const float MinThickness = 1f, MaxThickness = 6f, MinInset = 0f, MaxInset = 12f;
        public const float MinOrb = 0.25f, MaxOrb = 0.7f, MinText = 0.5f, MaxText = 1.5f;

        /// <summary>For rules that aren't part of a filter.</summary>
        public static readonly Look Default = new();

        [JsonProperty("border")]
        public BorderStyle Border = BorderStyle.Line;

        /// <summary>Border thickness in pixels.</summary>
        [JsonProperty("thickness")]
        public float Thickness = 1.5f;

        /// <summary>How far inside the item's cell the border is, in pixels, so that the game's own frame stays visible.</summary>
        [JsonProperty("inset")]
        public float Inset = 5f;

        /// <summary>Text size of the labels, as a share of the overlay's.</summary>
        [JsonProperty("textSize")]
        public float TextSize = 0.8f;

        /// <summary>Size of the orb icons, as a share of a one-slot cell.</summary>
        [JsonProperty("orbSize")]
        public float OrbSize = 0.42f;

        /// <summary>Reads what is there and usable. Unlike in a rule, something unknown does no harm here.</summary>
        public static Look Read(JToken? token)
        {
            var look = new Look();
            if (token is not JObject json) return look;
            float Number(string key, float usual, float min, float max) =>
                json[key] is { Type: JTokenType.Integer or JTokenType.Float } value && double.TryParse(value.ToString(Formatting.None), System.Globalization.CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
                    ? (float)Math.Clamp(number, min, max)
                    : usual;
            if (json["border"] is JValue { Type: JTokenType.String } border && Enum.TryParse<BorderStyle>((string)border!, true, out var style) && Enum.IsDefined(style)) look.Border = style;
            look.Thickness = Number("thickness", look.Thickness, MinThickness, MaxThickness);
            look.Inset = Number("inset", look.Inset, MinInset, MaxInset);
            look.TextSize = Number("textSize", look.TextSize, MinText, MaxText);
            look.OrbSize = Number("orbSize", look.OrbSize, MinOrb, MaxOrb);
            return look;
        }
    }
}
