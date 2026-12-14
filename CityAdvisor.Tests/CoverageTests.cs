using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    public class CoverageTests
    {
        private static LotNeedSnapshot Home(int index, params ServiceNeed[] needs)
        {
            return new LotNeedSnapshot(index, true, 0f, 0f, 0f, needs);
        }

        private static ServiceNeed Need(CoverageService service, float users = 10f, int assigned = 1, float meters = 100f)
        {
            return new ServiceNeed(service, users, assigned, meters);
        }

        // ---- Catchment ----

        [Fact]
        public void CatchmentHasOnlyTheLotsOfThatBuildingAndServiceNearestFirst()
        {
            var lots = new[]
            {
                Home(1, Need(CoverageService.Elementary, 30f, 7, 300f)),
                Home(2, Need(CoverageService.Elementary, 20f, 7, 100f)),
                Home(3, Need(CoverageService.Elementary, 50f, 8, 50f)),
                Home(4, Need(CoverageService.HighSchool, 40f, 7, 10f)),
                Home(5, Need(CoverageService.Elementary, 0f, 7, 5f)),
                Home(7, Need(CoverageService.Elementary, 10f, 7, 450f)),
            };

            Catchment area = Catchment.Of(lots, 7, CoverageService.Elementary);

            Assert.Equal(3, area.Count);
            Assert.Equal(new[] { 2, 1, 7 }, area.Lots.Select(s => s.Lot.LotIndex));
            Assert.Equal(60f, area.Users);
            Assert.Equal(850f / 3f, area.AverageMeters, 3);
            Assert.Equal(450f, area.FarthestMeters);
            Assert.Equal(1, area.BeyondCount);
        }

        [Fact]
        public void EmptyCatchmentIsAllZero()
        {
            Catchment area = Catchment.Of(new[] { Home(1, Need(CoverageService.Elementary, 10f, 3, 50f)) }, 7, CoverageService.Elementary);

            Assert.Equal(0, area.Count);
            Assert.Empty(area.Lots);
            Assert.Equal(0f, area.Users);
            Assert.Equal(0f, area.AverageMeters);
            Assert.Equal(0f, area.FarthestMeters);
            Assert.Equal(0, area.BeyondCount);
        }

        [Fact]
        public void CatchmentOfNoBuildingIsEmpty()
        {
            var lots = new[] { Home(1, Need(CoverageService.Elementary, 10f, -1, -1f)) };

            Assert.Equal(0, Catchment.Of(lots, -1, CoverageService.Elementary).Count);
        }

        // ---- Analyzer integration ----

        [Fact]
        public void CityAnalyzerKeepsTheLotNeeds()
        {
            var lots = new[] { Home(1, Need(CoverageService.Hospital)) };
            var analyzer = new CityAnalyzer(DiagnosisEngine.Default);

            Assert.Empty(analyzer.Analyze(new[] { TestData.Open() }, new CityState()).LotNeeds);
            Assert.Single(analyzer.Analyze(new[] { TestData.Open() }, new CityState(), lots).LotNeeds);
        }

        [Fact]
        public void EachServiceBelongsToItsPanelCategory()
        {
            Assert.Equal(Category.Education, CoverageService.Elementary.Category());
            Assert.Equal(Category.Education, CoverageService.HighSchool.Category());
            Assert.Equal(Category.Education, CoverageService.University.Category());
            Assert.Equal(Category.Health, CoverageService.Hospital.Category());
            Assert.Equal(Category.Security, CoverageService.Police.Category());
            Assert.Equal(Category.Security, CoverageService.Fire.Category());
        }
    }
}
