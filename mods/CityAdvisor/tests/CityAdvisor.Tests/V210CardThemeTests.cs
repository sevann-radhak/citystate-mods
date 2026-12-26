using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.1.0 fix: a "What's new" card shows the gauges of its subject (bus, school, fire), not the ones of its place in the window.</summary>
    public class V210CardThemeTests
    {
        private static WhatsNewTheme ThemeOf(string titleKey) =>
            WhatsNew.Table.Single(c => c.TitleKey == titleKey).Theme;

        [Theory]
        [InlineData(TextKeys.WhatsNewV210BusTitle)]
        [InlineData(TextKeys.WhatsNewV170BusTitle)]
        [InlineData(TextKeys.WhatsNewV150BusTitle)]
        [InlineData(TextKeys.WhatsNewV142RidersTitle)]
        [InlineData(TextKeys.WhatsNewV141BusTitle)]
        public void EveryBusCardShowsTransport(string titleKey)
        {
            Assert.Equal(WhatsNewTheme.Transport, ThemeOf(titleKey));
        }

        [Fact]
        public void TheSchoolCardShowsEducation()
        {
            Assert.Equal(WhatsNewTheme.Education, ThemeOf(TextKeys.WhatsNewV210PrivateTitle));
        }

        [Theory]
        [InlineData(TextKeys.WhatsNewV180TrucksTitle)]
        [InlineData(TextKeys.WhatsNewV171FireTitle)]
        public void TheFireCardsShowSafety(string titleKey)
        {
            Assert.Equal(WhatsNewTheme.Safety, ThemeOf(titleKey));
        }

        [Fact]
        public void ACardWithNoSubjectKeepsTheTurningPicture()
        {
            Assert.Equal(WhatsNewTheme.None, ThemeOf(TextKeys.WhatsNewV200LookTitle));
        }
    }
}
