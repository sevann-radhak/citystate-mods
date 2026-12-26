using CityAdvisor.src.Core.Analysis;

namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// The colour of each kind of building, and the colour of the icon on it (2.0.0). Pure logic: a test measures every pair.
    /// </summary>
    public static class KindColours
    {
        /// <summary>The dark icon on a badge (the same colour as Palette.Dark).</summary>
        public const string DarkGlyph = "#0A1F1F";

        public const string LightGlyph = "#FFFFFF";

        /// <summary>The own colour of a kind; null for None: that building has the colour of its category.</summary>
        public static string HexOf(ServiceKind kind)
        {
            switch (kind)
            {
                case ServiceKind.Elementary: return "#4FC3F7";   // Primary: light sky blue
                case ServiceKind.HighSchool: return "#1E5BD8";   // Secondary: strong blue
                case ServiceKind.University: return "#7B3FD0";   // Higher: violet
                case ServiceKind.Police: return "#8E7CF0";
                case ServiceKind.Fire: return "#CD3420";         // 1.7.1: darker than the red of the status rings
                case ServiceKind.Prison: return "#5A4A8C";
                case ServiceKind.Landfill: return "#A07850";
                case ServiceKind.Recycling: return "#4CAF7A";
                default: return null;
            }
        }

        /// <summary>
        /// The colour of the icon on a badge: the one of the two that is easier to see on it. White on the secondary school, the university,
        /// the fire station and the prison; dark on the others. The category colours are all light: dark.
        /// </summary>
        public static string GlyphOn(ServiceKind kind)
        {
            string fill = HexOf(kind);
            return fill != null && ThemeColors.Contrast(LightGlyph, fill) > ThemeColors.Contrast(DarkGlyph, fill) ? LightGlyph : DarkGlyph;
        }

        /// <summary>
        /// 2.0.0: the colour of an icon on the dark disc of a gauge or a map marker (<see cref="DarkDisc"/>). Lighter than <see cref="HexOf"/>
        /// where that one is too dark. A building without a kind has the colour of its category.
        /// </summary>
        public static string OnDark(Category category, ServiceKind kind)
        {
            switch (kind)
            {
                case ServiceKind.Elementary: return "#4FC3F7";
                case ServiceKind.HighSchool: return "#5C8DFF";
                case ServiceKind.University: return "#A67BF0";
                case ServiceKind.Police: return "#9B9BFF";
                case ServiceKind.Fire: return "#F2604B";
                case ServiceKind.Prison: return "#8A7CC4";
                case ServiceKind.Landfill: return "#C49A6C";
                case ServiceKind.Recycling: return "#5CC48C";
            }

            switch (category)
            {
                case Category.Education: return "#5B9CFF";
                case Category.Health: return "#FF7EB6";
                case Category.Security: return "#9B9BFF";
                case Category.Energy: return "#FFD84A";
                case Category.Water: return "#38E1EF";
                case Category.Waste: return "#5CC48C";
                case Category.Nature: return "#7EDB7A";
                case Category.Transport: return "#FF9A3C";
                default: return LightGlyph;
            }
        }

        /// <summary>The dark disc of the gauges and of the map markers (these are the same in the two themes).</summary>
        public static string DarkDisc => ThemeColors.Hex(UiTheme.Dark, ColorRole.ButtonBackground);

        /// <summary>The empty line of a gauge on the dark disc.</summary>
        public static string DarkTrack => ThemeColors.Hex(UiTheme.Dark, ColorRole.Track);

        /// <summary>The share of the body ink in an icon on the white disc of the light theme.</summary>
        public const double LightDiscMix = 0.45;

        /// <summary>The colour of an icon on the disc of a gauge in the panel: a dark disc or, in the light theme, a white one.</summary>
        public static string OnDisc(UiTheme theme, Category category, ServiceKind kind)
        {
            string hex = OnDark(category, kind);
            return theme == UiTheme.Dark ? hex : ThemeColors.Mix(hex, ThemeColors.Hex(UiTheme.Light, ColorRole.Ink), LightDiscMix);
        }
    }
}
