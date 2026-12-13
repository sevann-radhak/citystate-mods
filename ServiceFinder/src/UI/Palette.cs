using ServiceFinder.src.Core.Domain;
using UnityEngine;

namespace ServiceFinder.src.UI
{
    /// <summary>All colours of the mod in one place. Status colours follow the game's own palette.</summary>
    public static class Palette
    {
        public static readonly Color Dark = new(0.04f, 0.12f, 0.12f, 1f);
        public static readonly Color DarkOutline = new(0.02f, 0.06f, 0.06f, 1f);
        public static readonly Color Pill = new(0.04f, 0.12f, 0.12f, 0.92f);
        public static readonly Color PanelBackground = new(0.04f, 0.12f, 0.12f, 0.92f);
        public static readonly Color CardBackground = new(0.07f, 0.20f, 0.20f, 1f);
        public static readonly Color ActiveBackground = new(0.12f, 0.34f, 0.33f, 1f);
        public static readonly Color Track = new(0.02f, 0.07f, 0.07f, 1f);
        public static readonly Color Grey = Hex("#8a9694");

        public static readonly Color Red = new(1f, 0.35f, 0.29f);
        public static readonly Color Gold = new(1f, 0.85f, 0.29f);
        public static readonly Color Green = new(0.43f, 0.87f, 0.42f);
        public static readonly Color Blue = new(0.35f, 0.6f, 1f);

        /// <summary>Category colours from the v2 design.</summary>
        public static Color ForCategory(Category category)
        {
            return category switch
            {
                Category.Education => Hex("#5b9cff"),
                Category.Health => Hex("#ff7eb6"),
                Category.Security => Hex("#9b9bff"),
                Category.Energy => Hex("#ffd84a"),
                Category.Water => Hex("#38e1ef"),
                Category.Waste => Hex("#c49a6c"),
                Category.Parks => Hex("#6fdc6a"),
                Category.Transport => Hex("#ff9a3c"),
                _ => Color.white,
            };
        }

        /// <summary>Colour of a usage band: the game's own status colours.</summary>
        public static Color ForUsage(UsageLevel level)
        {
            ColorManager cm = ColorManager._;
            return level switch
            {
                UsageLevel.Over => cm != null ? cm.lightRedSG : Red,
                UsageLevel.Full => cm != null ? cm.lightGoldSG : Gold,
                UsageLevel.Good => cm != null ? cm.lightGreenSG : Green,
                UsageLevel.Low => cm != null ? cm.lightBlueSG : Blue,
                _ => Grey,
            };
        }

        /// <summary>Colour of a severity, used for tags and the card bars.</summary>
        public static Color ForSeverity(Severity severity)
        {
            return severity switch
            {
                Severity.Critical => Red,
                Severity.Warning => Gold,
                Severity.Info => Blue,
                _ => Green,
            };
        }

        public static Color Hex(string html)
        {
            _ = ColorUtility.TryParseHtmlString(html, out Color color);
            return color;
        }
    }
}
