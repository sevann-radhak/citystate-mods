using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.3.0: raise or lower the budget of a service or a building, compared by value like build and switch on.</summary>
    public class V130BudgetTests
    {
        private static CrimeClasses Classes() => new(new Dictionary<int, float> { [0] = 0.3f, [1] = 0.6f }, 0, 1);

        private static CrimeInput Lot(float funding) => new()
        {
            LotIndex = 1, X = 0f, Z = 0f, Radius = 32f, Occupants = 1200, IsHome = true, Resilience = 0.3f,
            Education = 60f, EducationTarget = 60f, PoliceLot = 9, PoliceQuality = 40f, PoliceUsage = 0.6f, Security = 10f,
            PoliceUtilization = 100f, PoliceBudget = 100f, PoliceFunding = funding,
            Elementary = new SchoolLink(3, 90f, 0.8f, 90f), HighSchool = new SchoolLink(4, 90f, 0.8f, 90f),
        };

        private static BuildingSnapshot Station(int lot, float users, float capacity, float budget = 100f, float funding = 100f, float cost = 1_000f) => new()
        {
            LotIndex = lot, Category = Category.Security, Service = CoverageService.Police, IsBuilt = true, IsOpen = true,
            Users = users, Capacity = capacity, BuildingBudget = budget, FundingPercent = funding, MonthlyCost = cost, Jobs = 10f, Workers = 10f,
        };

        private static CitySnapshot City(float? flow, params BuildingSnapshot[] buildings)
        {
            CityState state = new() { MonthlyCashFlow = flow };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, state);
            return new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>());
        }

        [Fact]
        public void AnUnsafeAreaWithLowPoliceFundingGetsTheRaiseStepWithItsCost()
        {
            CrimeZone zone = CrimeOutlook.Evaluate(new[] { Lot(60f) }, Classes()).Zones[0];
            CrimeStep fund = zone.Steps.Single(s => s.Action == CrimeAction.PoliceFunding);
            Assert.Equal(60, fund.Args[0]);
            Assert.True(fund.Cut >= CrimeOutlook.MinCut);

            // Full funding: no such step.
            Assert.DoesNotContain(CrimeOutlook.Evaluate(new[] { Lot(100f) }, Classes()).Zones[0].Steps, s => s.Action == CrimeAction.PoliceFunding);

            // Cost: 1 000 a month at 50 % funding -> +1 000 to reach 100 %.
            CitySnapshot city = City(100f, Station(5, 10f, 100f, funding: 50f));
            Assert.Equal(1_000f, ServicesAdvisor.FundingRaise(city, CoverageService.Police), 1);
        }

        [Fact]
        public void HalfEmptyBuildingsGetALowerBudgetCardWhenTheBalanceIsNegative()
        {
            CitySnapshot city = City(-500f, Station(5, 10f, 100f), Station(6, 40f, 100f, budget: 80f), Station(7, 90f, 100f));
            Advice card = ServicesAdvisor.BudgetLowerAdvice(city, new List<Advice>()).Single();
            Assert.Equal(TextKeys.BudgetLowerTitle, card.TitleKey);
            Assert.Equal(2, card.Args[1]);   // The station at 90 % is not underused
            // 1 000 x 25 / 100 + 1 000 x 5 / 80 = 250 + 62.5
            Assert.Equal(312.5f, ((MoneyArg)card.Args[5]).Value, 1);
            Assert.Equal(2, card.Places.Count);
        }

        [Fact]
        public void NoLowerBudgetCardWithAPositiveBalanceOrAProblem()
        {
            Assert.Empty(ServicesAdvisor.BudgetLowerAdvice(City(500f, Station(5, 10f, 100f)), new List<Advice>()));

            CitySnapshot city = City(-500f, Station(5, 10f, 100f));
            var crime = new Advice { Id = "crime|1", Severity = Severity.Warning };
            Assert.Empty(ServicesAdvisor.BudgetLowerAdvice(city, new[] { crime }));
        }

        [Fact]
        public void NothingIsProposedWhenThereIsNoProblemAndTheMoneyIsFine()
        {
            CitySnapshot city = City(500f, Station(5, 90f, 100f));
            Assert.Empty(ServicesAdvisor.BudgetLowerAdvice(city, new List<Advice>()));
            Assert.Equal(0f, ServicesAdvisor.FundingRaise(city, CoverageService.Police));
            Assert.DoesNotContain(CrimeOutlook.Evaluate(new[] { Lot(100f) with { Security = 90f } }, Classes()).Zones.SelectMany(z => z.Steps),
                s => s.Action == CrimeAction.PoliceFunding);
        }

        [Fact]
        public void A75PercentBudgetOnAHalfEmptyBuildingIsNotAProblem()
        {
            var rule = new LowBuildingBudgetRule();
            Assert.Null(rule.Evaluate(Station(5, 10f, 100f, budget: 75f), new CityState()));
            Assert.NotNull(rule.Evaluate(Station(5, 90f, 100f, budget: 75f), new CityState()));
            Assert.NotNull(rule.Evaluate(Station(5, 10f, 100f, budget: 60f), new CityState()));
        }

        [Fact]
        public void TheRaiseStepIsOrderedByValueWithTheOthers()
        {
            var cost = new Dictionary<CrimeAction, double?> { [CrimeAction.PoliceFunding] = 1_200, [CrimeAction.NewPolice] = 50_000 };
            var steps = new List<CrimeStep>
            {
                new(CrimeAction.NewPolice, 0.30f, -1, new object[0]),
                new(CrimeAction.PoliceFunding, 0.20f, -1, new object[] { 60 }),
            };
            List<CrimeStep> order = ServicesAdvisor.OrderByValue(steps, s => cost[s.Action], _ => false);
            Assert.Equal(CrimeAction.PoliceFunding, order[0].Action);
        }

        private static CrimeInput SchoolLot(float funding, float uniBudget) => Lot(100f) with
        {
            PoliceQuality = 100f, Education = 20f, EducationTarget = 20f,
            Elementary = new SchoolLink(3, 40f, 0.8f, 90f, 60f, 100f, 100f, funding),
            HighSchool = new SchoolLink(4, 40f, 0.8f, 90f, 60f, 100f, 100f, funding),
            University = new SchoolLink(5, 30f, 0.8f, 90f, 60f, 100f, uniBudget, 100f),
        };

        [Fact]
        public void LowEducationFundingGivesARaiseStep()
        {
            CrimeZone zone = CrimeOutlook.Evaluate(new[] { SchoolLot(50f, 100f) }, Classes()).Zones[0];
            CrimeStep fund = zone.Steps.Single(s => s.Action == CrimeAction.EducationFunding);
            Assert.Equal(50, fund.Args[0]);
            Assert.True(fund.Cut > 0f);
            Assert.DoesNotContain(CrimeOutlook.Evaluate(new[] { SchoolLot(100f, 100f) }, Classes()).Zones[0].Steps, s => s.Action == CrimeAction.EducationFunding);
        }

        [Fact]
        public void AUniversityWithALowBudgetGivesARaiseStep()
        {
            CrimeZone zone = CrimeOutlook.Evaluate(new[] { SchoolLot(100f, 40f) }, Classes()).Zones[0];
            CrimeStep uni = zone.Steps.Single(s => s.Action == CrimeAction.UniversityBudget);
            Assert.Equal(5, uni.TargetLot);
            Assert.Equal(40, uni.Args[0]);
            Assert.True(uni.Cut > 0f);
        }

        [Fact]
        public void EducationFundingCostsTheSchoolsAndTheUniversities()
        {
            BuildingSnapshot School(int lot, CoverageService service) => new()
            {
                LotIndex = lot, Category = Category.Education, Service = service, IsBuilt = true, IsOpen = true,
                Users = 10f, Capacity = 100f, FundingPercent = 50f, MonthlyCost = 500f,
            };
            CitySnapshot city = City(100f, School(1, CoverageService.Elementary), School(2, CoverageService.HighSchool), School(3, CoverageService.University));
            Assert.Equal(1_500f, ServicesAdvisor.EducationFundingRaise(city), 1);
        }

        [Fact]
        public void HealthFundingCountsTheHomesNearOpenHospitals()
        {
            var hospital = new BuildingSnapshot
            {
                LotIndex = 12, Category = Category.Health, Service = CoverageService.Hospital, IsBuilt = true, IsOpen = true,
                Users = 10f, Capacity = 100f, Workers = 10f, Jobs = 10f, FundingPercent = 50f, MonthlyCost = 800f,
            };
            CitySnapshot city = City(100f, hospital);
            var near = new HomeAtRisk(new HomeHealthInput { LotIndex = 1, X = 100f, Z = 0f, Residents = 4 }, Severity.Warning, default);
            var far = new HomeAtRisk(new HomeHealthInput { LotIndex = 2, X = 5_000f, Z = 0f, Residents = 4 }, Severity.Warning, default);
            (int homes, int funding, float monthly) = ServicesAdvisor.HealthFunding(city, new[] { near, far }).Value;
            Assert.Equal(1, homes);
            Assert.Equal(50, funding);
            Assert.Equal(800f, monthly, 1);
            Assert.Null(ServicesAdvisor.HealthFunding(city, new[] { far }));
        }

        [Fact]
        public void BudgetTextsExistInEnglishAndSpanish()
        {
            Dictionary<string, string> en = LocFiles.Load("English.json");
            Dictionary<string, string> es = LocFiles.Load("Spanish.json");
            foreach (string key in new[] { TextKeys.BudgetLowerTitle, TextKeys.BudgetLowerCause, TextKeys.BudgetLowerFix,
                CrimeKeys.Step(CrimeAction.PoliceFunding), CrimeKeys.StepWithCost(CrimeAction.PoliceFunding),
                CrimeKeys.Step(CrimeAction.EducationFunding), CrimeKeys.StepWithCost(CrimeAction.UniversityBudget), TextKeys.HealthFixFunding })
            {
                Assert.True(en.ContainsKey(key), key);
                Assert.True(es.ContainsKey(key), key);
            }
        }
    }
}
