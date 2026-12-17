using System.Linq;
using System.Text.RegularExpressions;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.2.0, part D: city problems first, header of cards, the percent sign next to the number.</summary>
    public class V120FocusTests
    {
        private static Advice Card(string id, Severity severity, Category category = Category.Education, bool any = false)
            => new Advice { Id = id, Severity = severity, Category = category, AnyCategory = any };

        [Fact]
        public void SecurityAfterUsesTheLowestSecurity()
        {
            Assert.Equal(76, Rounding.Whole(CrimeMath.SecurityAfter(8f, 0.74f)));
            Assert.Equal(8f, CrimeMath.SecurityAfter(8f, 0f), 3);
        }

        [Theory]
        [InlineData("crime|4", true)]
        [InlineData("alert|jobs", true)]
        [InlineData("game|x", true)]
        [InlineData("finance|debt", true)]
        [InlineData("outcomes|x", true)]
        [InlineData("buildings|school", false)]
        [InlineData("bus|fleet", false)]
        public void CityProblemsAreKnownByTheirId(string id, bool expected)
        {
            Assert.Equal(expected, Card(id, Severity.Warning).IsCityProblem);
        }

        [Fact]
        public void AnyCategoryCardsAreCityProblems()
        {
            Assert.True(Card("x", Severity.Warning, any: true).IsCityProblem);
        }

        [Fact]
        public void SectionsKeepOrderAndPutWatchLast()
        {
            Advice[] cards =
            {
                Card("a|1", Severity.Critical), Card("alert|jobs", Severity.Critical, Category.Health, true),
                Card("b|2", Severity.Warning), Card("crime|3", Severity.Warning, Category.Security), Card("w|1", Severity.Watch),
                Card("alert|w", Severity.Watch, any: true),
            };
            var (city, services, watch) = ProblemSections.Split(cards);
            Assert.Equal(new[] { "alert|jobs", "crime|3" }, city.Select(a => a.Id));
            Assert.Equal(new[] { "a|1", "b|2" }, services.Select(a => a.Id));
            Assert.Equal(new[] { "w|1", "alert|w" }, watch.Select(a => a.Id));
        }

        [Fact]
        public void HeaderCountsCardsNotBuildings()
        {
            Advice[] cards =
            {
                Card("alert|jobs", Severity.Critical, any: true), Card("b|2", Severity.Warning), Card("w|1", Severity.Watch),
                Card("c|1", Severity.Warning, Category.Health),
            };
            var all = new ViewFilter(null, new ServiceKind[0], BuildingFilter.All);
            Assert.Equal((3, 1, 2, 1), ProblemCounts.Of(cards, all));
            var education = new ViewFilter(new[] { Category.Education }, new ServiceKind[0], BuildingFilter.All);
            Assert.Equal((1, 0, 1, 1), ProblemCounts.Of(cards, education));   // no AnyCategory card with a category chosen
        }

        [Fact]
        public void NoLatinTextHasASpaceBeforeThePercentSign()
        {
            Regex spaced = new Regex("[0-9}][   ]%");
            foreach (string file in LocFiles.AllFiles())
            {
                foreach (System.Collections.Generic.KeyValuePair<string, string> pair in LocFiles.Load(file))
                {
                    Assert.False(spaced.IsMatch(pair.Value), file + ": " + pair.Key);
                }
            }
        }
    }
}
