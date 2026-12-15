using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>SPEC v8.1: bus depots are judged by their buses, and nature comes from the homes.</summary>
    public class V81Tests
    {
        private static BuildingSnapshot Depot(int inUse, int size, int lot = 1, bool open = true)
        {
            return new BuildingSnapshot
            {
                LotIndex = lot, Category = Category.Transport, IsBuilt = true, IsOpen = open,
                IsFleet = true, FleetInUse = inUse, FleetSize = size,
            };
        }

        private static CityState Fleet(int needed, int buses) => new CityState { LinesBusesNeeded = needed, DepotBuses = buses };

        // ---------- Fleet usage ----------

        [Theory]
        [InlineData(8, 8, 1f)]
        [InlineData(4, 8, 0.5f)]
        [InlineData(0, 8, 0f)]
        [InlineData(0, 0, 0f)]   // No buses: 0, never a division by zero
        public void DepotUsageIsBusesInUseDividedByBuses(int inUse, int size, float expected)
        {
            Assert.Equal(expected, UsageCalculator.For(Depot(inUse, size), TestData.Calm()), 3);
        }

        [Fact]
        public void TransportCardUsesTheBusesOfTheOpenDepots()
        {
            var report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(
                new[] { Depot(6, 8, 1), Depot(2, 4, 2), Depot(3, 3, 3, open: false) }, Fleet(10, 12));
            CategorySummary transport = report.Categories[(int)Category.Transport];
            Assert.Equal(8, transport.FleetInUse);
            Assert.Equal(12, transport.FleetSize);
            Assert.Equal(10, transport.FleetNeeded);
            Assert.Equal(8f / 12f, transport.Usage, 3);
        }

        // ---------- Rules skip depots ----------

        [Fact]
        public void NoWorkersRuleSkipsADepot()
        {
            var depot = new BuildingSnapshot { Category = Category.Transport, IsBuilt = true, IsOpen = true, IsFleet = true, Jobs = 7f, Workers = 0f };
            Assert.Null(new NoWorkersRule().Evaluate(depot, TestData.Calm()));
            Assert.Null(new FewWorkersRule().Evaluate(depot, TestData.Calm()));
        }

        [Fact]
        public void ADepotWithAllBusesInUseIsFullAsInformationOnly()
        {
            // v8.2: all buses out is "no free buses" (information), not a problem and not "works well".
            Diagnosis d = DiagnosisEngine.Default.Diagnose(Depot(8, 8), TestData.Calm());
            Assert.Equal(ProblemId.DepotFull, d.Problem);
            Assert.Equal(Severity.Info, d.Severity);
        }

        [Fact]
        public void ADepotWithFreeBusesIsOk()
        {
            Diagnosis d = DiagnosisEngine.Default.Diagnose(Depot(1, 7), TestData.Calm());
            Assert.Equal(ProblemId.None, d.Problem);
        }

        [Fact]
        public void ADepotIsNeverOverCapacityOrMissingWorkers()
        {
            var depot = new BuildingSnapshot
            {
                Category = Category.Transport, IsBuilt = true, IsOpen = true, IsFleet = true,
                FleetInUse = 8, FleetSize = 8, Users = 50f, Capacity = 10f, Jobs = 7f,
            };
            Diagnosis d = DiagnosisEngine.Default.Diagnose(depot, TestData.Calm());
            Assert.True(d.Severity is Severity.Ok or Severity.Info);
        }

        [Fact]
        public void ADepotHasNoStaffInTheHeaderTotals()
        {
            var depot = new BuildingReport(new BuildingSnapshot
            {
                Category = Category.Transport, IsBuilt = true, IsOpen = true, IsFleet = true, Jobs = 7f, MonthlyCost = 40f,
            }, 1, Diagnosis.Ok, 1f);
            ViewTotals totals = ViewTotals.Of(new[] { depot });
            Assert.Equal(0f, totals.Jobs);
            Assert.Equal(0f, totals.Workers);
            Assert.Equal(0f, totals.Vacancies);
            Assert.Equal(40f, totals.Cost);
        }

        [Fact]
        public void ADepotHasNoUsageHistory()
        {
            Assert.False(UsageHistory.IsEligible(new BuildingSnapshot
            {
                Category = Category.Transport, IsBuilt = true, IsOpen = true, IsFleet = true, Capacity = 10f,
            }));
        }

        // ---------- Depot not used ----------

        [Fact]
        public void ADepotIsNotUsedOnlyAfterTwoScans()
        {
            var tracker = new FleetIdleTracker();
            BuildingSnapshot first = Depot(0, 5);
            tracker.Fill(new[] { first });
            Assert.Equal(ProblemId.None, DiagnosisEngine.Default.Diagnose(first, TestData.Calm()).Problem);

            BuildingSnapshot second = Depot(0, 5);
            tracker.Fill(new[] { second });
            Diagnosis d = DiagnosisEngine.Default.Diagnose(second, TestData.Calm());
            Assert.Equal(ProblemId.DepotUnused, d.Problem);
            Assert.Equal(Severity.Info, d.Severity);
        }

        [Fact]
        public void ABusInUseOrAnEmptyDepotStartsTheCountAgain()
        {
            var tracker = new FleetIdleTracker();
            tracker.Fill(new[] { Depot(0, 5) });
            BuildingSnapshot busy = Depot(1, 5);
            tracker.Fill(new[] { busy });
            Assert.Equal(0, busy.IdleScans);

            BuildingSnapshot again = Depot(0, 5);
            tracker.Fill(new[] { again });
            Assert.Equal(1, again.IdleScans);

            BuildingSnapshot empty = Depot(0, 0);
            tracker.Fill(new[] { empty });
            tracker.Fill(new[] { empty });
            Assert.Equal(0, empty.IdleScans);
        }

        // ---------- Bus fleet load ----------

        [Theory]
        [InlineData(105, 100, false)]   // 1.05: at the edge, not short
        [InlineData(106, 100, true)]
        [InlineData(100, 100, false)]
        [InlineData(3, 0, true)]        // Lines and no depot: max(buses, 1)
        [InlineData(0, 0, false)]
        public void BusFleetShortAboveTheEdge(int needed, int buses, bool shortOfBuses)
        {
            ProblemGroup group = ProblemGrouper.FleetGroup(new List<BuildingReport>(), Fleet(needed, buses));
            Assert.Equal(shortOfBuses, group?.Problem == ProblemId.BusFleetShort);
            if (shortOfBuses)
            {
                Assert.Equal(ProblemId.BusFleetShort, group.Problem);
                Assert.Equal(Severity.Critical, group.Severity);
                Assert.Equal(Category.Transport, group.Category);
            }
        }

        [Fact]
        public void BusFleetLoadFollowsTheGame()
        {
            Assert.Equal(1.2f, Fleet(12, 10).BusFleetLoad, 3);
            Assert.Equal(5f, Fleet(5, 0).BusFleetLoad, 3);
        }

        [Fact]
        public void TheTransportAlertComesOnlyFromTheFleetLoad()
        {
            var depots = new[] { Depot(8, 8, 1), Depot(0, 0, 2) };
            CityReport fine = new CityAnalyzer(DiagnosisEngine.Default).Analyze(depots, Fleet(6, 8));
            Assert.DoesNotContain(fine.Problems, p => p.Category == Category.Transport);
            Assert.Equal(0, fine.Categories[(int)Category.Transport].Critical);

            CityReport shortOfBuses = new CityAnalyzer(DiagnosisEngine.Default).Analyze(depots, Fleet(20, 8));
            ProblemGroup group = Assert.Single(shortOfBuses.Problems, p => p.Category == Category.Transport);
            Assert.Equal(ProblemId.BusFleetShort, group.Problem);
            Assert.Equal(1, shortOfBuses.Categories[(int)Category.Transport].Critical);
        }

        [Fact]
        public void BusFleetShortTextsHaveTheNumbers()
        {
            var texts = new ProblemTexts(new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json"))));
            ProblemGroup group = ProblemGrouper.FleetGroup(new List<BuildingReport>(), Fleet(12, 10));
            Assert.Equal("Bus lines need more buses than the depots have", texts.Title(group));
            Assert.Equal("Lines need 12 buses; the depots have 10 (120 %).", texts.Cause(group));
            Assert.Equal("Build another bus depot or shorten the lines.", texts.Fix(group));
        }

        // ---------- Nature ----------

        private static NatureLot Home(float residents, float nature, int lot = 0) => new(lot, residents, nature, 0f, 0f, 0f);

        [Fact]
        public void NatureAverageIsWeightedByResidents()
        {
            NatureSummary s = NatureSummary.Of(new[] { Home(30f, 20f, 1), Home(10f, 60f, 2) });
            Assert.Equal(30f, s.Average, 3);           // (30 x 20 + 10 x 60) / 40
            Assert.Equal(75f, s.ShareBelowGood, 3);    // 30 of 40 residents below 50
            Assert.Equal(40f, s.Residents);
            Assert.Equal(2, s.Homes);
        }

        [Fact]
        public void NatureLeavesOutEmptyLotsAndClampsValues()
        {
            NatureSummary s = NatureSummary.Of(new[] { Home(0f, 0f, 1), Home(10f, 150f, 2), Home(10f, float.NaN, 3) });
            Assert.Equal(2, s.Homes);
            Assert.Equal(50f, s.Average, 3);
            Assert.False(NatureSummary.Of(new NatureLot[0]).HasHomes);
        }

        [Theory]
        [InlineData(34.9f, NatureBand.Low)]
        [InlineData(35f, NatureBand.Fair)]
        [InlineData(49.9f, NatureBand.Fair)]
        [InlineData(50f, NatureBand.Good)]
        public void NatureBandEdges(float nature, NatureBand band)
        {
            Assert.Equal(band, NatureSummary.BandOf(nature));
        }

        [Fact]
        public void LowNatureLotsAreBelow35AndCapped()
        {
            var lots = Enumerable.Range(0, Thresholds.MaxNatureMarkers + 10).Select(i => Home(1f, 10f, i))
                .Concat(new[] { Home(1f, 35f, 99999), Home(1f, 34.99f, 99998) });
            NatureSummary s = NatureSummary.Of(lots);
            Assert.Equal(Thresholds.MaxNatureMarkers, s.LowLots.Count);
            Assert.Equal(Thresholds.MaxNatureMarkers + 11, s.LowCount);
            Assert.DoesNotContain(s.LowLots, l => l.Nature >= 35f);
        }

        [Fact]
        public void ShareBelow50CountsExactly50AsGood()
        {
            NatureSummary s = NatureSummary.Of(new[] { Home(10f, 50f), Home(10f, 49.99f) });
            Assert.Equal(50f, s.ShareBelowGood, 3);
        }

        [Theory]
        [InlineData(34f, Severity.Warning)]
        [InlineData(35f, Severity.Info)]
        [InlineData(49f, Severity.Info)]
        public void LowNatureAdviceWarnsOnlyBelow35(float nature, Severity severity)
        {
            Advice a = ServicesAdvisor.NatureAdvice(NatureSummary.Of(new[] { Home(10f, nature) }));
            Assert.NotNull(a);
            Assert.Equal(severity, a.Severity);
            Assert.Equal(Category.Nature, a.Category);
            Assert.Null(a.Group);
        }

        [Fact]
        public void NoNatureAdviceFrom50OrWithoutHomes()
        {
            Assert.Null(ServicesAdvisor.NatureAdvice(NatureSummary.Of(new[] { Home(10f, 50f) })));
            Assert.Null(ServicesAdvisor.NatureAdvice(NatureSummary.Empty));
        }

        [Fact]
        public void TheReportCarriesTheNatureOfTheCity()
        {
            var city = new CityState { Nature = NatureSummary.Of(new[] { Home(10f, 20f) }) };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], city);
            Assert.Equal(20f, report.Nature.Average, 3);
            Assert.Equal(0, report.Categories[(int)Category.Nature].Count);
        }

        [Fact]
        public void TheNatureCategoryHasItsName()
        {
            Assert.Equal("cityadvisor.category.nature", ProblemKeys.CategoryName(Category.Nature));
            Assert.Equal("Naturaleza", LocFiles.Load("Spanish.json")["cityadvisor.category.nature"]);
        }
    }
}
