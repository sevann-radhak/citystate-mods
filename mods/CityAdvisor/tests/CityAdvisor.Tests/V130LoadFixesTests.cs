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
    /// <summary>CrimeOutlook.SwitchOnTrace is static: the tests that read it run alone, not in parallel with other crime tests.</summary>
    [CollectionDefinition("Static crime trace", DisableParallelization = true)]
    public class StaticCrimeTraceCollection
    {
    }

    /// <summary>1.3.0: fixes from the tests of two cities (a load, a small new city).</summary>
    [Collection("Static crime trace")]
    public class V130LoadFixesTests
    {
        private static CrimeInput Lot(int i, float x) => new()
        {
            LotIndex = i, X = x, Z = 0f, Radius = 32f, Occupants = 100, IsHome = true, Resilience = 0.3f,
            Education = 60f, EducationTarget = 60f, PoliceLot = -1, Security = 10f,
            Elementary = new SchoolLink(3, 90f, 0.8f, 90f), HighSchool = new SchoolLink(4, 90f, 0.8f, 90f),
        };

        [Fact]
        public void TheSwitchOnTraceOfAnEarlierCityIsCleared()
        {
            CrimeInput[] lots = Enumerable.Range(1, 5).Select(i => Lot(i, i * 10f)).ToArray();
            CrimeOutlook.Evaluate(lots, new CrimeClasses(new Dictionary<int, float> { [0] = 0.3f, [1] = 0.6f }, 0, 1), 0f, new[] { new OffStation(50, 0f, 0f, 3_000f) });
            Assert.NotEqual(string.Empty, CrimeOutlook.SwitchOnTrace);

            CrimeOutlook.Evaluate(new CrimeInput[0]);
            Assert.Equal(string.Empty, CrimeOutlook.SwitchOnTrace);
        }

        [Fact]
        public void TheDebtIsNotJudgedBeforeTheGameHasItsGdp()
        {
            // Just after a load: GDP 0, the limit is the game's floor of 100 000.
            var loading = new FinanceSnapshot { DebtTotal = 1_400_612, DebtLimit = 100_000, ModeledGdp = 0 };
            Assert.False(loading.DebtReady);
            Assert.False(FinanceMath.IsHighDebt(loading));
            Assert.Null(FinanceView.DebtShareOfLimit(loading));

            // A limit from an earlier moment than the GDP (below 0.67 x GDP): not judged either.
            Assert.False(new FinanceSnapshot { DebtTotal = 1_400_612, DebtLimit = 100_000, ModeledGdp = 1_200_000 }.DebtReady);

            // A small city: the floor is the real limit.
            var small = new FinanceSnapshot { DebtTotal = 55_052, DebtLimit = 100_000, ModeledGdp = 11_100 };
            Assert.True(small.DebtReady);
            Assert.True(FinanceMath.IsHighDebt(small));
        }

        [Fact]
        public void TheGoalsWaitForTheGamePopulation()
        {
            var goal = new MilestoneGoalView { LabelKey = "ms_pop50k", Value = 0f, Target = 50_000f };
            var loading = new CityOverview { Finance = new FinanceSnapshot { ModeledGdp = 1_000 }, Milestones = new MilestoneSnapshot { Goals = new[] { goal } } };
            Assert.False(loading.GameStatsReady);
            Assert.True((loading with { Milestones = new MilestoneSnapshot { Goals = new[] { goal with { Value = 88_504f } } } }).GameStatsReady);
            Assert.False((loading with { Finance = new FinanceSnapshot { ModeledGdp = 0 }, Milestones = null }).GameStatsReady);
        }

        private static CitySnapshot City(float flow, params BuildingSnapshot[] buildings)
        {
            CityState state = new() { MonthlyCashFlow = flow };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, state);
            return new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>());
        }

        [Fact]
        public void WastedMoneyDoesNotHideTheLowerBudgetCard()
        {
            BuildingSnapshot School(int lot) => new()
            {
                LotIndex = lot, Category = Category.Education, Service = CoverageService.Elementary, IsBuilt = true, IsOpen = true,
                Users = 36f, Capacity = 320f, Jobs = 4f, Workers = 4f, BuildingBudget = 100f, FundingPercent = 100f, MonthlyCost = 350f,
            };
            CitySnapshot city = City(-2_528f, School(1), School(2));
            var wasted = new Advice
            {
                Id = "services|Elementary|expenses", Severity = Severity.Warning, Service = CoverageService.Elementary,
                Group = new ProblemGroup(Category.Education, ProblemId.Expenses, Severity.Warning, new List<BuildingReport>(), 72f, 640f, 0f),
            };
            Advice card = ServicesAdvisor.BudgetLowerAdvice(city, new[] { wasted }).Single();
            Assert.Equal(TextKeys.BudgetLowerTitle, card.TitleKey);
        }

        [Fact]
        public void FreeGoalStepsComeFirstAndNoHospitalWithoutHomesAtRisk()
        {
            var pulse = new PulseSnapshot
            {
                Indicators = new[] { new PulseIndicator { Variable = 14, Parts = new[] { new PulsePart("hospcomm", 0f), new PulsePart("rby", 0f), new PulsePart("nat", 20f) } } },
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], new CityState());
            var goal = new MilestoneGoalView { LabelKey = "ms_pop2k", Value = 641f, Target = 2_000f };
            IReadOnlyList<CoachAction> actions = GoalCoach.Actions(goal, new CoachInputs(null, null, pulse, report));
            Assert.DoesNotContain(actions, a => a.Do.Key == CoachKeys.DoHospital);
            Assert.Equal(CoachKeys.DoShops, actions[0].Do.Key);
            Assert.Equal(CoachCostKind.Free, actions[0].Cost.Kind);
        }

        [Fact]
        public void ANewBuildingThatBringsTheHomesOnlyALittleCloserAddsLittle()
        {
            Assert.True(ServicesAdvisor.SmallGain(234f, 232f));     // 2 m: no new building
            Assert.True(ServicesAdvisor.SmallGain(800f, 730f));     // 70 m is below 10 % of 800 (80 m)
            Assert.False(ServicesAdvisor.SmallGain(800f, 500f));    // 300 m: a big gain
            Assert.False(ServicesAdvisor.SmallGain(0f, 0f));        // No building now: nothing to compare
        }

        [Fact]
        public void IdleBuildingsCountOnlyNearAndOfTheSameService()
        {
            BuildingSnapshot Off(CoverageService service, float x, bool open = false) => new()
            {
                LotIndex = (int)x + 1, Category = service.Category(), Service = service, IsBuilt = true, IsOpen = open,
                Jobs = 10f, Workers = open ? 10f : 0f, X = x, Capacity = 100f,
            };
            CitySnapshot city = City(0f, Off(CoverageService.Police, 100f), Off(CoverageService.Elementary, 2_000f), Off(CoverageService.Fire, 300f, open: true));
            Assert.True(ServicesAdvisor.IdleNear(city, CoverageService.Police, 0f, 0f));
            Assert.False(ServicesAdvisor.IdleNear(city, CoverageService.Elementary, 0f, 0f));   // Too far
            Assert.False(ServicesAdvisor.IdleNear(city, CoverageService.Fire, 0f, 0f));         // Open and staffed
            Assert.False(ServicesAdvisor.IdleNear(city, CoverageService.Hospital, 0f, 0f));     // None of the service
        }

        [Fact]
        public void APoliceStationThatIsOffNearMeansNoNewStation()
        {
            var classes = new CrimeClasses(new Dictionary<int, float> { [0] = 0.3f, [1] = 0.6f }, 0, 1);
            CrimeInput[] lots = Enumerable.Range(1, 5).Select(i => Lot(i, i * 10f)).ToArray();
            CrimeZone near = CrimeOutlook.Evaluate(lots, classes, 3_000f, new[] { new OffStation(50, 0f, 0f, 3_000f) }).Zones[0];
            Assert.Contains(near.Steps, s => s.Action == CrimeAction.SwitchOnPolice);
            Assert.DoesNotContain(near.Steps, s => s.Action == CrimeAction.NewPolice);

            CrimeZone far = CrimeOutlook.Evaluate(lots, classes, 3_000f, new[] { new OffStation(50, 5_000f, 0f, 3_000f) }).Zones[0];
            Assert.Contains(far.Steps, s => s.Action == CrimeAction.NewPolice);
        }

        [Fact]
        public void AnAlreadyNegativeBalanceHasItsOwnText()
        {
            Assert.Contains(CoverageKeys.PlanStillNegative, LocalizationKeys());
        }

        private static IEnumerable<string> LocalizationKeys() =>
            System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(LocDir(), "English.json")))
                .RootElement.GetProperty("entries").EnumerateArray().Select(e => e.GetProperty("key").GetString());

        private static string LocDir()
        {
            string dir = System.AppContext.BaseDirectory;
            while (dir != null && !System.IO.Directory.Exists(System.IO.Path.Combine(dir, "src", "CityAdvisor", "Loc")))
            {
                dir = System.IO.Path.GetDirectoryName(dir);
            }
            return System.IO.Path.Combine(dir, "src", "CityAdvisor", "Loc");
        }
    }
}
