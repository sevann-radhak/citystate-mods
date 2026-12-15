using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Order of the Problems tab: severity, then impact, then homes affected.</summary>
    public class ImpactTests
    {
        private static readonly ViewFilter All = new(null, null, BuildingFilter.All);

        private static Advice Card(string id, Severity severity, Impact impact, int homes = 0)
        {
            return new Advice { Id = id, Severity = severity, Impact = impact, Homes = homes };
        }

        [Fact]
        public void SeverityThenImpactThenHomes()
        {
            var cards = new[]
            {
                Card("info", Severity.Info, Impact.Danger, 900),
                Card("warning economy", Severity.Warning, Impact.Economy, 500),
                Card("warning social, few homes", Severity.Warning, Impact.Social, 5),
                Card("warning social, many homes", Severity.Warning, Impact.Social, 50),
                Card("critical comfort", Severity.Critical, Impact.Comfort, 1),
                Card("critical danger", Severity.Critical, Impact.Danger, 1),
                Card("critical city", Severity.Critical, Impact.CityWide),
            };

            Assert.Equal(new[]
            {
                "critical city", "critical danger", "critical comfort",
                "warning social, many homes", "warning social, few homes", "warning economy", "info",
            }, All.Cards(cards).Select(c => c.Id));
        }

        [Theory]
        [InlineData(ProblemId.Bankrupt, Category.Nature, Impact.CityWide)]
        [InlineData(ProblemId.NetworkOverloaded, Category.Energy, Impact.CityWide)]
        [InlineData(ProblemId.Flooded, Category.Nature, Impact.Danger)]
        [InlineData(ProblemId.NoRoad, Category.Education, Impact.Danger)]
        [InlineData(ProblemId.NoWorkers, Category.Security, Impact.Danger)]
        [InlineData(ProblemId.SwitchedOff, Category.Water, Impact.Danger)]
        [InlineData(ProblemId.OverCapacity, Category.Health, Impact.Social)]
        [InlineData(ProblemId.OverCapacity, Category.Education, Impact.Social)]
        [InlineData(ProblemId.NoWorkers, Category.Transport, Impact.Comfort)]
        public void EachProblemHasItsFixedWeight(ProblemId problem, Category category, Impact impact)
        {
            Assert.Equal(impact, ImpactRules.Of(problem, category));
        }

        [Fact]
        public void TheOrderOfTheWeightsIsFixed()
        {
            Assert.Equal(new[] { Impact.Comfort, Impact.Economy, Impact.Social, Impact.Danger, Impact.CityWide },
                System.Enum.GetValues(typeof(Impact)).Cast<Impact>().OrderBy(i => (int)i));
        }

        [Fact]
        public void HomesAreCountedPerServiceAndANetworkCountsThemAll()
        {
            static LotNeedSnapshot Lot(int index, bool home, int police) => new(index, home, 0f, 0f, 0f,
                new[] { new ServiceNeed(CoverageService.Police, 10f, police, 50f) });
            var station = new BuildingSnapshot
            {
                LotIndex = 1, Category = Category.Security, Service = CoverageService.Police, IsBuilt = true, IsOpen = true,
                Users = 30f, Capacity = 10f, ExpectedCapacity = 10f, Workers = 1f, Jobs = 1f, Floors = 1, MaxFloors = 1,
            };
            var state = new CityState { PowerLoad = 1.5f };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { station }, state,
                new[] { Lot(10, true, 1), Lot(11, true, 1), Lot(12, false, 1), Lot(13, true, 2) });
            var services = new System.Collections.Generic.Dictionary<CoverageService, ServiceNumbers>();

            var cards = All.Cards(new ServicesAdvisor().Evaluate(new CitySnapshot(report, state, services)));

            Assert.Equal(new[] { Category.Energy, Category.Security }, cards.Select(c => c.Category));
            Assert.Equal(new[] { 3, 2 }, cards.Select(c => c.Homes));
        }
    }
}
