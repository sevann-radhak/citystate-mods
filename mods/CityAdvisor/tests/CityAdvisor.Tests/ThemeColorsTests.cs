using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using System;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.2.1: the dark theme. Every text colour must be readable on the surface it is drawn on.</summary>
    public class ThemeColorsTests
    {
        private static readonly ColorRole[] Inks =
        {
            ColorRole.Ink, ColorRole.InkMuted, ColorRole.InkRed, ColorRole.InkAmber,
            ColorRole.InkGreen, ColorRole.InkBlue, ColorRole.InkWatch, ColorRole.Accent,
        };

        private static readonly ColorRole[] Surfaces =
        {
            ColorRole.Sheet, ColorRole.RowBackground, ColorRole.SelectedRow, ColorRole.ListBackground,
            ColorRole.GlassTop, ColorRole.GlassBottom,
        };

        [Theory]
        [InlineData(UiTheme.Light)]
        [InlineData(UiTheme.Dark)]
        public void BodyInksReadOnEverySurface(UiTheme theme)
        {
            string failures = string.Empty;
            foreach (ColorRole ink in Inks)
            {
                foreach (ColorRole surface in Surfaces)
                {
                    double ratio = ThemeColors.Contrast(theme, ink, surface);
                    if (ratio < 4.5)
                    {
                        failures += theme + " " + ink + " on " + surface + " = " + ratio.ToString("0.00") + "; ";
                    }
                }
            }

            Assert.Equal(string.Empty, failures);
        }

        [Theory]
        [InlineData(UiTheme.Light)]
        [InlineData(UiTheme.Dark)]
        public void HeaderAndActiveButtonInksRead(UiTheme theme)
        {
            Assert.True(ThemeColors.Contrast(theme, ColorRole.HeaderInk, ColorRole.Header) >= 4.5);
            Assert.True(ThemeColors.Contrast(theme, ColorRole.InkOnActive, ColorRole.ActiveButton) >= 4.5);
            Assert.True(ThemeColors.Contrast(theme, ColorRole.Ink, ColorRole.ButtonBackground) >= 4.5);
        }

        [Theory]
        [InlineData(UiTheme.Light)]
        [InlineData(UiTheme.Dark)]
        public void TheBorderStandsOutOnEverySurface(UiTheme theme)
        {
            // WCAG 1.4.11: 3 : 1 for the limit of a control.
            string failures = string.Empty;
            foreach (ColorRole surface in new[] { ColorRole.Sheet, ColorRole.ListBackground, ColorRole.RowBackground, ColorRole.ButtonBackground,
                ColorRole.GlassTop, ColorRole.GlassBottom })
            {
                double ratio = ThemeColors.Contrast(theme, ColorRole.Border, surface);
                if (ratio < 3.0)
                {
                    failures += theme + " Border on " + surface + " = " + ratio.ToString("0.00") + "; ";
                }
            }

            Assert.Equal(string.Empty, failures);
        }

        [Theory]
        [InlineData(UiTheme.Light)]
        [InlineData(UiTheme.Dark)]
        public void TheCopperOfAButtonReadsFromTopToBottom(UiTheme theme)
        {
            Assert.True(ThemeColors.Contrast(theme, ColorRole.InkOnActive, ColorRole.AccentTop) >= 4.5);
            Assert.True(ThemeColors.Contrast(theme, ColorRole.InkOnActive, ColorRole.AccentBottom) >= 4.5);
        }

        [Theory]
        [InlineData(UiTheme.Light)]
        [InlineData(UiTheme.Dark)]
        public void TheWhiteInkReadsOnTheRedAndGreenChips(UiTheme theme)
        {
            // The fills of Palette.ChipCritical, Palette.ChipOk and Palette.BadgeRed.
            foreach (string fill in new[] { "#A8231B", "#1B6135", "#C62828" })
            {
                Assert.True(ThemeColors.Contrast(ThemeColors.Hex(theme, ColorRole.InkOnChip), fill) >= 4.5, theme + " " + fill);
            }
        }

        [Fact]
        public void ValuesAreTheOnesOfRelease200()
        {
            (ColorRole Role, string Dark, string Light)[] expected =
            {
                (ColorRole.Sheet, "#223B3A", "#F4F8F6"),
                (ColorRole.ListBackground, "#182B2E", "#E6F0EB"),
                (ColorRole.RowBackground, "#162A2C", "#FFFFFF"),
                (ColorRole.SelectedRow, "#3B473F", "#F8EBDA"),
                (ColorRole.ButtonBackground, "#16282A", "#FFFFFF"),
                (ColorRole.ActiveButton, "#E0A566", "#E0A566"),
                (ColorRole.Track, "#0C1A1C", "#C9D8D2"),
                (ColorRole.Header, "#14262B", "#F8FBFA"),
                (ColorRole.HeaderInk, "#F1E8D2", "#14363A"),
                (ColorRole.Ink, "#F1E8D2", "#14363A"),
                (ColorRole.InkOnActive, "#182425", "#182425"),
                (ColorRole.InkMuted, "#B4C6BF", "#3F5957"),
                (ColorRole.InkRed, "#FFA093", "#A8231B"),
                (ColorRole.InkAmber, "#F7AE6B", "#8A4A08"),
                (ColorRole.InkGreen, "#8FDDB0", "#1B6135"),
                (ColorRole.InkBlue, "#A3CDF7", "#1C568F"),
                (ColorRole.InkWatch, "#EBCB62", "#715A00"),
                (ColorRole.HeaderBody, "#F1E8D2", "#14363A"),
                (ColorRole.Border, "#809B94", "#6B857F"),
                (ColorRole.GlassTop, "#14262B", "#F8FBFA"),
                (ColorRole.GlassBottom, "#2E4F44", "#DBE9E3"),
                (ColorRole.AccentTop, "#F2C48D", "#F2C48D"),
                (ColorRole.AccentBottom, "#B97F45", "#C98D50"),
                (ColorRole.Accent, "#EDB981", "#8F4E14"),
                (ColorRole.InkOnChip, "#FFFFFF", "#FFFFFF"),
            };
            Assert.Equal(Enum.GetValues(typeof(ColorRole)).Length, expected.Length);
            foreach ((ColorRole role, string dark, string light) in expected)
            {
                Assert.Equal(dark, ThemeColors.Hex(UiTheme.Dark, role));
                Assert.Equal(light, ThemeColors.Hex(UiTheme.Light, role));
            }
        }

        [Theory]
        [InlineData(UiTheme.Light)]
        [InlineData(UiTheme.Dark)]
        public void TheChipsOfTheCityTabReadWithTheirInk(UiTheme theme)
        {
            // "Done" is drawn on InkGreen, "Missing" on InkAmber; the ink is the one the panel picks for the fill.
            foreach (ColorRole fill in new[] { ColorRole.InkGreen, ColorRole.InkAmber })
            {
                string fillHex = ThemeColors.Hex(theme, fill);
                Assert.True(ThemeColors.Contrast(ThemeColors.InkFor(fillHex), fillHex) >= 4.5, theme + " " + fill);
            }
        }

        [Theory]
        [InlineData(UiTheme.Light)]
        [InlineData(UiTheme.Dark)]
        public void ThePlanLinkAndTheVehicleButtonsRead(UiTheme theme)
        {
            // The "Plan" link is InkBlue on the row; the buttons of the vehicle card use the ink picked for their fill.
            Assert.True(ThemeColors.Contrast(theme, ColorRole.InkBlue, ColorRole.RowBackground) >= 4.5);
            foreach (string fill in new[] { ThemeColors.Hex(theme, ColorRole.ButtonBackground), ThemeColors.Hex(theme, ColorRole.ActiveButton),
                ThemeColors.Hex(theme, ColorRole.Track), "#8A9694", "#E8892B", "#A8231B", "#1B6135" })
            {
                Assert.True(ThemeColors.Contrast(ThemeColors.InkFor(fill), fill) >= 4.5, theme + " " + fill);
            }
        }

        [Fact]
        public void TaggedTextShowsTheColourOfTheTableInTheDarkTheme()
        {
            // The game darkens a tag colour one time (sRGB to linear): what is left must be the colour of the table, so the 4.5 : 1 above is real.
            foreach (ColorRole ink in new[] { ColorRole.InkMuted, ColorRole.InkRed, ColorRole.InkAmber, ColorRole.InkGreen, ColorRole.InkBlue })
            {
                string wanted = ThemeColors.Hex(UiTheme.Dark, ink);
                string tag = ThemeColors.TagHex(UiTheme.Dark, wanted);
                for (int i = 1; i < 7; i += 2)
                {
                    double c = System.Convert.ToInt32(tag.Substring(i, 2), 16) / 255.0;
                    double drawn = 255.0 * (c <= 0.04045 ? c / 12.92 : System.Math.Pow((c + 0.055) / 1.055, 2.4));
                    Assert.InRange(drawn, System.Convert.ToInt32(wanted.Substring(i, 2), 16) - 2, System.Convert.ToInt32(wanted.Substring(i, 2), 16) + 2);
                }
                Assert.Equal(ThemeColors.Hex(UiTheme.Light, ink), ThemeColors.TagHex(UiTheme.Light, ThemeColors.Hex(UiTheme.Light, ink)));
            }
        }

        [Fact]
        public void ContrastOfBlackOnWhiteIs21()
        {
            Assert.Equal(21.0, ThemeColors.Contrast("#000000", "#FFFFFF"), 1);
        }
    }
}
