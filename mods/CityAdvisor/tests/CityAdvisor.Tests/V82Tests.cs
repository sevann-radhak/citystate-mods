using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Rules;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>SPEC v8.2: city-wide network alerts on the cards, transit lines and the nature layer.</summary>
    public class V82Tests
    {
        private static CityReport Analyze(CityState city, params BuildingSnapshot[] buildings) =>
            new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, city);

        // ---------- Part A: a network near its limit counts on its card ----------

        [Fact]
        public void WaterNetworkAt97PercentIsAWarningOnTheWaterCard()
        {
            CityReport report = Analyze(new CityState { WaterLoad = 0.93f },
                TestData.Open(Category.Water), TestData.Open(Category.Water), TestData.Open(Category.Water));

            CategorySummary water = report.Categories[(int)Category.Water];
            Assert.Equal(0, water.Critical);
            Assert.Equal(1, water.Warning);   // One network problem: the chip shows 1 in amber, not "OK"
            Assert.All(report.Buildings, b => Assert.Equal(ProblemId.None, b.Diagnosis.Problem));
        }

        [Fact]
        public void AnOverloadedNetworkIsCriticalOnItsCard()
        {
            CityReport report = Analyze(new CityState { PowerLoad = 1.2f }, TestData.Open(Category.Energy));
            CategorySummary energy = report.Categories[(int)Category.Energy];
            Assert.Equal(1, energy.Critical);
            Assert.Equal(0, energy.Warning);
        }

        [Fact]
        public void ANetworkBelowItsLimitKeepsTheCardOk()
        {
            CityReport report = Analyze(new CityState { WaterLoad = 0.74f }, TestData.Open(Category.Water));
            CategorySummary water = report.Categories[(int)Category.Water];
            Assert.Equal(0, water.Critical + water.Warning);
        }

        [Fact]
        public void TheNetworkCountsOnlyOnItsOwnCard()
        {
            CityReport report = Analyze(new CityState { WaterLoad = 0.93f },
                TestData.Open(Category.Water), TestData.Open(Category.Energy), TestData.Open(Category.Waste));
            Assert.Equal(0, report.Categories[(int)Category.Energy].Warning);
            Assert.Equal(0, report.Categories[(int)Category.Waste].Warning);
            Assert.Equal(1, report.Categories[(int)Category.Water].Warning);
        }

        [Fact]
        public void TransportStillCountsTheBusShortageOnce()
        {
            var depot = new BuildingSnapshot { Category = Category.Transport, IsBuilt = true, IsOpen = true, IsFleet = true, FleetInUse = 8, FleetSize = 8 };
            CityReport report = Analyze(new CityState { LinesBusesNeeded = 20, DepotBuses = 8 }, depot);
            Assert.Equal(1, report.Categories[(int)Category.Transport].Critical);
        }

        // ---------- Transit lines ----------

        private static TransitLine Line(int id, int users, int assigned, int optimal, int number = 1) => new()
        {
            Id = id,
            Number = number,
            Points = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(100f, 0f, 0f) },
            Stats = new TransitLineStats { LineId = id, Users = users, Assigned = assigned, Optimal = optimal, Stops = 4 },
        };

        [Fact]
        public void ALineWithFewerBusesThanOptimalIsAWarningWithTheMissingCount()
        {
            var rules = new TransitRules();
            Advice a = rules.Evaluate(new[] { Line(7, users: 30, assigned: 2, optimal: 5, number: 3) }).Single();
            Assert.Equal(Severity.Warning, a.Severity);
            Assert.Equal(TransitRules.ShortTitle, a.TitleKey);
            Assert.Equal(3, a.Args[0]);   // Line number
            Assert.Equal(3, a.Args[1]);   // 5 - 2 buses missing
            Assert.Equal(Category.Transport, a.Category);
            Assert.True(a.IsProblem);
        }

        [Fact]
        public void ALineWithEnoughBusesGivesNoAdvice()
        {
            Assert.Empty(new TransitRules().Evaluate(new[] { Line(1, users: 10, assigned: 4, optimal: 4) }));
            Assert.Empty(new TransitRules().Evaluate(new[] { Line(1, users: 10, assigned: 6, optimal: 4) }));
        }

        [Fact]
        public void NoRidersIsInformationOnlyAfterTwoScans()
        {
            var rules = new TransitRules();
            TransitLine empty = Line(1, users: 0, assigned: 2, optimal: 2);
            Assert.Empty(rules.Evaluate(new[] { empty }));
            Advice a = rules.Evaluate(new[] { empty }).Single();
            Assert.Equal(Severity.Info, a.Severity);
            Assert.Equal(TransitRules.NoRidersTitle, a.TitleKey);
            Assert.False(a.IsProblem);
        }

        [Fact]
        public void RidersStartTheNoRiderCountAgain()
        {
            var rules = new TransitRules();
            _ = rules.Evaluate(new[] { Line(1, 0, 2, 2) });
            _ = rules.Evaluate(new[] { Line(1, 5, 2, 2) });
            Assert.Empty(rules.Evaluate(new[] { Line(1, 0, 2, 2) }));
        }

        [Fact]
        public void ALineWithoutNumbersGivesNoAdvice()
        {
            var line = new TransitLine { Id = 1, Number = 1, Stats = null };
            var rules = new TransitRules();
            Assert.Empty(rules.Evaluate(new[] { line }));
            Assert.Empty(rules.Evaluate(new[] { line }));
        }

        [Fact]
        public void StatsMatchByLineIdWhenTheCountsAreEqual()
        {
            var stats = new List<TransitLineStats>
            {
                new() { LineId = 9, Users = 90 },
                new() { LineId = 4, Users = 40 },
            };
            IReadOnlyDictionary<int, TransitLineStats> map = TransitLineStats.Match(new[] { 4, 9 }, stats);
            Assert.Equal(40, map[4].Users);
            Assert.Equal(90, map[9].Users);
        }

        [Fact]
        public void StatsUseTheListOrderWhenTheyHaveNoLineId()
        {
            var stats = new List<TransitLineStats> { new() { Users = 1 }, new() { Users = 2 } };
            IReadOnlyDictionary<int, TransitLineStats> map = TransitLineStats.Match(new[] { 10, 20 }, stats);
            Assert.Equal(1, map[10].Users);
            Assert.Equal(2, map[20].Users);
        }

        [Fact]
        public void MismatchedListCountsGiveNoStatsAndNoCrash()
        {
            var stats = new List<TransitLineStats> { new() { LineId = 4, Users = 40 } };
            Assert.Empty(TransitLineStats.Match(new[] { 4, 9 }, stats));
            Assert.Empty(TransitLineStats.Match(new[] { 4 }, new List<TransitLineStats>()));
            Assert.Empty(TransitLineStats.Match(null, stats));
            Assert.Empty(TransitLineStats.Match(new[] { 4 }, null));
        }

        [Fact]
        public void LayerSettingsOfANewModeAreAllOn()
        {
            var all = new List<TransitLayerSettings>();
            TransitLayerSettings bus = TransitLayerSettings.For(all, TransitMode.Bus);
            Assert.True(bus.showLines && bus.showStops && bus.showVehicles);
            Assert.Same(bus, TransitLayerSettings.For(all, TransitMode.Bus));
            Assert.Single(all);
        }

        [Fact]
        public void TheVehicleCheckPassesForBusesOnTheirRoute()
        {
            TransitLine line = Line(1, 1, 1, 1);
            var buses = new[]
            {
                new TransitVehicle(1, 1, new MapPoint(50f, 0f, 3f), true),
                new TransitVehicle(2, 1, new MapPoint(20f, 0f, -4f), true),
                new TransitVehicle(3, 1, new MapPoint(500f, 0f, 500f), false),   // Driving to its depot: not checked
            };
            float? median = VehicleCheck.MedianDistance(buses, new[] { line });
            Assert.Equal(3.5f, median.Value, 2);
            Assert.True(VehicleCheck.Passes(median));
        }

        [Fact]
        public void TheVehicleCheckFailsForPlacesFarFromTheRoutes()
        {
            var buses = new[] { new TransitVehicle(1, 1, new MapPoint(50f, 0f, 300f), true) };
            Assert.False(VehicleCheck.Passes(VehicleCheck.MedianDistance(buses, new[] { Line(1, 1, 1, 1) })));
        }

        [Fact]
        public void TheVehicleCheckWaitsWithoutBusesOnRoute()
        {
            Assert.Null(VehicleCheck.Passes(VehicleCheck.MedianDistance(new TransitVehicle[0], new[] { Line(1, 1, 1, 1) })));
        }

        // ---------- Nature layer ----------

        [Fact]
        public void SourcesUnderTheCapAreKeptAsTheyAre()
        {
            var sources = new[] { new NatureSource(1f, 0f, 1f, 1f), new NatureSource(2f, 0f, 2f, 0.5f) };
            Assert.Same(sources, NatureLayer.Merge(sources, cap: 5));
        }

        [Fact]
        public void SourcesOverTheCapMergeIntoCellsWithSummedWeight()
        {
            var sources = new List<NatureSource>
            {
                new(1f, 0f, 1f, 1f), new(5f, 0f, 5f, 2f), new(19f, 0f, 19f, 0.5f),   // Cell (0, 0)
                new(25f, 0f, 1f, 4f),                                                 // Cell (1, 0)
            };
            IReadOnlyList<NatureSource> merged = NatureLayer.Merge(sources, cap: 3, cell: 20f);
            Assert.Equal(2, merged.Count);
            NatureSource first = merged.Single(s => s.X < 20f);
            Assert.Equal(3.5f, first.Weight, 3);
            Assert.Equal(25f / 3f, first.X, 3);
            Assert.Equal(4f, merged.Single(s => s.X >= 20f).Weight, 3);
            Assert.Equal(7.5f, merged.Sum(s => s.Weight), 3);   // No weight is lost
        }

        [Fact]
        public void MergedCellsAreCappedToTheHeaviest()
        {
            var sources = Enumerable.Range(0, 10).Select(i => new NatureSource(i * 100f, 0f, 0f, i)).ToList();
            IReadOnlyList<NatureSource> merged = NatureLayer.Merge(sources, cap: 3, cell: 20f);
            Assert.Equal(new[] { 9f, 8f, 7f }, merged.Select(s => s.Weight).ToArray());
        }

        [Theory]
        [InlineData(0f, NatureBand.Low)]
        [InlineData(34.9f, NatureBand.Low)]
        [InlineData(35f, NatureBand.Fair)]   // 35 is gold, not red
        [InlineData(49.9f, NatureBand.Fair)]
        public void HomesBelow50AreMarkedRedBelow35(float nature, NatureBand expected)
        {
            Assert.Equal(expected, NatureLayer.MarkOf(new NatureLot(1, 10f, nature, 0f, 0f, 0f)));
        }

        [Theory]
        [InlineData(50f)]
        [InlineData(80f)]
        public void HomesFrom50AreNotMarked(float nature)
        {
            Assert.Null(NatureLayer.MarkOf(new NatureLot(1, 10f, nature, 0f, 0f, 0f)));
        }

        [Fact]
        public void EmptyHomesAreNotMarkedAndTheListIsCapped()
        {
            Assert.Null(NatureLayer.MarkOf(new NatureLot(1, 0f, 10f, 0f, 0f, 0f)));
            var lots = Enumerable.Range(0, 30).Select(i => new NatureLot(i, 5f, i, 0f, 0f, 0f)).ToList();
            var marked = NatureLayer.Homes(lots, cap: 10);
            Assert.Equal(10, marked.Count);
            Assert.Equal(0f, marked[0].Lot.Nature);   // Lowest first
            Assert.Equal(lots.Count(l => l.Nature < 50f), NatureSummary.Of(lots).Marked.Count);
        }

        // ---------- Texts ----------

        [Fact]
        public void TransitAndLayerTextsAreInEveryLanguage()
        {
            string[] keys = TransitRules.Keys.Concat(new[]
            {
                TextKeys.LegendTitle, TextKeys.LegendLine, TextKeys.LegendNumbers, TextKeys.LegendNoStats,
                TextKeys.ConfigMapLayers, TextKeys.LayerLines, TextKeys.LayerStops, TextKeys.LayerFleetShow,
                TextKeys.LayerVehiclesOff, TextKeys.LayerNatureSources, TextKeys.LayerLowNature,
                TextKeys.CardNatureHelp, TextKeys.NatureTooltip, ProblemKeys.Status(ProblemId.DepotFull),
            }).ToArray();
            foreach (string file in LocFiles.AllFiles())
            {
                var texts = LocFiles.Load(file);
                Assert.All(keys, k => Assert.True(texts.ContainsKey(k) && texts[k].Trim().Length > 0, file + " lacks " + k));
            }
        }

        [Fact]
        public void EnglishTransitTextsReadWell()
        {
            var text = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            Assert.Equal("Line 3 needs 2 more buses", text.Get(TransitRules.ShortTitle, 3, 2, 1, 3));
            Assert.Equal("Nature 28/100", text.Get(TextKeys.NatureTooltip, 28));
            Assert.Equal("No free buses", text.Get(ProblemKeys.Status(ProblemId.DepotFull)));
        }
    }
}
