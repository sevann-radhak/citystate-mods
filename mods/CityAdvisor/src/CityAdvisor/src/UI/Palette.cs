using System;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Game;
using UnityEngine;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// All colours of the mod in one place. Map markers are dark, to stand out on the terrain.
    /// The panel is "copper and glass" (2.0.0), light or dark: its hex values are in ThemeColors.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Dark = new(0.04f, 0.12f, 0.12f, 1f);
        public static readonly Color Pill = new(0.04f, 0.12f, 0.12f, 0.92f);

        /// <summary>The look of the panel windows. Change it with <see cref="SetTheme"/>; open windows must be rebuilt by the host.</summary>
        public static UiTheme Theme { get; private set; } = UiTheme.Light;

        /// <summary>Raised after the theme changed, so the host can rebuild the open windows.</summary>
        public static event Action ThemeChanged;

        public static void SetTheme(UiTheme theme)
        {
            if (theme == Theme)
            {
                return;
            }

            Theme = theme;
            ThemeChanged?.Invoke();
        }

        public static bool IsDark => Theme == UiTheme.Dark;

        private static readonly Color[][] Cache = new Color[2][];

        /// <summary>Colour of a panel role in the active theme. Hex values live in the pure ThemeColors table.</summary>
        public static Color Of(ColorRole role)
        {
            int t = (int)Theme;
            Color[] row = Cache[t] ??= new Color[Enum.GetValues(typeof(ColorRole)).Length];
            int i = (int)role;
            if (row[i].a == 0f)
            {
                row[i] = Hex(ThemeColors.Hex(Theme, role));
            }

            return row[i];
        }

        // Panel surfaces
        public static Color Sheet => Of(ColorRole.Sheet);
        public static Color ListBackground => Of(ColorRole.ListBackground);
        public static Color RowBackground => Of(ColorRole.RowBackground);
        public static Color SelectedRow => Of(ColorRole.SelectedRow);
        public static Color ButtonBackground => Of(ColorRole.ButtonBackground);
        public static Color ActiveButton => Of(ColorRole.ActiveButton);
        public static Color Track => Of(ColorRole.Track);

        /// <summary>The line around buttons, cards and rows (3 : 1 or more on the surfaces of its theme).</summary>
        public static Color Border => Of(ColorRole.Border);

        // 2.0.0 "copper and glass"
        public static Color GlassTop => Of(ColorRole.GlassTop);
        public static Color GlassBottom => Of(ColorRole.GlassBottom);
        public static Color AccentTop => Of(ColorRole.AccentTop);
        public static Color AccentBottom => Of(ColorRole.AccentBottom);

        /// <summary>Section titles, links and fine lines. For a text use TextInk(Accent) or TagHex(Accent).</summary>
        public static Color Accent => Of(ColorRole.Accent);

        /// <summary>The thin line between two rows.</summary>
        public static Color DividerLine => WithAlpha(Accent, 0.35f);

        /// <summary>The border motif at the top of a window. It is stronger in the light theme: there it was hard to see.</summary>
        public static Color FriezeLine => WithAlpha(Accent, IsDark ? 0.55f : 0.9f);

        /// <summary>The colour of an icon on the disc of a gauge (<see cref="ButtonBackground"/>), in the active theme.</summary>
        public static Color IconOnDisc(Category category, ServiceKind kind)
        {
            return Hex(KindColours.OnDisc(Theme, category, kind));
        }

        private static Color WithAlpha(Color c, float alpha)
        {
            return new Color(c.r, c.g, c.b, alpha);
        }

        // Panel text. Every ink reads (4.5 : 1 or more) on the surfaces of its theme; see ThemeColors and its tests.
        public static Color Header => Of(ColorRole.Header);
        public static Color HeaderInk => Of(ColorRole.HeaderInk);
        public static Color Ink => Of(ColorRole.Ink);

        /// <summary>Text on the copper of <see cref="ActiveButton"/>: dark. On a dark red or green use <see cref="InkOnChip"/>.</summary>
        public static Color InkOnActive => Of(ColorRole.InkOnActive);
        public static Color InkOnChip => Of(ColorRole.InkOnChip);
        public static Color InkMuted => Of(ColorRole.InkMuted);

        public static Color InkRed => Of(ColorRole.InkRed);
        public static Color InkAmber => Of(ColorRole.InkAmber);
        public static Color InkGreen => Of(ColorRole.InkGreen);
        public static Color InkBlue => Of(ColorRole.InkBlue);
        public static Color InkWatch => Of(ColorRole.InkWatch);

        // SPEC v8.3 level chips: Ok green, Watch yellow, Warning orange, Critical red.
        /// <summary>Numbered pin of a suggested bus stop on the map.</summary>
        public static readonly Color StopPin = Hex("#1565C0");

        /// <summary>Pin "J" of a job area (bus advice): violet, so it is never taken for a stop.</summary>
        public static readonly Color JobPin = Hex("#6A1B9A");

        public static readonly Color ChipOk = Hex("#1B6135");
        public static readonly Color ChipWatch = Hex("#E6C34A");
        public static readonly Color ChipWarning = Hex("#E8892B");
        public static readonly Color ChipCritical = Hex("#A8231B");

        /// <summary>The red of the count badges: white on this red is 5.6:1 (WCAG AA asks 4.5:1). It does not change with the severity.</summary>
        public static readonly Color BadgeRed = Hex("#C62828");

        /// <summary>The ring around a badge.</summary>
        public static readonly Color BadgeRing = Hex("#FFFFFF");

        /// <summary>A thin dark line outside the white ring: the badge stands out on a light panel and on a dark one.</summary>
        public static readonly Color BadgeOuter = Hex("#1B1B1B");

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
            return level is Severity.Watch or Severity.Warning ? Hex("#1E1A0E") : InkOnChip;
        }

        /// <summary>The ink (dark or white) that reads best on a fill: chips, disabled buttons.</summary>
        public static Color InkOn(Color fill)
        {
            return Hex(ThemeColors.InkFor("#" + ColorUtility.ToHtmlStringRGB(fill)));
        }

        /// <summary>The value of a text tag that shows this colour on the panel (see ThemeColors.TagHex).</summary>
        public static string TagHex(Color color)
        {
            return ThemeColors.TagHex(Theme, "#" + ColorUtility.ToHtmlStringRGB(color));
        }

        /// <summary>The same, for the colour property of a label: the game darkens it in the same way. For the secondary inks; the main ink is strong as it is.</summary>
        public static Color TextInk(Color color)
        {
            return Hex(TagHex(color));
        }

        // Map markers
        public static readonly Color Grey = Hex("#8a9694");
        public static readonly Color PrivateRing = Hex("#C9B8E8");   // 2.7.0 I2: the ring of a private school (lilac, not the grey of a closed one)

        public static readonly Color Red = new(1f, 0.35f, 0.29f);
        public static readonly Color Gold = new(1f, 0.85f, 0.29f);

        // The use of a building on its dark marker (see ForUsage), and the name on its label: the ink of the dark theme.
        private static readonly Color MapGood = Hex("#8FDDB0");
        private static readonly Color MapWatch = Hex("#EBCB62");
        private static readonly Color MapFull = Hex("#F5A45A");
        private static readonly Color MapOver = Hex("#F28472");
        private static readonly Color MapLow = Hex("#7FC4F5");
        public static readonly Color MapLabelInk = Hex(ThemeColors.Hex(UiTheme.Dark, ColorRole.Ink));

        /// <summary>Map colours of the alerts in the "all city alerts" focus (not severity colours).</summary>
        public static readonly Color[] AlertColours =
        {
            Hex("#2F80ED"), Hex("#9B51E0"), Hex("#00A99D"), Hex("#E84393"), Hex("#F2994A"), Hex("#C9A227"),
        };

        /// <summary>2.1.0: the ring of a place when one card is in focus: red critical, orange warning, yellow watch. The disc of the focus band uses it too.</summary>
        public static Color FocusRing(Severity level) => level == Severity.Critical ? MapRed : level == Severity.Warning ? ChipWarning : ChipWatch;

        /// <summary>Red and gold of the game's status colours on the map. The fixed colours are the fallback.</summary>
        public static Color MapRed => ColorManager._ != null ? ColorManager._.lightRedSG : Red;
        public static Color MapGold => ColorManager._ != null ? ColorManager._.lightGoldSG : Gold;

        /// <summary>The game's own colour of the service type, with a fallback when the game has none.</summary>
        public static Color ForCategory(Category category)
        {
            // Some game estate colours come out grey: those fall back to the mod's own soft palette.
            Color? game = GameServices.ColorOf(category);
            return game.HasValue && Saturation(game.Value) >= MinSaturation ? game.Value : FallbackFor(category);
        }

        /// <summary>The 400 m ring of a closed building: neutral grey, no service colour.</summary>
        public static readonly Color ClosedRing = new(0.6f, 0.6f, 0.6f);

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
            string own = KindColours.HexOf(kind);
            return own != null ? Hex(own) : ForCategory(category);
        }

        /// <summary>1.7.1: fire stations. Darker than the red of the status rings; the icon on it is white.</summary>
        public static readonly Color FireRed = Hex(KindColours.HexOf(ServiceKind.Fire));

        /// <summary>Colour of the icon on the badge of a building: white on the dark badges, dark on the others (see KindColours).</summary>
        public static Color GlyphOn(ServiceKind kind)
        {
            return Hex(KindColours.GlyphOn(kind));
        }

        /// <summary>1.7.1: colour of the pin of a planned building: a fire station has its own, the others keep the one of their category.</summary>
        public static Color ForPlan(Category category, CityAdvisor.src.Core.Coverage.CoverageService? service)
        {
            return service == CityAdvisor.src.Core.Coverage.CoverageService.Fire ? FireRed : ForCategory(category);
        }

        private static Color FallbackFor(Category category)
        {
            return Hex(ThemeColors.FallbackHex(category));
        }

        /// <summary>
        /// 2.0.0: colour of a usage band on the map: the arc and the number of a marker. The same in both themes, because the marker is always
        /// dark. Closed is grey.
        /// </summary>
        public static Color ForUsage(UsageLevel level)
        {
            return level switch
            {
                UsageLevel.Over => MapOver,
                UsageLevel.Full => MapFull,
                UsageLevel.Watch => MapWatch,
                UsageLevel.Good => MapGood,
                UsageLevel.Low => MapLow,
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

        /// <summary>Colour of a severity in the light panel, used for tags and the card bars.</summary>
        public static Color ForSeverity(Severity severity)
        {
            return severity switch
            {
                Severity.Critical => InkRed,
                Severity.Warning => InkAmber,   // 2.0.0: the fixed orange had a contrast of 2 : 1 on the dark surfaces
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
        public static Color HeaderBody => Of(ColorRole.HeaderBody);
    }
}
