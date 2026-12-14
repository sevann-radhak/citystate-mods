using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>The line of a category card about full buildings.</summary>
    public class CategoryFillingTests
    {
        private static BuildingSnapshot School(float users, int? monthsToFull, bool open = true)
        {
            return new BuildingSnapshot
            {
                Category = Category.Education, IsBuilt = true, IsOpen = open, Users = users, Capacity = 100f,
                Workers = 10f, Jobs = 10f, FundingPercent = 100f, Trend = new UsageTrend(true, 0.05f, monthsToFull),
            };
        }

        private static CategorySummary Summary(params BuildingSnapshot[] buildings)
        {
            return new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, new CityState())
                .Categories[(int)Category.Education];
        }

        [Fact]
        public void AFullBuildingIsCountedAndIsNotAForecast()
        {
            CategorySummary s = Summary(School(112f, 0), School(50f, 5), School(120f, 0, open: false));

            Assert.Equal(1, s.FullNow);
            Assert.Equal(5, s.SoonestFullMonths);
        }

        [Fact]
        public void AFullBuildingCountsWithoutHistory()
        {
            BuildingSnapshot b = School(100f, null);
            b.Trend = UsageTrend.Unknown;

            Assert.Equal(1, Summary(b).FullNow);
        }

        [Fact]
        public void TheCapOfTheForecastIsNotShownAsAnExactNumber()
        {
            CategorySummary s = Summary(School(50f, UsageTrend.MaxMonths));

            Assert.Equal(0, s.FullNow);
            Assert.Null(s.SoonestFullMonths);
        }
    }
}
