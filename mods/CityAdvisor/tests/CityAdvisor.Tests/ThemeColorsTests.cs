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
            ColorRole.InkGreen, ColorRole.InkBlue, ColorRole.InkWatch,
        };

        private static readonly ColorRole[] Surfaces =
        {
            ColorRole.Sheet, ColorRole.RowBackground, ColorRole.SelectedRow, ColorRole.ListBackground,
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
                    // Known 1.2.0 value: yellow text is not drawn straight on the list background (4.44, unchanged on purpose).
                    bool knownLight = theme == UiTheme.Light && ink == ColorRole.InkWatch && surface == ColorRole.ListBackground;
                    if (ratio < 4.5 && !knownLight)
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
            foreach (ColorRole surface in new[] { ColorRole.Sheet, ColorRole.ListBackground, ColorRole.RowBackground, ColorRole.ButtonBackground })
            {
                double ratio = ThemeColors.Contrast(theme, ColorRole.Border, surface);
                if (ratio < 3.0)
                {
                    failures += theme + " Border on " + surface + " = " + ratio.ToString("0.00") + "; ";
                }
            }

            Assert.Equal(string.Empty, failures);
        }

        [Fact]
        public void LightValuesAreTheOnesOfRelease120()
        {
            (ColorRole Role, string Hex)[] expected =
            {
                (ColorRole.Sheet, "#E6EFEA"), (ColorRole.ListBackground, "#D5E3DD"), (ColorRole.RowBackground, "#F7FAF7"),
                (ColorRole.SelectedRow, "#CDE7E1"), (ColorRole.ButtonBackground, "#BFDAD3"), (ColorRole.ActiveButton, "#23686A"),
                (ColorRole.Track, "#B9CBC5"), (ColorRole.Header, "#2E6F6A"), (ColorRole.HeaderInk, "#F3ECD9"),
                (ColorRole.Ink, "#16343A"), (ColorRole.InkOnActive, "#FFFFFF"), (ColorRole.InkMuted, "#3E5653"),
                (ColorRole.InkRed, "#A8231B"), (ColorRole.InkAmber, "#7A4A00"), (ColorRole.InkGreen, "#1B6135"),
                (ColorRole.InkBlue, "#1C568F"), (ColorRole.InkWatch, "#7A6200"), (ColorRole.HeaderBody, "#2B2B2B"),
            };
            foreach ((ColorRole role, string hex) in expected)
            {
                Assert.Equal(hex, ThemeColors.Hex(UiTheme.Light, role));
            }
        }

        private static readonly Category[] Cards =
        {
            Category.Education, Category.Health, Category.Security, Category.Energy, Category.Water, Category.Waste, Category.Nature, Category.Transport,
        };

        private static readonly ColorRole[] CardInks =
        {
            ColorRole.Ink, ColorRole.InkMuted, ColorRole.InkRed, ColorRole.InkAmber, ColorRole.InkGreen, ColorRole.InkBlue, ColorRole.InkWatch,
        };

        [Theory]
        [InlineData(UiTheme.Light, false)]
        [InlineData(UiTheme.Light, true)]
        [InlineData(UiTheme.Dark, false)]
        [InlineData(UiTheme.Dark, true)]
        public void EveryInkReadsOnTheTintOfEveryCategoryCard(UiTheme theme, bool active)
        {
            string failures = string.Empty;
            foreach (Category category in Cards)
            {
                string tint = ThemeColors.CategoryCardTint(theme, ThemeColors.FallbackHex(category), active);
                foreach (ColorRole ink in CardInks)
                {
                    double ratio = ThemeColors.Contrast(ThemeColors.Hex(theme, ink), tint);
                    if (ratio < 4.5)
                    {
                        failures += theme + " " + category + " active=" + active + " " + ink + " on " + tint + " = " + ratio.ToString("0.00") + "; ";
                    }
                }
            }

            Assert.Equal(string.Empty, failures);
        }

        [Fact]
        public void TheTintStillShowsTheCategoryColour()
        {
            // The cap on the mix must not turn the card into a plain surface: the tint differs from the surface.
            foreach (Category category in Cards)
            {
                string tint = ThemeColors.CategoryCardTint(UiTheme.Dark, ThemeColors.FallbackHex(category), true);
                Assert.NotEqual(ThemeColors.Hex(UiTheme.Dark, ColorRole.RowBackground), tint);
            }
        }

        [Fact]
        public void ABrightColourDoesNotBreakTheCard()
        {
            // Pure white and pure yellow, the worst the game can send.
            foreach (string colour in new[] { "#FFFFFF", "#FFFF00", "#00FFFF" })
            {
                Assert.True(ThemeColors.CardInksRead(UiTheme.Dark, ThemeColors.CategoryCardTint(UiTheme.Dark, colour, true)));
                Assert.True(ThemeColors.CardInksRead(UiTheme.Light, ThemeColors.CategoryCardTint(UiTheme.Light, colour, true)));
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
        public void MutedInkReadsOnTheTintedSurfaces()
        {
            foreach (UiTheme theme in new[] { UiTheme.Light, UiTheme.Dark })
            {
                foreach (Category category in Cards)
                {
                    string tint = ThemeColors.CategoryCardTint(theme, ThemeColors.FallbackHex(category), true);
                    Assert.True(ThemeColors.Contrast(ThemeColors.Hex(theme, ColorRole.InkMuted), tint) >= 4.5);
                }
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
