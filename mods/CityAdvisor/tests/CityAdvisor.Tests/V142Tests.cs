using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Rules;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.4.2: fixes from the star 3 playtest.</summary>
    public class V142Tests
    {
        private static DemandLine Line(TaxClass c, float demand) => new(c, demand, 100f, -100f, demand, DemandSnapshot.IsHome(c) ? 1000 : 100, 10f);

        private static CoachInputs Inputs(float basicRetail, float advancedRetail, float residential)
        {
            DemandSnapshot demand = new(Enum.GetValues(typeof(TaxClass)).Cast<TaxClass>().Select(c =>
                c == TaxClass.BasicRetail ? Line(c, basicRetail) : c == TaxClass.AdvancedRetail ? Line(c, advancedRetail) : Line(c, 0f)).ToList());
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], new CityState { Overview = new CityOverview { Demand = demand } });
            CityEconomy economy = CityEconomy.Empty with { ResidentialDemand = residential };
            return new CoachInputs(null, economy, null, report);
        }

        // ---------- S1: "zone shops" only when basic shops have demand ----------

        [Fact]
        public void BasicShopsWithDemandMeanZoneShops()
        {
            Assert.Equal(CoachKeys.DoShops, GoalCoach.ShopsStep(Inputs(40f, 0f, 800f)).Key);
        }

        [Fact]
        public void OverBuiltBasicShopsAndPeopleWhoWantHomesMeanHomesNextToTheShops()
        {
            // Test Advisor at 14,353: basic retail -81, advanced retail +52, homes missing for 817 residents.
            Assert.Equal(CoachKeys.DoHomesNearShops, GoalCoach.ShopsStep(Inputs(-81f, 52f, 817f)).Key);
        }

        [Fact]
        public void OverBuiltBasicShopsWithoutHomeDemandMeanAdvancedShops()
        {
            Assert.Equal(CoachKeys.DoShopsAdvanced, GoalCoach.ShopsStep(Inputs(-81f, 52f, 0f)).Key);
        }

        [Fact]
        public void NoDemandForAnyShopOrHomeMeansNoStep()
        {
            Assert.Null(GoalCoach.ShopsStep(Inputs(-81f, -5f, 0f)));
        }
        // ---------- B6: who can ride a line, as the game decides it ----------

        private static TransitLine BusLine(int users, float[] stopX, int[] roads = null) => new()
        {
            Id = 7,
            Number = 1,
            Stops = stopX.Select(x => new MapPoint(x, 0f, 0f)).ToList(),
            StopRoads = roads ?? Array.Empty<int>(),
            Points = stopX.Select(x => new MapPoint(x, 0f, 0f)).ToList(),
            Stats = new TransitLineStats { LineId = 7, Users = users, Assigned = 4, Optimal = 4, Stops = stopX.Length, LengthMeters = 2000f, Speed = 1f },
        };

        [Fact]
        public void HomeAndJobNearTwoStopsCanRide()
        {
            TransitLine line = BusLine(0, new[] { 0f, 2000f }, new[] { 1, 2 });
            CommuteFlow[] flows = { new(100f, 100f, 1900f, 50f, 3, false), new(5000f, 0f, 1900f, 0f, 2, false) };
            Assert.Equal(3, BusTrips.ReadyWorkers(line, flows, 400f));
        }

        [Fact]
        public void HomeAndJobAtTheSameRoadCannotRide()
        {
            // The game skips a pair of stops on one road (PathfindByBus: roadIndex differs).
            TransitLine line = BusLine(0, new[] { 0f, 300f }, new[] { 4, 4 });
            CommuteFlow[] flows = { new(0f, 0f, 300f, 0f, 3, false) };
            Assert.Equal(0, BusTrips.ReadyWorkers(line, flows, 400f));
        }

        [Fact]
        public void ReachIsManhattanLikeTheGame()
        {
            TransitLine line = BusLine(0, new[] { 0f, 2000f }, new[] { 1, 2 });
            // 250 + 250 = 500 m Manhattan from the first stop: out of reach, though only 354 m in a straight line.
            CommuteFlow[] flows = { new(250f, 250f, 2000f, 0f, 3, false) };
            Assert.Equal(0, BusTrips.ReadyWorkers(line, flows, 400f));
        }

        [Fact]
        public void NoOneCanRideGivesTheCardAtOnceAsAWarning()
        {
            TransitLine line = BusLine(0, new[] { 0f, 2000f }, new[] { 1, 2 });
            IReadOnlyList<Advice> cards = TransitRules.Evaluate(new[] { line }, null, out _, month: 40, ready: new Dictionary<int, int> { [7] = 0 });
            Advice card = Assert.Single(cards);
            Assert.Equal(TransitRules.NoRidersNoneCause, card.CauseKey);
            Assert.Equal(TransitRules.NoRidersNoneFix, card.FixKey);
            Assert.Equal(Severity.Warning, card.Severity);
        }

        [Fact]
        public void PeopleWhoCanRideGetTimeAndTheCount()
        {
            TransitLine line = BusLine(0, new[] { 0f, 2000f }, new[] { 1, 2 });
            Dictionary<int, int> ready = new() { [7] = 120 };
            IReadOnlyList<Advice> early = TransitRules.Evaluate(new[] { line }, null, out Dictionary<int, int> counts, month: 40, ready: ready);
            Assert.Empty(early);
            IReadOnlyList<Advice> late = TransitRules.Evaluate(new[] { line }, counts, out _, month: 46, ready: ready);
            Advice card = Assert.Single(late);
            Assert.Equal(TransitRules.NoRidersReadyCause, card.CauseKey);
            Assert.Equal(120, card.Args[3]);
        }

        [Fact]
        public void WithoutTripsTheOldCardStays()
        {
            TransitLine line = BusLine(0, new[] { 0f, 2000f });
            IReadOnlyList<Advice> cards = TransitRules.Evaluate(new[] { line }, new Dictionary<int, int> { [7] = 30 }, out _, month: 40, ready: null);
            Assert.Equal(TransitRules.NoRidersCause, Assert.Single(cards).CauseKey);
            Assert.Null(BusTrips.ByLine(new[] { line }, null, 400f));
        }
        // ---------- T1: the service chips count the cards of the Problems list ----------

        private static Advice Card(Category c, Severity s, string id = "x") => new() { Id = id + c + s, Category = c, Severity = s };

        [Fact]
        public void ChipsAddUpToTheServicesBadge()
        {
            // The playtest screen: badge 8, chips 5 before (buildings of the worst level only).
            Advice[] cards =
            {
                Card(Category.Energy, Severity.Critical), Card(Category.Transport, Severity.Critical, "a"), Card(Category.Transport, Severity.Warning, "b"),
                Card(Category.Transport, Severity.Warning, "c"), Card(Category.Transport, Severity.Warning, "d"), Card(Category.Education, Severity.Warning, "e"),
                Card(Category.Education, Severity.Warning, "f"), Card(Category.Security, Severity.Warning), Card(Category.Waste, Severity.Watch),
            };
            int chips = Enum.GetValues(typeof(Category)).Cast<Category>().Select(c => ProblemCounts.Chip(cards, c))
                .Where(x => x.Level is Severity.Critical or Severity.Warning).Sum(x => x.Count);
            Assert.Equal(ProblemCounts.Split(cards).Services, chips);
            Assert.Equal((Severity.Critical, 4), ProblemCounts.Chip(cards, Category.Transport));
            Assert.Equal((Severity.Watch, 1), ProblemCounts.Chip(cards, Category.Waste));
            Assert.Equal((Severity.Ok, 0), ProblemCounts.Chip(cards, Category.Water));
        }

        [Fact]
        public void CityCardsAreNotInAServiceChip()
        {
            Advice city = new() { Id = "x", Category = Category.Energy, Severity = Severity.Critical, AnyCategory = true };
            Assert.Equal((Severity.Ok, 0), ProblemCounts.Chip(new[] { city }, Category.Energy));
        }
        // ---------- T2: only the lowest part is "the weakest part" ----------

        [Fact]
        public void OnlyTheLowestPartIsCalledTheWeakest()
        {
            // The playtest plan: Retail Nearby 73 and Environment 58 both said "the weakest part".
            CoachInputs basis = Inputs(40f, 0f, 0f);
            PulseSnapshot pulse = new() { Indicators = new[] { new PulseIndicator { Variable = 14, Parts = new[] { new PulsePart("rby", 73f), new PulsePart("environ", 58f) } } } };
            CoachInputs input = new(null, basis.Economy, pulse, basis.Report);
            MilestoneGoalView goal = new() { LabelKey = "ms_qol70", Target = 70f, AtMost = false, Met = false, Value = 60f, Unit = "" };

            IReadOnlyList<CoachAction> actions = GoalCoach.Actions(goal, input);

            Assert.Equal(CoachKeys.EffectPartScore, actions.Single(a => a.Do.Key == CoachKeys.DoShops).Effect.Key);
            Assert.Equal(CoachKeys.EffectPart, actions.Single(a => a.Do.Key == CoachKeys.DoNature).Effect.Key);
        }
        // ---------- T3: transit modes follow the game's TransitTool.Transit ----------

        [Fact]
        public void TransitModesHaveTheGameNumbers()
        {
            Assert.Equal(0, (int)TransitMode.Bus);
            Assert.Equal(1, (int)TransitMode.Train);
            Assert.Equal(2, (int)TransitMode.Tram);
        }
    }
}
