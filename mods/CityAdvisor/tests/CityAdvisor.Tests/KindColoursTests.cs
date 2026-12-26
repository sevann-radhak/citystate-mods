using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.0.0: the icon of every building is easy to see on its badge.</summary>
    public class KindColoursTests
    {
        [Fact]
        public void EveryIconHasEnoughContrastOnItsBadge()
        {
            foreach (ServiceKind kind in System.Enum.GetValues(typeof(ServiceKind)))
            {
                string fill = KindColours.HexOf(kind);
                if (fill == null)
                {
                    continue;
                }

                double contrast = ThemeColors.Contrast(KindColours.GlyphOn(kind), fill);
                Assert.True(contrast >= 4.0, kind + ": " + contrast);
            }

            foreach (Category category in System.Enum.GetValues(typeof(Category)))
            {
                Assert.True(ThemeColors.Contrast(KindColours.DarkGlyph, ThemeColors.FallbackHex(category)) >= 4.0, category.ToString());
            }
        }

        [Theory]
        [InlineData(ServiceKind.HighSchool)]
        [InlineData(ServiceKind.University)]
        [InlineData(ServiceKind.Fire)]
        [InlineData(ServiceKind.Prison)]
        public void TheDarkBadgesHaveAWhiteIcon(ServiceKind kind)
        {
            Assert.Equal(KindColours.LightGlyph, KindColours.GlyphOn(kind));
        }

        [Theory]
        [InlineData(ServiceKind.None)]
        [InlineData(ServiceKind.Elementary)]
        [InlineData(ServiceKind.Police)]
        [InlineData(ServiceKind.Landfill)]
        [InlineData(ServiceKind.Recycling)]
        public void TheLightBadgesHaveADarkIcon(ServiceKind kind)
        {
            Assert.Equal(KindColours.DarkGlyph, KindColours.GlyphOn(kind));
        }

        [Fact]
        public void OnlyNoneHasNoColour()
        {
            foreach (ServiceKind kind in System.Enum.GetValues(typeof(ServiceKind)))
            {
                Assert.Equal(kind == ServiceKind.None, KindColours.HexOf(kind) == null);
            }
        }

        /// <summary>The 14 cases of the table of 2.0.0: every kind, and every category without a kind.</summary>
        public static System.Collections.Generic.IEnumerable<object[]> Discs()
        {
            foreach (ServiceKind kind in System.Enum.GetValues(typeof(ServiceKind)))
            {
                if (kind != ServiceKind.None)
                {
                    yield return new object[] { ServiceKinds.CategoryOf(kind), kind };
                }
            }
            foreach (Category category in System.Enum.GetValues(typeof(Category)))
            {
                yield return new object[] { category, ServiceKind.None };
            }
        }

        [Theory]
        [MemberData(nameof(Discs))]
        public void TheIconStandsOutOnTheDiscOfAGauge(Category category, ServiceKind kind)
        {
            double dark = ThemeColors.Contrast(KindColours.OnDark(category, kind), KindColours.DarkDisc);
            Assert.True(dark >= 4.0, "dark disc: " + dark);
            double light = ThemeColors.Contrast(KindColours.OnDisc(UiTheme.Light, category, kind), ThemeColors.Hex(UiTheme.Light, ColorRole.ButtonBackground));
            Assert.True(light >= 3.0, "white disc: " + light);
            Assert.Equal(KindColours.OnDark(category, kind), KindColours.OnDisc(UiTheme.Dark, category, kind));
        }

        [Fact]
        public void ABuildingWithoutAKindHasTheColourOfItsMainKind()
        {
            Assert.Equal(KindColours.OnDark(Category.Security, ServiceKind.Police), KindColours.OnDark(Category.Security, ServiceKind.None));
            Assert.Equal(KindColours.OnDark(Category.Waste, ServiceKind.Recycling), KindColours.OnDark(Category.Waste, ServiceKind.None));
        }
    }
}
