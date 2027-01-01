using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Nature;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Pipeline;
using CityAdvisor.src.Core.Rules;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Core.Yearly;
using CityAdvisor.src.Core.Zoning;
using CityAdvisor.src.Game;
using Xunit;

namespace CityAdvisor.Tests
{
    // 2.7.0: the faults of the audit of 2.6.0 (31 December 2026). CA-2 is in the panel, which has no tests.
    [Collection("Perf")]
    public class V270AuditTests
    {
        // ---- CA-1: a zone read in work is not started again

        private sealed class Source : IZoneMapSource
        {
            public int VegetationSweeps { get; set; } = 1;
            public bool WarmingUp => false;
            public IReadOnlyList<ZoneLotInfo> Lots { get; set; } = Array.Empty<ZoneLotInfo>();
            public IReadOnlyList<ZoneStreetInfo> Streets { get; } = Array.Empty<ZoneStreetInfo>();
            public IReadOnlyList<ZoneHome> Homes { get; } = Array.Empty<ZoneHome>();
            public ClassLand LandRule(TaxClass c) => new ClassLand(40, 0, 9);
            public ZoneCause? EmptyCause(int lot, TaxClass c) => null;
            public float LandAt(ZonePoint p) => 60f;
            public float AirAt(ZonePoint p) => 95f;
            public float QuietAt(ZonePoint p) => 90f;
            public float SecurityAt(ZonePoint p) => 90f;
            public float NatureAt(ZonePoint p) => 60f;
            public bool UnderWater(ZonePoint p) => false;
            public bool InPark(ZonePoint p) => false;
        }

        [Fact]
        public void AZoneReadInWorkEndsAlthoughAScanComesAtEachStep()
        {
            ZoneLotInfo lot = new() { Polygon = new[] { new ZonePoint(0, 0), new ZonePoint(20, 0), new ZonePoint(20, 20) }, Land = 50 };
            var source = new Source { Lots = Enumerable.Repeat(lot, 60_000).ToList(), VegetationSweeps = 0 };
            var reader = new ZoneMapReader();
            reader.Start(source, TaxClass.LowIncome);
            reader.Step();
            Assert.False(reader.InWork(TaxClass.LowIncome));   // It waits for the game: a new scan can start it again

            source.VegetationSweeps = 1;
            int steps = 0, scans = 0;
            while (!reader.Step())
            {
                Assert.True(reader.InWork(TaxClass.LowIncome));
                Assert.False(reader.InWork(TaxClass.MiddleIncome));   // Another class starts at once
                if (!reader.InWork(TaxClass.LowIncome))
                {
                    reader.Start(source, TaxClass.LowIncome);   // As the host does after a scan
                }
                scans++;
                Assert.True(++steps < 1_000_000);
            }
            Assert.True(scans > 0);
            Assert.NotNull(reader.Answer);
            Assert.False(reader.InWork(TaxClass.LowIncome));
        }

        // ---- CA-3: the health plan of a star has its numbers

        [Fact]
        public void TheHealthPlanHasNoOpenArgumentInAnyLanguage()
        {
            var homes = Enumerable.Range(1, 5).Select(i => new HomeHealthInput
            {
                LotIndex = i, Residents = 100, HealthTarget = 10f, HasHospital = true, HospitalQuality = 20f, CommuteHospital = 90f, ParksNature = 5f, AirQuality = 90f, Quietness = 90f,
            }).ToList();
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], new CityState { Population = 50000, Homes = homes });
            HealthOutlook health = report.Health;
            Assert.NotEmpty(health.Causes);
            var goal = new MilestoneGoalView { LabelKey = "ms_health50", Value = 40f, Target = 50f };
            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(goal, new CoachInputs(null, null, null, report))
                .Where(s => s.Key.StartsWith(CoachKeys.HealthCause, StringComparison.Ordinal)).ToList();
            Assert.NotEmpty(steps);
            foreach (string path in Directory.GetFiles(LocFiles.Folder(), "*.json"))
            {
                Dictionary<string, string> texts = LocFiles.Load(Path.GetFileName(path));
                foreach (CoachStep step in steps)
                {
                    var part = Assert.IsType<CityAdvisor.src.Core.Advising.TextRef>(step.Args[0]);
                    string text = string.Format(texts[step.Key], string.Format(texts[part.Key], part.Args));
                    Assert.DoesNotContain("{", text);
                    Assert.Contains(health.Causes[0].Points.ToString(), string.Join(" ", steps.Select(s => string.Format(texts[((CityAdvisor.src.Core.Advising.TextRef)s.Args[0]).Key], ((CityAdvisor.src.Core.Advising.TextRef)s.Args[0]).Args))));
                }
            }
        }

        // ---- CA-4: a slow line names the corridor card only when it is there

        private static readonly RoadSnapshot[] Roads =
        {
            new() { Index = 1, LengthMeters = 3000f, CarLanes = 2 },
            new() { Index = 2, LengthMeters = 3000f, CarLanes = 2, HasBusLane = true },
        };

        private static TransitAdviceResult Slow(LineTimeLoss loss, float speed) => TransitAdvisor.Evaluate(new TransitAdviceInput
        {
            Roads = Roads, CongestionPasses = 20,
            Lines = new[] { SlowLine(loss, speed) },
        });

        private static TransitLine SlowLine(LineTimeLoss loss, float speed) => FrozenTrafficTests.Line(loss, speed);

        [Theory]
        [InlineData(true)]    // the jam is on a street without a bus lane: the corridor helps
        [InlineData(false)]   // the jam is on a street that has one; the other loses little: no corridor
        public void TheSlowCardNamesTheCorridorOnlyWithTheCorridorCard(bool bareJam)
        {
            LineTimeLoss loss = LineTimeLosses.Of(new[] { new RouteEdge(1, 3000.0, 10.0, bareJam ? 0.3 : 0.95, 0, 0), new RouteEdge(2, 3000.0, 10.0, bareJam ? 1.0 : 0.2, 0, 0) });
            TransitAdviceResult r = Slow(loss, 0.3f);
            var slow = r.Cards.Single(c => c.Id.EndsWith("|slow", StringComparison.Ordinal));
            bool corridor = r.Cards.Any(c => c.Id == TransitAdvisor.CorridorCardId);
            Assert.Equal(bareJam, corridor);
            Assert.Equal(corridor ? BusAdviceKeys.SlowFix : BusAdviceKeys.SlowFixMarked, slow.FixKey);
        }

        [Fact]
        public void ASlowLineWithNoRouteOnlyAdvisesToMoveIt()
        {
            var slow = Slow(null, 0.3f).Cards.Single(c => c.Id.EndsWith("|slow", StringComparison.Ordinal));
            Assert.Equal(BusAdviceKeys.SlowFixMove, slow.FixKey);
        }

        // ---- CA-5: a line that changed its stops is not a new line

        private static WatchInput Lines(int month, params (string Key, bool Closing, (int, int)[] Stops)[] lines) => new()
        {
            Month = month, Buildings = Array.Empty<WatchedBuilding>(), Lines = new (int, int)[0],
            Ferries = lines.Select(l => (l.Key, 1, (string)null, TransitMode.CableCar)).ToList(),
            FerryPlaces = lines.Select(l => new WatchedLine(l.Key, TransitMode.CableCar, l.Closing, l.Stops)).ToList(),
        };

        private static readonly (int, int)[] Three = { (0, 0), (500, 0), (1000, 0) };
        private static readonly (int, int)[] Two = { (0, 0), (500, 0) };

        [Theory]
        [InlineData(false)]
        [InlineData(true)]   // the old one stays in the list while its cabins finish
        public void ALineWithAnEndStationRemovedIsNotNews(bool oldStays)
        {
            var watch = new EventWatch();
            watch.Look(Lines(5, ("m:1", false, Three)));
            watch.Look(oldStays ? Lines(6, ("m:1", true, Three), ("m:2", false, Two)) : Lines(6, ("m:2", false, Two)));
            Assert.Empty(watch.Events);
        }

        [Fact]
        public void ANewLineIsStillNews()
        {
            var watch = new EventWatch();
            watch.Look(Lines(5, ("m:1", false, Three)));
            watch.Look(Lines(6, ("m:1", false, Three), ("m:2", false, Two)));                         // the old one is there
            Assert.Single(watch.Events);
            watch.Look(Lines(7, ("m:2", false, Two), ("m:3", false, new[] { (1000, 0), (2000, 0) })));   // one stop in common only
            Assert.Equal(2, watch.Events.Count);
        }

        // ---- CA-6: the fingerprint sees what moves the gap, without the search

        [Fact]
        public void TheFingerprintChangesWithTheParksAndTheHomesOfTheGap()
        {
            static ulong Of(int cells, float nature) => ScanFingerprint.Of(new AnalysisInput
            {
                City = new CityState
                {
                    GameParks = new[] { new ParkFacts { GameIndex = 0, Cells = cells, X = 10, Z = 10 } },
                    Homes = new[] { new HomeHealthInput { LotIndex = 1, Residents = 300, X = 900, ParksNature = nature } },
                },
            });
            Assert.Equal(Of(20, 40f), Of(20, 40f));
            Assert.NotEqual(Of(20, 40f), Of(21, 40f));        // under 25 cells: not in the list, but the gap counts it
            Assert.NotEqual(Of(20, 49.9f), Of(20, 50.1f));    // both round to 50; the limit is 50
        }

        [Fact]
        public void TheParkListAloneIsTheListOfTheSummary()
        {
            var parks = Enumerable.Range(0, 6).Select(i => new ParkFacts { GameIndex = i, Cells = 20 + (i * 5), X = i * 100, Visits = i, VisitsWanted = 5, GameScore = i }).ToList();
            Assert.Equal(ParkListModel.Signature(ParkSummary.Of(parks, Array.Empty<HomeHealthInput>()).Parks), ParkListModel.Signature(ParkSummary.ListOf(parks)));
            Assert.Empty(ParkSummary.ListOf(null));
        }

        // ---- CA-8: a home in the middle that changes its colour

        [Fact]
        public void TheDotKeyChangesWithTheColourOfAnyHome()
        {
            Assert.Equal(DotKey.Of(new[] { (1, 2), (2, 1), (3, 1) }), DotKey.Of(new[] { (1, 2), (2, 1), (3, 1) }));
            Assert.NotEqual(DotKey.Of(new[] { (1, 2), (2, 1), (3, 1) }), DotKey.Of(new[] { (1, 2), (2, 2), (3, 1) }));
        }
    }
}
