using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Game;
using UnityEngine;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// All colours of the mod in one place. Map markers are dark, to stand out on the terrain.
    /// The panel is light: pastel tints of the game's own service colours, with dark text.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Dark = new(0.04f, 0.12f, 0.12f, 1f);
        public static readonly Color DarkOutline = new(0.02f, 0.06f, 0.06f, 1f);
        public static readonly Color Pill = new(0.04f, 0.12f, 0.12f, 0.92f);

        // Panel surfaces
        public static readonly Color Sheet = Hex("#E6EFEA");
        public static readonly Color ListBackground = Hex("#D5E3DD");
        public static readonly Color RowBackground = Hex("#F7FAF7");
        public static readonly Color SelectedRow = Hex("#CDE7E1");
        public static readonly Color ButtonBackground = Hex("#BFDAD3");
        public static readonly Color ActiveButton = Hex("#23686A");
        public static readonly Color Track = Hex("#B9CBC5");

        // Panel text. All of them are readable on the light surfaces above.
        // Window title bar: teal with light text (contrast about 5.4 : 1).
        public static readonly Color Header = Hex("#2E6F6A");
        public static readonly Color HeaderInk = Hex("#F3ECD9");
        public static readonly Color Ink = Hex("#16343A");
        public static readonly Color InkOnActive = Hex("#FFFFFF");
        public static readonly Color InkMuted = Hex("#3E5653");   // At least 4.5 : 1, also on a chosen category card
        public static readonly Color InkRed = Hex("#A8231B");
        public static readonly Color InkAmber = Hex("#7A4A00");
        public static readonly Color InkGreen = Hex("#1B6135");
        public static readonly Color InkBlue = Hex("#1C568F");
        public static readonly Color InkWatch = Hex("#7A6200");   // Text of "watch" on the light panel (dark yellow)

        // SPEC v8.3 level chips: Ok green, Watch yellow, Warning orange, Critical red.
        public static readonly Color ChipOk = Hex("#1B6135");
        public static readonly Color ChipWatch = Hex("#E6C34A");
        public static readonly Color ChipWarning = Hex("#E8892B");
        public static readonly Color ChipCritical = Hex("#A8231B");

        /// <summary>The red of the count badges: white on this red is 5.6:1 (WCAG AA asks 4.5:1). It does not change with the severity.</summary>
        public static readonly Color BadgeRed = Hex("#C62828");

        /// <summary>The ring around a badge.</summary>
        public static readonly Color BadgeRing = Hex("#FFFFFF");

        /// <summary>Chip colour of a level, and the colour of its text (dark on yellow and orange).</summary>
        public static Color ChipOf(Severity level)
        {
            return level switch
            {
                Severity.Critical => ChipCritical,
                Severity.Warning => ChipWarning,
                Severity.Watch => ChipWatch,
                _ => ChipOk,
            };
        }

        public static Color ChipInkOf(Severity level)
        {
            return level is Severity.Watch or Severity.Warning ? Hex("#1E1A0E") : InkOnActive;
        }

        // Map markers
        public static readonly Color Grey = Hex("#8a9694");

        public static readonly Color Red = new(1f, 0.35f, 0.29f);
        public static readonly Color Gold = new(1f, 0.85f, 0.29f);
        public static readonly Color Green = new(0.43f, 0.87f, 0.42f);
        public static readonly Color Blue = new(0.35f, 0.6f, 1f);

        /// <summary>Red and gold of the game's status colours on the map. The fixed colours are the fallback.</summary>
        /// <summary>Map colours of the alerts in the "all city alerts" focus (not severity colours).</summary>
        public static readonly Color[] AlertColours =
        {
            Hex("#2F80ED"), Hex("#9B51E0"), Hex("#00A99D"), Hex("#E84393"), Hex("#F2994A"), Hex("#C9A227"),
        };

        public static Color MapRed => ColorManager._ != null ? ColorManager._.lightRedSG : Red;
        public static Color MapGold => ColorManager._ != null ? ColorManager._.lightGoldSG : Gold;

        /// <summary>The game's own colour of the service type, with a fallback when the game has none.</summary>
        public static Color ForCategory(Category category)
        {
            // Some game estate colours come out grey: those fall back to the mod's own soft palette.
            Color? game = GameServices.ColorOf(category);
            return game.HasValue && Saturation(game.Value) >= MinSaturation ? game.Value : FallbackFor(category);
        }

        private const float MinSaturation = 0.3f;

        private static float Saturation(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return max <= 0f ? 0f : (max - min) / max;
        }

        /// <summary>Colour of one building: schools are shaded by their level, the rest use their category colour.</summary>
        /// <summary>
        /// Colour of one building. Sub-types have their own colours (education levels, security, waste):
        /// the levels must be clearly different on the map and in the rings. Others use their category colour.
        /// </summary>
        public static Color ForBuilding(Category category, ServiceKind kind)
        {
            switch (kind)
            {
                case ServiceKind.Elementary: return Hex("#4FC3F7");   // Primary: light sky blue
                case ServiceKind.HighSchool: return Hex("#1E5BD8");   // Secondary: strong blue
                case ServiceKind.University: return Hex("#7B3FD0");   // Higher: violet
                case ServiceKind.Police: return Hex("#8E7CF0");
                case ServiceKind.Prison: return Hex("#5A4A8C");
                case ServiceKind.Landfill: return Hex("#A07850");
                case ServiceKind.Recycling: return Hex("#4CAF7A");
                default: return ForCategory(category);
            }
        }

        /// <summary>Pastel card background of a category. The active card has a stronger tint.</summary>
        public static Color CardTint(Category category, bool active)
        {
            return Color.Lerp(Color.white, ForCategory(category), active ? 0.42f : 0.22f);
        }

        /// <summary>Darker version of the category colour, for icons on the light cards.</summary>
        public static Color IconTint(Category category)
        {
            return Color.Lerp(ForCategory(category), Ink, 0.55f);
        }

        private static Color FallbackFor(Category category)
        {
            return category switch
            {
                Category.Education => Hex("#5b9cff"),
                Category.Health => Hex("#ff7eb6"),
                Category.Security => Hex("#9b9bff"),
                Category.Energy => Hex("#ffd84a"),
                Category.Water => Hex("#38e1ef"),
                Category.Waste => Hex("#c49a6c"),
                Category.Nature => Hex("#6fdc6a"),
                Category.Transport => Hex("#ff9a3c"),
                _ => Color.white,
            };
        }

        /// <summary>Colour of a usage band on the map: the game's own status colours.</summary>
        public static Color ForUsage(UsageLevel level)
        {
            ColorManager cm = ColorManager._;
            return level switch
            {
                UsageLevel.Over => cm != null ? cm.lightRedSG : Red,
                UsageLevel.Full => Hex("#E8892B"),
                UsageLevel.Watch => cm != null ? cm.lightGoldSG : Gold,
                UsageLevel.Good => cm != null ? cm.lightGreenSG : Green,
                UsageLevel.Low => cm != null ? cm.lightBlueSG : Blue,
                _ => Grey,
            };
        }

        /// <summary>Colour of a usage bar in the light panel.</summary>
        public static Color UsageBar(UsageLevel level)
        {
            return level switch
            {
                UsageLevel.Over => Hex("#D9534A"),
                UsageLevel.Full => Hex("#E8892B"),
                UsageLevel.Watch => Hex("#E6C34A"),
                UsageLevel.Good => Hex("#3E9E63"),
                UsageLevel.Low => Hex("#3F86C9"),
                _ => Hex("#8A9694"),
            };
        }

        /// <summary>Colour of the nature bar in the light panel: green from 50, gold from 35, red below.</summary>
        public static Color NatureBar(NatureBand band)
        {
            return band switch
            {
                NatureBand.Good => UsageBar(UsageLevel.Good),
                NatureBand.Fair => UsageBar(UsageLevel.Watch),
                _ => UsageBar(UsageLevel.Over),
            };
        }

        /// <summary>Colour of a severity in the light panel, used for tags and the card bars.</summary>
        public static Color ForSeverity(Severity severity)
        {
            return severity switch
            {
                Severity.Critical => InkRed,
                Severity.Warning => Hex("#B35A00"),
                Severity.Watch => InkWatch,
                Severity.Info => InkBlue,
                _ => InkGreen,
            };
        }

        public static Color Hex(string html)
        {
            _ = ColorUtility.TryParseHtmlString(html, out Color color);
            return color;
        }

        /// <summary>Body ink of the header counts (SPEC v8.5): #2B2B2B.</summary>
        public static readonly Color HeaderBody = Hex("#2B2B2B");

        /// <summary>A header count in its level colour, kept near the body ink: 35 % level + 65 % #2B2B2B.</summary>
        public static Color HeaderTint(Color level)
        {
            Color c = Color.Lerp(HeaderBody, level, 0.35f);
            c.a = 1f;
            return c;
        }
    }
}
