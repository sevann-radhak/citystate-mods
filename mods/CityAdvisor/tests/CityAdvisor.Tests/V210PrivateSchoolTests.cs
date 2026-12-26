using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.1.0: private schools. The reach of the homes that choose a private school near a full public school.</summary>
    public class V210PrivateSchoolTests
    {
        private static LotNeedSnapshot Home(int lot, float x, float z, float pupils, int school, bool choosesPrivate = true) =>
            new(lot, true, x, 0f, z, new[] { new ServiceNeed(CoverageService.Elementary, pupils, school, 0f) }) { ChoosesPrivate = choosesPrivate };

        [Fact]
        public void NoHomesMeansNoReach()
        {
            Assert.Equal(0, PrivateRelief.PupilsWithinReach(new List<LotNeedSnapshot>(), CoverageService.Elementary, new HashSet<int> { 9 }));
        }

        [Fact]
        public void OnlyHomesThatChooseAPrivateSchoolCount()
        {
            var lots = new List<LotNeedSnapshot>
            {
                Home(1, 0f, 0f, 100f, school: 9),
                Home(2, 10f, 0f, 200f, school: 9, choosesPrivate: false),
            };
            Assert.Equal(100, PrivateRelief.PupilsWithinReach(lots, CoverageService.Elementary, new HashSet<int> { 9 }));
        }

        [Fact]
        public void OnlyHomesOfAFullSchoolCount()
        {
            var lots = new List<LotNeedSnapshot>
            {
                Home(1, 0f, 0f, 100f, school: 9),
                Home(2, 10f, 0f, 200f, school: 8),
            };
            Assert.Equal(100, PrivateRelief.PupilsWithinReach(lots, CoverageService.Elementary, new HashSet<int> { 9 }));
        }

        [Fact]
        public void HomesBeyondOneKilometreDoNotAddUp()
        {
            var lots = new List<LotNeedSnapshot>
            {
                Home(1, 0f, 0f, 100f, school: 9),
                Home(2, 999f, 0f, 150f, school: 9),
                Home(3, 2100f, 0f, 400f, school: 9),
            };
            // Home 2 reaches home 1 only (250); home 3 is alone (400); home 1 and 3 are too far apart. 400 wins.
            Assert.Equal(400, PrivateRelief.PupilsWithinReach(lots, CoverageService.Elementary, new HashSet<int> { 9 }));
        }

        [Fact]
        public void TheSumIsWithinOneKilometreOfACentre()
        {
            var lots = new List<LotNeedSnapshot>
            {
                Home(1, 0f, 0f, 100f, school: 9),
                Home(2, 600f, 0f, 150f, school: 9),
                Home(3, 1200f, 0f, 300f, school: 9),
            };
            // Centre home 2 reaches homes 1 and 3 (600 m each): 100 + 150 + 300 = 550.
            Assert.Equal(550, PrivateRelief.PupilsWithinReach(lots, CoverageService.Elementary, new HashSet<int> { 9 }));
        }

        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(100, 0, 100)]
        [InlineData(100, 300, 25)]
        public void TheShareWorksWithoutPublicSchools(double privatePupils, double publicPupils, int percent)
        {
            Assert.Equal(percent, PrivateSchool.SharePercent(privatePupils, publicPupils));
        }

        /// <summary>One full public school (lot 9) with homes near it, and the middle and high income residents of the city.</summary>
        private static Advice Card(CoverageService service, int middle, int high, float pupils, ProblemId problem = ProblemId.Full)
        {
            var school = new BuildingSnapshot
            {
                LotIndex = 9, Category = Category.Education, TypeName = "School", IsBuilt = true, IsOpen = true, Users = 500f, Capacity = 500f,
                Workers = 50f, Jobs = 50f, Service = service, Floors = 1, MaxFloors = 1,
            };
            var home = new LotNeedSnapshot(1, true, 0f, 0f, 0f, new[] { new ServiceNeed(service, pupils, 9, 0f) }) { ChoosesPrivate = true };
            var demand = new DemandSnapshot(new[]
            {
                new DemandLine(TaxClass.MiddleIncome, 0f, 100f, -100f, 0f, middle, 10f),
                new DemandLine(TaxClass.HighIncome, 0f, 100f, -100f, 0f, high, 10f),
            });
            var state = new CityState { Overview = new CityOverview { Demand = demand } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { school }, state, new[] { home });
            var city = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>());
            var card = new Advice
            {
                Id = "services|test",
                Service = service,
                Group = new ProblemGroup(Category.Education, problem, Severity.Warning, report.Buildings, 500f, 500f, 0f),
                FixFirst = new[] { new TextRef("first") },
                Plan = new AdvicePlan(),
            };
            Advice result = ServicesAdvisor.WithPrivateSchool(card, city);
            Assert.Same(card.FixFirst, result.FixFirst);
            Assert.Same(card.Plan, result.Plan);
            return result;
        }

        [Theory]
        [InlineData(CoverageService.Elementary, 1500, 500, 40f, ProblemId.Full, true)]
        [InlineData(CoverageService.Elementary, 1500, 499, 40f, ProblemId.Full, false)]      // The game locks the button below 2000
        [InlineData(CoverageService.HighSchool, 2000, 999, 40f, ProblemId.Full, false)]      // and below 3000
        [InlineData(CoverageService.HighSchool, 2000, 1000, 40f, ProblemId.NearlyFull, true)]
        [InlineData(CoverageService.Elementary, 5000, 5000, 29f, ProblemId.Full, false)]     // Too few pupils
        [InlineData(CoverageService.Elementary, 5000, 5000, 40f, ProblemId.NoWorkers, false)]
        [InlineData(CoverageService.University, 5000, 5000, 40f, ProblemId.Full, false)]
        public void TheLineShowsOnlyWithAllItsConditions(CoverageService service, int middle, int high, float pupils, ProblemId problem, bool shows)
        {
            Advice card = Card(service, middle, high, pupils, problem);
            Assert.Equal(shows, card.FixAfter?.LastOrDefault()?.Key == TextKeys.PrivateRelief);
        }

        [Fact]
        public void NoFullSchoolMeansNoReach()
        {
            var lots = new List<LotNeedSnapshot> { Home(1, 0f, 0f, 100f, school: 9) };
            Assert.Equal(0, PrivateRelief.PupilsWithinReach(lots, CoverageService.Elementary, new HashSet<int>()));
        }
    }
}
