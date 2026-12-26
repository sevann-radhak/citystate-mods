using CityAdvisor.src.Core.Domain;
using System;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>The two looks of the panel windows.</summary>
    public enum UiTheme
    {
        Light = 0,
        Dark = 1,
    }

    /// <summary>The surface and ink roles of the panel. Map colours are not here: they do not change with the theme.</summary>
    public enum ColorRole
    {
        Sheet,
        ListBackground,
        RowBackground,
        SelectedRow,
        ButtonBackground,
        ActiveButton,
        Track,
        Header,
        HeaderInk,
        Ink,
        InkOnActive,
        InkMuted,
        InkRed,
        InkAmber,
        InkGreen,
        InkBlue,
        InkWatch,
        HeaderBody,

        /// <summary>The line around every button, card and row (3 : 1 on the surfaces, WCAG 1.4.11).</summary>
        Border,

        // 2.0.0 "copper and glass". Add new roles at the end: the tables go by position.
        /// <summary>The gradient of a window, from top to bottom. Opaque.</summary>
        GlassTop,
        GlassBottom,

        /// <summary>The copper gradient of an active or main button. Its text is <see cref="InkOnActive"/>.</summary>
        AccentTop,
        AccentBottom,

        /// <summary>Section titles, links and fine lines.</summary>
        Accent,

        /// <summary>White text on a dark red or green fill (chips, count badges).</summary>
        InkOnChip,
    }

    /// <summary>Hex values of every panel colour per theme (pure data, no Unity) and the WCAG contrast ratio.</summary>
    public static class ThemeColors
    {
        // Order of ColorRole.
        private static readonly string[] LightHex =
        {
            "#F4F8F6", "#E6F0EB", "#FFFFFF", "#F8EBDA", "#FFFFFF", "#E0A566", "#C9D8D2", "#F8FBFA", "#14363A",
            "#14363A", "#182425", "#3F5957", "#A8231B", "#8A4A08", "#1B6135", "#1C568F", "#715A00", "#14363A",
            "#6B857F", "#F8FBFA", "#DBE9E3", "#F2C48D", "#C98D50", "#8F4E14", "#FFFFFF",
        };

        private static readonly string[] DarkHex =
        {
            "#223B3A", "#182B2E", "#162A2C", "#3B473F", "#16282A", "#E0A566", "#0C1A1C", "#14262B", "#F1E8D2",
            "#F1E8D2", "#182425", "#B4C6BF", "#FFA093", "#F7AE6B", "#8FDDB0", "#A3CDF7", "#EBCB62", "#F1E8D2",
            "#809B94", "#14262B", "#2E4F44", "#F2C48D", "#B97F45", "#EDB981", "#FFFFFF",
        };

        /// <summary>The mod's own colour of a category, used when the game's one is grey or missing. Palette.ForCategory falls back to it.</summary>
        public static string FallbackHex(Category category)
        {
            return category switch
            {
                Category.Education => "#5B9CFF",
                Category.Health => "#FF7EB6",
                Category.Security => "#9B9BFF",
                Category.Energy => "#FFD84A",
                Category.Water => "#38E1EF",
                Category.Waste => "#C49A6C",
                Category.Nature => "#6FDC6A",
                Category.Transport => "#FF9A3C",
                _ => "#FFFFFF",
            };
        }

        /// <summary>Dark ink for a light fill (chips, disabled buttons).</summary>
        public const string DarkInk = "#10201C";

        /// <summary>Light ink for a dark fill.</summary>
        public const string LightInk = "#FFFFFF";

        /// <summary>The ink that reads best on a fill: <see cref="DarkInk"/> or <see cref="LightInk"/>, whichever has the higher contrast.</summary>
        public static string InkFor(string fillHex)
        {
            return Contrast(DarkInk, fillHex) >= Contrast(LightInk, fillHex) ? DarkInk : LightInk;
        }

        /// <summary>Linear mix of two "#RRGGBB" colours in the colour space of the screen (like Unity's Color.Lerp): 0 is a, 1 is b.</summary>
        public static string Mix(string a, string b, double t)
        {
            string x = a.TrimStart('#');
            string y = b.TrimStart('#');
            int[] c = new int[3];
            for (int i = 0; i < 3; i++)
            {
                int va = Convert.ToInt32(x.Substring(i * 2, 2), 16);
                int vb = Convert.ToInt32(y.Substring(i * 2, 2), 16);
                c[i] = (int)Math.Round(va + ((vb - va) * t));
            }
            return "#" + c[0].ToString("X2") + c[1].ToString("X2") + c[2].ToString("X2");
        }

        public static string Hex(UiTheme theme, ColorRole role)
        {
            return (theme == UiTheme.Dark ? DarkHex : LightHex)[(int)role];
        }

        /// <summary>
        /// The colour to give to a text (a "&lt;color&gt;" tag or the colour of a label) so the screen shows <paramref name="hex"/>. The game draws in
        /// linear space and darkens the colour of every text one time, but not the colour of a box: the muted ink of the dark theme, 7 : 1 in the table, was drawn at about 3 : 1
        /// (measured in the game). The dark theme undoes that step. The light theme keeps its colours: there the step only makes the ink stronger.
        /// </summary>
        public static string TagHex(UiTheme theme, string hex)
        {
            if (theme != UiTheme.Dark)
            {
                return hex;
            }

            string h = hex.TrimStart('#');
            string tag = "#";
            for (int i = 0; i < 6; i += 2)
            {
                double linear = Convert.ToInt32(h.Substring(i, 2), 16) / 255.0;
                double gamma = linear <= 0.0031308 ? linear * 12.92 : (1.055 * Math.Pow(linear, 1.0 / 2.4)) - 0.055;
                tag += ((int)Math.Round(gamma * 255.0)).ToString("X2");
            }
            return tag;
        }

        /// <summary>WCAG 2.1 contrast ratio of two "#RRGGBB" colours, from 1 to 21.</summary>
        public static double Contrast(string hexA, string hexB)
        {
            double a = Luminance(hexA);
            double b = Luminance(hexB);
            double hi = Math.Max(a, b);
            double lo = Math.Min(a, b);
            return (hi + 0.05) / (lo + 0.05);
        }

        public static double Contrast(UiTheme theme, ColorRole ink, ColorRole surface)
        {
            return Contrast(Hex(theme, ink), Hex(theme, surface));
        }

        public static double Luminance(string hex)
        {
            string h = hex.TrimStart('#');
            double r = Channel(Convert.ToInt32(h.Substring(0, 2), 16));
            double g = Channel(Convert.ToInt32(h.Substring(2, 2), 16));
            double b = Channel(Convert.ToInt32(h.Substring(4, 2), 16));
            return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
        }

        private static double Channel(int value)
        {
            double c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
    }
}
