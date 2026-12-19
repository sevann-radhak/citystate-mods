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

        /// <summary>The line around every button, card and row (3 : 1 on the surfaces, WCAG 1.4.11). Keep it last: the tables go by position.</summary>
        Border,
    }

    /// <summary>Hex values of every panel colour per theme (pure data, no Unity) and the WCAG contrast ratio.</summary>
    public static class ThemeColors
    {
        // Order of ColorRole.
        private static readonly string[] LightHex =
        {
            "#E6EFEA", "#D5E3DD", "#F7FAF7", "#CDE7E1", "#BFDAD3", "#23686A", "#B9CBC5", "#2E6F6A", "#F3ECD9",
            "#16343A", "#FFFFFF", "#3E5653", "#A8231B", "#7A4A00", "#1B6135", "#1C568F", "#7A6200", "#2B2B2B",
            "#5F7A72",
        };

        private static readonly string[] DarkHex =
        {
            "#1E2526", "#151B1C", "#263031", "#2F4A48", "#33403F", "#25736F", "#3A4746", "#173E3B", "#F3ECD9",
            "#E6EEEC", "#FFFFFF", "#A9BAB7", "#FF9A90", "#FFC067", "#7ED49A", "#8CC4FF", "#F2D36B", "#E6EEEC",
            "#7C9C98",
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

        private static readonly ColorRole[] CardInks =
        {
            ColorRole.Ink, ColorRole.InkMuted, ColorRole.InkRed, ColorRole.InkAmber, ColorRole.InkGreen, ColorRole.InkBlue, ColorRole.InkWatch,
        };

        /// <summary>
        /// The ink of the small second lines of a category card: the money at the top right, "full now", "homes at risk", the nature note,
        /// "N of 78 buses in use". They are 25 to 30 px, regular weight and drawn on a tinted card, where the panel's muted ink (4.5 : 1)
        /// looked faint in the dark theme (player test 3). The card ink is far stronger: at least <see cref="CardMutedMinContrast"/> : 1 on every card.
        /// Opaque, no alpha: the code draws exactly this hex.
        /// </summary>
        public static string CardMutedHex(UiTheme theme)
        {
            return theme == UiTheme.Dark ? "#D3DFDC" : "#2A4541";
        }

        /// <summary>The contrast the card ink must have on a card (WCAG AAA for normal text).</summary>
        public const double CardMutedMinContrast = 7.0;

        /// <summary>The share of the category colour in the background of a card, and of a chosen card.</summary>
        public const double CardMix = 0.06;
        public const double ActiveCardMix = 0.14;

        /// <summary>
        /// Background of a category card: the surface (white in the light theme, the row background in the dark one) mixed with the
        /// colour of the category. The mix is very low (6 %, 14 % for a chosen card): the cards look neutral and only the strip and the icon
        /// carry the colour. It is cut further when needed, so every ink of the panel still has a contrast of 4.5 or more on it and the card ink of the second lines 7 or more, so a bright category colour never makes the text of the card unreadable.
        /// </summary>
        public static string CategoryCardTint(UiTheme theme, string categoryHex, bool active)
        {
            string surface = theme == UiTheme.Dark ? Hex(theme, ColorRole.RowBackground) : "#FFFFFF";
            double mix = active ? ActiveCardMix : CardMix;
            string tint = Mix(surface, categoryHex, mix);
            while (mix > 0.0 && !CardInksRead(theme, tint))
            {
                mix = Math.Max(0.0, mix - 0.02);
                tint = Mix(surface, categoryHex, mix);
            }
            return tint;
        }

        /// <summary>True when every ink of the panel reads (4.5 : 1) on the colour.</summary>
        public static bool CardInksRead(UiTheme theme, string surfaceHex)
        {
            if (Contrast(CardMutedHex(theme), surfaceHex) < CardMutedMinContrast)
            {
                return false;
            }

            foreach (ColorRole ink in CardInks)
            {
                if (Contrast(Hex(theme, ink), surfaceHex) < 4.5)
                {
                    return false;
                }
            }
            return true;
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
