using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Balance per service type, the gate of every "build" advice, the city stage and the card texts.</summary>
    public class AdvisorTests
    {
        private const int BigCity = 100000;

        /// <summary>One block has 10 workers and 50 places.</summary>
        private static readonly ServiceNumbers Numbers = new()
        {
            CapacityPerWorker = 5f, WorkersPerBlock = 10f, CostPerWorker = 2f, CostPerLot = 100f,
        };

        private static BuildingSnapshot Building(int lot, float users, float capacity, float expected = -1f, float x = 0f,
            bool open = true, int maxFloors = 1, CoverageService service = CoverageService.Elementary)
        {
            float full = expected < 0f ? capacity : expected;
            return new BuildingSnapshot
            {
                LotIndex = lot, Category = service.Category(), Service = service, TypeName = "School",
                IsBuilt = true, IsOpen = open, X = x, Users = users, Capacity = capacity, ExpectedCapacity = full,
                Workers = capacity / 5f, Jobs = full / 5f, FundingPercent = 100f, Floors = 1, MaxFloors = maxFloors,
            };
        }

        /// <summary>Lots in a line, 10 m apart, that use one building (-1 = none).</summary>
        private static IEnumerable<LotNeedSnapshot> Lots(int count, float users, int assigned, float x = 0f,
            CoverageService service = CoverageService.Elementary, float meters = 100f)
        {
            return Enumerable.Range(0, count).Select(i => new LotNeedSnapshot((int)x + i, true, x + (i * 10f), 0f, 0f,
                new[] { new ServiceNeed(service, users, assigned, assigned < 0 ? -1f : meters) }));
        }

        private static CityReport Report(IEnumerable<BuildingSnapshot> buildings, IEnumerable<LotNeedSnapshot> lots, CityState state = null)
        {
            return new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings.ToArray(), state ?? new CityState(), lots.ToArray());
        }

        private static CapacityBalance Balance(IEnumerable<LotNeedSnapshot> lots, params BuildingSnapshot[] buildings)
        {
            CityReport report = Report(buildings, lots);
            return CapacityBalance.Of(CoverageService.Elementary, report.Buildings, report.LotNeeds, Numbers);
        }

        private static List<Advice> Advise(CityState state, IEnumerable<LotNeedSnapshot> lots, params BuildingSnapshot[] buildings)
        {
            var services = Enum.GetValues(typeof(CoverageService)).Cast<CoverageService>().ToDictionary(s => s, _ => Numbers);
            return new ServicesAdvisor().Evaluate(new CitySnapshot(Report(buildings, lots, state), state, services)).ToList();
        }

        private static Advice Card(CityState state, IEnumerable<LotNeedSnapshot> lots, params BuildingSnapshot[] buildings)
        {
            return Advise(state, lots, buildings).SingleOrDefault(a => a.Group == null);
        }

        private static CityState City(int? population = BigCity, float? cashFlow = null)
        {
            return new CityState { Population = population, MonthlyCashFlow = cashFlow, HasFireBuildings = true };
        }

        private static AdviceTexts Texts()
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            formatter.SetLanguage("English");
            return new AdviceTexts(formatter, new ProblemTexts(formatter), _ => "Elementary School");
        }

        // ---------- Verdicts ----------

        [Fact]
        public void DemandWithoutAnyBuildingIsNoService()
        {
            CapacityBalance b = Balance(Lots(3, 10f, -1));

            Assert.Equal(BalanceVerdict.NoService, b.Verdict);
            Assert.Equal(30f, b.Demand);
            Assert.Equal(30f, b.UncoveredDemand);
        }

        [Fact]
        public void ClosedAndUnstaffedBuildingsAreNoServiceAndAreListed()
        {
            CapacityBalance b = Balance(Lots(3, 10f, -1), Building(1, 0f, 0f, 100f, open: false), Building(2, 0f, 0f, 100f));

            Assert.Equal(BalanceVerdict.NoService, b.Verdict);
            Assert.Equal(new[] { 1, 2 }, b.Idle.Select(i => i.Snapshot.LotIndex));
        }

        [Fact]
        public void AClosedBuildingAddsNoPlaces()
        {
            CapacityBalance b = Balance(Lots(6, 20f, 1), Building(1, 120f, 100f), Building(2, 0f, 100f, open: false));

            Assert.Equal(BalanceVerdict.Shortage, b.Verdict);
            Assert.Equal(100f, b.Capacity);
        }

        [Fact]
        public void MoreUsersThanPlacesIsShortageAndAsManyIsBalanced()
        {
            Assert.Equal(BalanceVerdict.Shortage, Balance(Lots(1, 101f, 1), Building(1, 101f, 100f)).Verdict);
            Assert.Equal(BalanceVerdict.Balanced, Balance(Lots(1, 100f, 1), Building(1, 100f, 100f)).Verdict);
        }

        [Fact]
        public void FreePlacesAreCountedPerBuilding()
        {
            CapacityBalance b = Balance(Lots(1, 10f, 1), Building(1, 150f, 100f), Building(2, 60f, 100f));

            Assert.Equal(40f, b.Free);
        }

        [Theory]
        [InlineData(200f, BalanceVerdict.Balanced)]     // 200 + 50 = 25 % of 1000: exactly at the edge
        [InlineData(199f, BalanceVerdict.Oversupply)]
        public void ABuildingIsOversizedOnlyBelowAQuarter(float users, BalanceVerdict verdict)
        {
            // The second building keeps the whole type above a quarter.
            CapacityBalance b = Balance(Lots(1, 10f, 1), Building(1, users, 1000f), Building(2, 900f, 1000f));

            Assert.Equal(verdict, b.Verdict);
            Assert.Equal(verdict == BalanceVerdict.Oversupply ? 1 : (int?)null, b.Oversized?.Snapshot.LotIndex);
        }

        [Theory]
        [InlineData(25f, BalanceVerdict.Balanced)]
        [InlineData(24f, BalanceVerdict.Oversupply)]
        public void TheWholeTypeIsOversizedBelowAQuarter(float users, BalanceVerdict verdict)
        {
            Assert.Equal(verdict, Balance(Lots(1, users, 1), Building(1, users, 100f)).Verdict);
        }

        [Fact]
        public void NoDemandAndNoBuildingIsBalanced()
        {
            Assert.Equal(BalanceVerdict.Balanced, Balance(new LotNeedSnapshot[0]).Verdict);
        }

        // ---------- Forecast ----------

        [Fact]
        public void ForecastFindsAnOversizedNewBuilding()
        {
            LotNeedSnapshot[] lots = Lots(10, 10f, -1).ToArray();

            Assert.Equal(ForecastResult.Safe, AssignmentForecast.Run(CoverageService.Elementary, lots, new BuildingReport[0], 0f, 0f, 600f, 50f));
            Assert.Equal(ForecastResult.Oversized, AssignmentForecast.Run(CoverageService.Elementary, lots, new BuildingReport[0], 0f, 0f, 601f, 50f));
        }

        [Fact]
        public void ForecastFindsAnOverloadedNewBuilding()
        {
            LotNeedSnapshot[] lots = Lots(10, 10f, -1).ToArray();

            Assert.Equal(ForecastResult.Overloaded, AssignmentForecast.Run(CoverageService.Elementary, lots, new BuildingReport[0], 0f, 0f, 50f, 50f));
        }

        // ---------- The gate ----------

        [Theory]
        [InlineData(CoverageService.Elementary)]
        [InlineData(CoverageService.HighSchool)]
        [InlineData(CoverageService.University)]
        [InlineData(CoverageService.Hospital)]
        [InlineData(CoverageService.Police)]
        [InlineData(CoverageService.Fire)]
        public void EveryServiceTypeGetsItsThreeCards(CoverageService service)
        {
            Advice none = Card(City(), Lots(10, 20f, -1, service: service));
            Assert.Equal(AdviceKeys.NoServiceTitle, none.TitleKey);
            Assert.Equal(service, none.Service);
            Assert.Equal(200, none.Plan.Building.People);   // The demand, without growth
            Assert.Equal(4, none.Plan.Building.Blocks);
            Assert.True(none.Plan.ForUnserved);

            Advice shortage = Card(City(), Lots(10, 20f, 1, 200f, service), Building(1, 200f, 100f, service: service));
            Assert.Equal(FireKeys.Of(AdviceKeys.ShortageTitle, service == CoverageService.Fire), shortage.TitleKey);
            Assert.Equal(AdviceKeys.FixBuild, shortage.FixKey);
            Assert.Equal(100, shortage.Plan.Building.People);   // users - capacity
            Assert.Equal(2, shortage.Plan.Building.Blocks);
            Assert.False(shortage.Plan.ForUnserved);

            Advice oversupply = Card(City(), Lots(1, 10f, 1, service: service), Building(1, 10f, 1000f, service: service));
            Assert.Equal(FireKeys.Of(AdviceKeys.OversupplyTitle, service == CoverageService.Fire), oversupply.TitleKey);
            Assert.Equal(Severity.Warning, oversupply.Severity);
            Assert.Null(oversupply.Plan);
        }

        [Fact]
        public void ABalancedTypeGetsNoCardEvenWhenItsLotsAreFar()
        {
            Assert.Null(Card(City(), Lots(5, 10f, 1, meters: 900f), Building(1, 50f, 100f)));
        }

        [Fact]
        public void FireCountsOnlyInACityWithAStation()
        {
            Assert.Null(Card(new CityState { Population = BigCity }, Lots(5, 10f, -1, service: CoverageService.Fire)));
        }

        [Fact]
        public void TwoNeighbourhoodsOfOneTypeGetOnePlan()
        {
            List<Advice> all = Advise(City(), Lots(5, 20f, -1).Concat(Lots(5, 20f, -1, 300f)));

            Assert.Single(all, a => a.Plan != null);
        }

        [Fact]
        public void AClosedBuildingIsRestoredInsteadOfBuildingAnother()
        {
            Advice none = Card(City(), Lots(5, 20f, -1), Building(1, 0f, 0f, 100f, open: false));
            Assert.Equal(AdviceKeys.FixRestore, none.FixKey);
            Assert.Null(none.Plan);

            Advice shortage = Card(City(), Lots(6, 20f, 1, 200f), Building(1, 120f, 100f), Building(2, 0f, 0f, 100f, x: 900f, open: false));
            Assert.Equal(AdviceKeys.FixRestore, shortage.FixKey);
            Assert.Null(shortage.Plan);
            Assert.Equal("First open, staff or finish what you have: School #2.", Texts().Fix(shortage));
        }

        [Fact]
        public void EmptyJobsAreFilledBeforeBuilding()
        {
            Advice a = Card(City(), Lots(6, 20f, 1, 200f), Building(1, 120f, 100f, 200f));

            Assert.Equal(AdviceKeys.FixStaff, a.FixKey);
            Assert.Null(a.Plan);
            Assert.Null(a.NoteKey);
            Assert.Equal("First fill the jobs of School #1 (20 of 40): zone more housing nearby.", Texts().Fix(a));
        }

        [Fact]
        public void AnOverloadedBuildingIsImprovedWhileOthersHaveFreeRoom()
        {
            Advice a = Card(City(), Lots(10, 40f, 1, 200f).Concat(Lots(1, 50f, 2, 5000f)),
                Building(1, 400f, 200f, maxFloors: 5), Building(2, 50f, 100f, x: 5000f));

            Assert.Equal(AdviceKeys.FixImprove, a.FixKey);
            Assert.Null(a.Plan);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        public void AnAlertThatWasAlreadyThereDoesNotBlockTheNewBuilding(int maxFloors)
        {
            // Two full towns 10 km apart: one new building helps one of them. The other one was overloaded before,
            // and keeps its alert whatever we build (G-06): only the alerts the new building creates count.
            Advice a = Card(City(), Lots(10, 30f, 1, 200f).Concat(Lots(10, 30f, 2, 10200f)),
                Building(1, 300f, 100f, maxFloors: maxFloors), Building(2, 300f, 100f, x: 10000f, maxFloors: maxFloors));

            Assert.Contains(a.FixKey, new[] { AdviceKeys.FixBuild, AdviceKeys.FixReplace });   // A small full building beside the site is replaced
            Assert.NotNull(a.Plan);
        }

        [Fact]
        public void TheNewBuildingShrinksUntilItGetsEnoughUsers()
        {
            // 450 places are missing (9 blocks), but only 50 users are near the one free site: 8 blocks are the limit.
            IEnumerable<LotNeedSnapshot> near = Lots(14, 100f, 1, -130f);
            Advice a = Card(City(), near.Concat(Lots(1, 50f, 1, 3000f)), Building(1, 1450f, 1000f));

            Assert.Equal(AdviceKeys.FixBuild, a.FixKey);
            Assert.Equal(8, a.Plan.Building.Blocks);
            Assert.Equal(400, a.Plan.Building.People);
        }

        // ---------- City stage ----------

        [Theory]
        [InlineData(CoverageService.Elementary, 3500)]
        [InlineData(CoverageService.HighSchool, 12000)]
        [InlineData(CoverageService.Hospital, 15000)]
        public void ASmallCityDoesNotNeedTheServiceYet(CoverageService service, int from)
        {
            // 1.3.2 F8: far from the mark: "not needed yet" (Info).
            Advice before = Card(City(from / 2), Lots(5, 20f, -1, service: service));
            Assert.Equal(AdviceKeys.NotNeededTitle, before.TitleKey);
            Assert.Equal(Severity.Info, before.Severity);
            Assert.False(before.IsProblem);
            Assert.Null(before.Plan);

            // 1.3.2 F8: just below the mark: "get ready" (Watch), not a problem yet.
            Advice near = Card(City(from - 1), Lots(5, 20f, -1, service: service));
            Assert.Equal(AdviceKeys.PrepareTitle, near.TitleKey);
            Assert.Equal(Severity.Watch, near.Severity);
            Assert.False(near.IsProblem);

            Assert.Equal(AdviceKeys.NoServiceTitle, Card(City(from), Lots(5, 20f, -1, service: service)).TitleKey);
        }

        [Fact]
        public void AnOverloadedBuildingIsAProblemInASmallCityToo()
        {
            Assert.Equal(AdviceKeys.ShortageTitle, Card(City(1000), Lots(10, 20f, 1, 200f), Building(1, 200f, 100f)).TitleKey);
        }

        [Fact]
        public void PoliceHasNoStageAndAnUnknownPopulationHidesNothing()
        {
            Assert.Equal(AdviceKeys.NoServiceTitle, Card(City(100), Lots(5, 20f, -1, service: CoverageService.Police)).TitleKey);
            Assert.Equal(AdviceKeys.NoServiceTitle, Card(City(null), Lots(5, 20f, -1)).TitleKey);
        }

        // ---------- Cards ----------

        [Fact]
        public void ProblemsComeBeforeInformation()
        {
            var view = new ViewFilter(null, new ServiceKind[0], BuildingFilter.All);
            List<Advice> all = Advise(City(5000), Lots(5, 20f, -1, service: CoverageService.HighSchool)
                .Concat(Lots(5, 20f, -1, 1000f, CoverageService.Police)));

            Assert.Equal(new[] { AdviceKeys.NoServiceTitle, AdviceKeys.NotNeededTitle }, view.Cards(all).Select(a => a.TitleKey));
        }

        [Fact]
        public void CardTextsHaveNoEmptyPlaceholder()
        {
            AdviceTexts texts = Texts();
            Advice none = Card(City(), Lots(10, 20f, -1));
            Advice over = Card(City(), Lots(1, 10f, 1), Building(1, 10f, 1000f));
            Advice early = Card(City(1000), Lots(5, 20f, -1));

            Assert.Equal("No working service: Elementary School", texts.Title(none));
            Assert.Equal("10 lots (200 users) have no open building of this type.", texts.Cause(none));
            Assert.Equal(string.Empty, texts.Note(none));
            Assert.Equal("Elementary School: School #1 is much larger than its users (10/1,000)", texts.Title(over));
            Assert.Equal("Lower its budget, or do not build more Elementary School for now.", texts.Fix(over));
            foreach (Advice a in new[] { none, over, early })
            {
                Assert.DoesNotContain("{", texts.Title(a) + texts.Cause(a) + texts.Fix(a) + texts.Note(a));
            }
        }

        // ---------- Plan texts ----------

        private static IReadOnlyList<string> PlanLines(float? cashFlow)
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            formatter.SetLanguage("English");
            AdvicePlan plan = Card(City(BigCity, cashFlow), Lots(10, 20f, -1)).Plan;
            return new PlanTexts(formatter, _ => "School", v => "$" + v.ToString("0")).Lines(CoverageService.Elementary, plan);
        }

        [Fact]
        public void PlanShowsTheCostAndTheCashFlow()
        {
            // 4 blocks x 10 workers x 2 + 100 for the lot = 180
            IReadOnlyList<string> lines = PlanLines(1000f);

            Assert.Contains(lines, l => l.Contains("$180"));
            Assert.Equal("Monthly cash flow: $1000 now, $820 with this building.", lines.Last());
        }

        [Fact]
        public void PlanWarnsWhenTheBudgetGoesNegative()
        {
            const string warning = "Your budget goes negative with this building: raise taxes or wait.";

            Assert.Equal(warning, PlanLines(179f).Last());
            Assert.DoesNotContain(warning, PlanLines(180f));
            Assert.DoesNotContain(PlanLines(null), l => l.StartsWith("Monthly cash flow"));
        }
    }
}
