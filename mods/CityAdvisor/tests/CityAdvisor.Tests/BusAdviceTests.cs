using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Bus line advice, phase A (1.2.1): jammed streets, line health, coverage, stop distance.</summary>
    public class BusAdviceTests
    {
        // ---------- helpers ----------

        private static RoadSnapshot Road(int index, float flow, float length = 100f, float x = 0f, float volume = 0f, bool oneWay = false, int lanes = 2)
        {
            MapPoint start = new(x - (length / 2f), 0f, 0f);
            MapPoint end = new(x + (length / 2f), 0f, 0f);
            return new RoadSnapshot
            {
                Index = index, Start = start, Mid = new MapPoint(x, 0f, 0f), End = end, LengthMeters = length,
                Flow = flow, Volume = volume, OneWay = oneWay, CarLanes = lanes,
            };
        }

        /// <summary>A straight line along the x axis (z = 0) from 0 to length, with stops at the given x values.</summary>
        private static TransitLine Line(int id, int number, float length, float[] stopX, TransitLineStats stats = null)
        {
            List<MapPoint> points = new();
            for (float x = 0f; x <= length; x += 50f) points.Add(new MapPoint(x, 0f, 0f));
            if (points[points.Count - 1].X < length) points.Add(new MapPoint(length, 0f, 0f));
            return new TransitLine
            {
                Id = id, Number = number, Points = points,
                Stops = stopX.Select(x => new MapPoint(x, 0f, 0f)).ToList(),
                Stats = stats ?? new TransitLineStats { LineId = id, Users = 100, Assigned = 4, Optimal = 4, Stops = stopX.Length, LengthMeters = length, Speed = 1f },
            };
        }

        private static TransitAdviceInput Input(IReadOnlyList<RoadSnapshot> roads = null, IReadOnlyList<TransitLine> lines = null,
            IReadOnlyList<LotPoint> lots = null, int passes = 100, TransitAdviceState state = null) => new()
        {
            Roads = roads ?? new List<RoadSnapshot>(), Lines = lines ?? new List<TransitLine>(), Lots = lots ?? new List<LotPoint>(),
            CongestionPasses = passes, State = state,
        };

        /// <summary>Runs scans until the lines are settled and returns the last result.</summary>
        private static TransitAdviceResult Settled(TransitAdviceInput input)
        {
            TransitAdviceResult r = TransitAdvisor.Evaluate(input);
            return TransitAdvisor.Evaluate(input with { State = r.State });
        }

        private static Advice Find(TransitAdviceResult r, string suffix) => r.Cards.FirstOrDefault(c => c.Id.EndsWith(suffix));

        // ---------- A1 ----------

        [Fact]
        public void JamNeedsWarmUpPasses()
        {
            RoadSnapshot[] roads = { Road(1, 0.2f) };
            Assert.Empty(TransitAdvisor.Evaluate(Input(roads, passes: TransitAdvisor.MinCongestionPasses - 1)).Cards);
            Assert.Single(TransitAdvisor.Evaluate(Input(roads, passes: TransitAdvisor.MinCongestionPasses)).Cards);
        }

        [Fact]
        public void WarmUpKeepsThePreviousAverageAndDoesNotUpdate()
        {
            TransitAdviceState state = new(new Dictionary<int, float> { [1] = 0.9f }, new Dictionary<int, LineMemory>(), true);
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(new[] { Road(1, 0.1f) }, passes: 5, state: state));
            Assert.Equal(0.9f, r.State.FlowAverage[1]);
        }

        [Fact]
        public void FlowIsSmoothedWithTheConstantWeight()
        {
            TransitAdviceState state = new(new Dictionary<int, float> { [1] = 1f }, new Dictionary<int, LineMemory>(), true);
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(new[] { Road(1, 0f) }, state: state));
            Assert.Equal(1f - TransitAdvisor.FlowSmoothing, r.State.FlowAverage[1], 4);
        }

        [Fact]
        public void FirstReadingIsTheAverage()
        {
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(new[] { Road(1, 0.4f) }));
            Assert.Equal(0.4f, r.State.FlowAverage[1], 4);
        }

        [Fact]
        public void ThresholdsOfTheJamLevels()
        {
            Assert.Empty(TransitAdvisor.Evaluate(Input(new[] { Road(1, TransitAdvisor.JamInfoFlow) })).Cards);   // 0.5 is not a jam
            Assert.Equal(Severity.Info, TransitAdvisor.Evaluate(Input(new[] { Road(1, 0.49f) })).Cards[0].Severity);
            Assert.Equal(Severity.Info, TransitAdvisor.Evaluate(Input(new[] { Road(1, TransitAdvisor.JamWarningFlow) })).Cards[0].Severity);   // 0.35 is Info
            Assert.Equal(Severity.Warning, TransitAdvisor.Evaluate(Input(new[] { Road(1, 0.34f) })).Cards[0].Severity);
        }

        [Fact]
        public void ShortRoadsAreNotCandidates()
        {
            Assert.Empty(TransitAdvisor.Evaluate(Input(new[] { Road(1, 0.1f, TransitAdvisor.MinRoadMeters - 1f) })).Cards);
            Assert.Single(TransitAdvisor.Evaluate(Input(new[] { Road(1, 0.1f, TransitAdvisor.MinRoadMeters) })).Cards);
        }

        [Fact]
        public void TopFiveByLostSpeedTimesLength()
        {
            List<RoadSnapshot> roads = new();
            for (int i = 0; i < 7; i++) roads.Add(Road(i, 0.4f, 100f + (i * 10f), i * 500f));
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(roads));
            Assert.Equal(TransitAdvisor.MaxJamRoads, r.CongestedRoads.Count);
            Assert.Equal(new[] { 6, 5, 4, 3, 2 }, r.CongestedRoads.Select(c => c.RoadIndex));   // longest first at the same flow
            Assert.Equal(TransitAdvisor.MaxJamRoads, r.Cards[0].Places.Count);
        }

        [Fact]
        public void TiesGoToTheBusiestRoad()
        {
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(new[] { Road(1, 0.4f, 100f, 0f, 1f), Road(2, 0.4f, 100f, 500f, 9f) }));
            Assert.Equal(2, r.CongestedRoads[0].RoadIndex);
        }

        [Fact]
        public void TheCardIsWarningWhenOneRoadIsBadAndIsATransportCard()
        {
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(new[] { Road(1, 0.2f), Road(2, 0.45f, 100f, 500f) }));
            Advice card = r.Cards.Single();
            Assert.Equal(Severity.Warning, card.Severity);
            Assert.Equal(Category.Transport, card.Category);
            Assert.Equal(AdviceDomain.Transit, card.Domain);
            Assert.Equal(2, card.Places.Count);
            Assert.Equal(Severity.Warning, card.PlaceLevel(0));
            Assert.Equal(Severity.Info, card.PlaceLevel(1));
            Assert.Contains(card.Args, a => a is NumberedSteps);
        }

        [Fact]
        public void AJamOnTheRouteOfALineNamesTheLine()
        {
            TransitLine line = Line(7, 3, 400f, new float[] { 0f, 400f });
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(new[] { Road(1, 0.2f, 100f, 200f) }, new[] { line }));
            NumberedSteps steps = (NumberedSteps)r.Cards.Single(c => c.Id.EndsWith("jam")).Args.OfType<NumberedSteps>().Single();
            Assert.NotNull(steps.Lines[0].End);
            Assert.Equal(3, r.CongestedRoads[0].LineNumber);
        }

        [Fact]
        public void ASmoothedFlowDecidesNotTheLastReading()
        {
            TransitAdviceState state = new(new Dictionary<int, float> { [1] = 0.2f }, new Dictionary<int, LineMemory>(), true);
            // One free reading does not clear the jam: 0.2 + 0.3 * (1 - 0.2) = 0.44
            Assert.Single(TransitAdvisor.Evaluate(Input(new[] { Road(1, 1f) }, state: state)).Cards);
        }

        // ---------- A2 ----------

        [Fact]
        public void LineCardsWaitTwoScansAfterTheFirstChangeOfALine()
        {
            TransitLineStats poor = new() { LineId = 1, Users = 10, Assigned = 10, Optimal = 10, Stops = 3, LengthMeters = 3000f, Speed = 1f };
            TransitLine line = Line(1, 1, 3000f, new float[] { 0f, 3000f }, poor);

            // First scan of a loaded city: the line is settled.
            Assert.NotNull(Find(TransitAdvisor.Evaluate(Input(lines: new[] { line })), "|riders"));

            // A line that appears later is new: wait.
            TransitAdviceResult started = TransitAdvisor.Evaluate(Input());
            TransitAdviceResult s0 = TransitAdvisor.Evaluate(Input(lines: new[] { line }, state: started.State));
            Assert.Null(Find(s0, "|riders"));
            TransitAdviceResult s1 = TransitAdvisor.Evaluate(Input(lines: new[] { line }, state: s0.State));
            Assert.Null(Find(s1, "|riders"));
            TransitAdviceResult s2 = TransitAdvisor.Evaluate(Input(lines: new[] { line }, state: s1.State));
            Assert.NotNull(Find(s2, "|riders"));
        }

        [Fact]
        public void AChangedLineWaitsAgain()
        {
            TransitLineStats poor = new() { LineId = 1, Users = 10, Assigned = 10, Optimal = 10, Stops = 3, LengthMeters = 3000f, Speed = 1f };
            TransitLine line = Line(1, 1, 3000f, new float[] { 0f, 3000f }, poor);
            TransitAdviceResult a = Settled(Input(lines: new[] { line }));
            TransitLine longer = Line(1, 1, 3500f, new float[] { 0f, 3500f }, poor with { LengthMeters = 3500f });
            TransitAdviceResult b = TransitAdvisor.Evaluate(Input(lines: new[] { longer }, state: a.State));
            Assert.Null(Find(b, "|riders"));
            Assert.Equal(0, b.State.Lines[1].ScansSinceChange);
        }

        [Theory]
        [InlineData(5, 14, Severity.Warning)]   // 2.8 per bus
        [InlineData(5, 15, Severity.Info)]      // 3.0 per bus is not below 3
        [InlineData(5, 39, Severity.Info)]      // 7.8 per bus
        [InlineData(5, 40, null)]               // 8.0 per bus is fine
        [InlineData(4, 1, null)]                // fewer than 5 buses: no card
        public void RidersPerBusThresholds(int buses, int users, Severity? expected)
        {
            TransitLineStats stats = new() { LineId = 1, Users = users, Assigned = buses, Optimal = buses, Stops = 3, LengthMeters = 2000f, Speed = 1f, CostPerCommuter = 12f };
            Advice card = Find(Settled(Input(lines: new[] { Line(1, 2, 2000f, new float[] { 0f, 2000f }, stats) })), "|riders");
            if (expected == null) { Assert.Null(card); return; }
            Assert.Equal(expected, card.Severity);
            Assert.Equal(BusAdviceKeys.BothEnds, card.NoteKey);
            Assert.Contains(card.Args, a => a is MoneyArg m && m.Value == 12f);
        }

        [Fact]
        public void NoRidersAtAllIsLeftToTheNoRidersCard()
        {
            TransitLineStats stats = new() { LineId = 1, Users = 0, Assigned = 10, Optimal = 10, Stops = 3, LengthMeters = 2000f, Speed = 1f };
            Assert.Null(Find(Settled(Input(lines: new[] { Line(1, 2, 2000f, new float[] { 0f, 2000f }, stats) })), "|riders"));
        }

        [Theory]
        [InlineData(0.59f, Severity.Warning)]
        [InlineData(0.6f, Severity.Info)]
        [InlineData(0.79f, Severity.Info)]
        [InlineData(0.8f, null)]
        [InlineData(0f, null)]   // no reading
        public void SlowLineThresholds(float speed, Severity? expected)
        {
            TransitLineStats stats = new() { LineId = 1, Users = 100, Assigned = 4, Optimal = 4, Stops = 3, LengthMeters = 2000f, Speed = speed };
            Advice card = Find(Settled(Input(lines: new[] { Line(1, 2, 2000f, new float[] { 0f, 2000f }, stats) })), "|slow");
            if (expected == null) { Assert.Null(card); return; }
            Assert.Equal(expected, card.Severity);
        }

        [Fact]
        public void ASlowLineNamesTheWorstJammedStreetOnItsRoute()
        {
            TransitLineStats stats = new() { LineId = 1, Users = 100, Assigned = 4, Optimal = 4, Stops = 3, LengthMeters = 2000f, Speed = 0.5f };
            TransitLine line = Line(1, 2, 2000f, new float[] { 0f, 2000f }, stats);
            RoadSnapshot[] roads = { Road(1, 0.1f, 100f, 5000f), Road(2, 0.3f, 100f, 1000f), Road(3, 0.4f, 100f, 500f) };
            Advice card = Find(Settled(Input(roads, new[] { line })), "|slow");
            Assert.Equal(BusAdviceKeys.SlowNote, card.NoteKey);
            Assert.Single(card.Places);
            Assert.Equal(1000f, card.Places[0].X, 1);   // road 2: the worst on the route (road 1 is far away)
        }

        [Fact]
        public void ASlowLineWithNoJamHasNoNote()
        {
            TransitLineStats stats = new() { LineId = 1, Users = 100, Assigned = 4, Optimal = 4, Stops = 3, LengthMeters = 2000f, Speed = 0.5f };
            Advice card = Find(Settled(Input(lines: new[] { Line(1, 2, 2000f, new float[] { 0f, 2000f }, stats) })), "|slow");
            Assert.Null(card.NoteKey);
        }

        // ---------- A3 ----------

        private static List<LotPoint> Homes(float x, float z, int count, int residents, int jobs = 0, float step = 20f)
        {
            List<LotPoint> lots = new();
            for (int i = 0; i < count; i++) lots.Add(new LotPoint(x + (i * step), z, residents, jobs));
            return lots;
        }

        [Fact]
        public void ReachIsManhattanNotRound()
        {
            TransitLine line = Line(1, 1, 1000f, new float[] { 0f, 1000f });
            // (300, 120): straight distance 323 but Manhattan 420 > 400: not covered. (300, 100): 400 is covered.
            List<LotPoint> lots = new() { new LotPoint(300f, 120f, 500, 0), new LotPoint(300f + 600f, 100f, 100, 0) };
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: lots));
            // The stop at x=0 or x=1000: (300,120) is 420 from x=0: uncovered. (900,100): 100+100=200 from x=1000: covered.
            Assert.Equal(new[] { 0 }, r.UncoveredHomeLots);
            Assert.Equal(500, r.UncoveredResidents);
        }

        [Fact]
        public void ExactlyAtReachIsCovered()
        {
            TransitLine line = Line(1, 1, 1000f, new float[] { 0f, 1000f });
            List<LotPoint> lots = new() { new LotPoint(300f, 100f, 500, 0) };   // 300 + 100 = 400
            Assert.Empty(TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: lots)).UncoveredHomeLots);
        }

        [Fact]
        public void ClusterNeedsTwoHundredResidents()
        {
            TransitLine line = Line(1, 1, 1000f, new float[] { 0f, 1000f });
            Assert.Null(Find(TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: Homes(5000f, 5000f, 1, 199))), "|coverage"));
            Assert.NotNull(Find(TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: Homes(5000f, 5000f, 1, 200))), "|coverage"));
        }

        [Fact]
        public void NeighbourCellsJoinIntoOneCluster()
        {
            TransitLine line = Line(1, 1, 1000f, new float[] { 0f, 1000f });
            // Two homes in neighbouring 400 m cells, 120 residents each: together 240.
            List<LotPoint> lots = new() { new LotPoint(5390f, 5000f, 120, 0), new LotPoint(5410f, 5000f, 120, 0) };
            Advice card = Find(TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: lots)), "|coverage");
            Assert.NotNull(card);
            Assert.Equal(240, card.Args[1]);
        }

        [Fact]
        public void TheClusterWithMostResidentsWins()
        {
            TransitLine line = Line(1, 1, 1000f, new float[] { 0f, 1000f });
            List<LotPoint> lots = Homes(5000f, 5000f, 1, 300);
            lots.Add(new LotPoint(9000f, 9000f, 900, 40));
            Advice card = Find(TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: lots)), "|coverage");
            Assert.Equal(900, card.Args[1]);
            Assert.Equal(40, card.Args[2]);
            Assert.Equal(9000f, card.Target.X, 1);
        }

        [Fact]
        public void ShareOverThirtyPercentIsAWarning()
        {
            TransitLine line = Line(1, 1, 1000f, new float[] { 0f, 1000f });
            // 300 uncovered of 1000 residents: 30 % exactly is Info; 301 of 1000 is Warning.
            List<LotPoint> info = new() { new LotPoint(5000f, 5000f, 300, 0), new LotPoint(100f, 0f, 700, 0) };
            List<LotPoint> warning = new() { new LotPoint(5000f, 5000f, 301, 0), new LotPoint(100f, 0f, 699, 0) };
            Assert.Equal(Severity.Info, Find(TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: info)), "|coverage").Severity);
            Assert.Equal(Severity.Warning, Find(TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: warning)), "|coverage").Severity);
        }

        [Fact]
        public void CoverageNeedsALineOrTheStagePopulation()
        {
            List<LotPoint> lots = Homes(5000f, 5000f, 1, 500);
            Assert.Empty(TransitAdvisor.Evaluate(Input(lots: lots) with { Population = 100000 }).Cards);   // threshold not given
            Assert.Empty(TransitAdvisor.Evaluate(Input(lots: lots) with { Population = 999, PopulationThreshold = 1000 }).Cards);
            Advice card = Find(TransitAdvisor.Evaluate(Input(lots: lots) with { Population = 1000, PopulationThreshold = 1000 }), "|coverage");
            Assert.NotNull(card);
            Assert.Equal(BusAdviceKeys.BothEnds, card.NoteKey);
        }

        [Fact]
        public void TheReachOfTheGameIsUsed()
        {
            TransitLine line = Line(1, 1, 1000f, new float[] { 0f, 1000f });
            List<LotPoint> lots = new() { new LotPoint(500f, 0f, 300, 0) };   // 500 from both stops
            Assert.Equal(new[] { 0 }, TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: lots) with { ReachMeters = 400f }).UncoveredHomeLots);
            Assert.Empty(TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: lots) with { ReachMeters = 500f }).UncoveredHomeLots);
        }

        [Fact]
        public void AStopWithAlmostNobodyInReachIsInfo()
        {
            TransitLine line = Line(1, 4, 1000f, new float[] { 0f, 1000f });
            List<LotPoint> lots = new() { new LotPoint(10f, 0f, 49, 49), new LotPoint(1010f, 0f, 500, 0) };
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: lots));
            Advice card = r.Cards.Single(c => c.Id.Contains("|stop|"));
            Assert.Equal(Severity.Info, card.Severity);
            Assert.Equal(4, card.Args[0]);
            Assert.Equal(49, card.Args[2]);
            Assert.Equal(49, card.Args[3]);
        }

        [Theory]
        [InlineData(50, 0, false)]
        [InlineData(0, 50, false)]
        [InlineData(49, 49, true)]
        public void NearEmptyStopEdges(int residents, int jobs, bool card)
        {
            TransitLine line = Line(1, 1, 1000f, new float[] { 0f });
            List<LotPoint> lots = new() { new LotPoint(10f, 0f, residents, jobs) };
            Assert.Equal(card, TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: lots)).Cards.Any(c => c.Id.Contains("|stop|")));
        }

        [Fact]
        public void StopCostUsesTheWageIndex()
        {
            TransitLine line = Line(1, 1, 1000f, new float[] { 0f });
            List<LotPoint> lots = new() { new LotPoint(10f, 0f, 1, 1) };
            Advice card = TransitAdvisor.Evaluate(Input(lines: new[] { line }, lots: lots) with { WageIndex = 2f }).Cards.Single(c => c.Id.Contains("|stop|"));
            Assert.Contains(card.Args, a => a is MoneyArg m && m.Value == TransitAdvisor.StopMonthlyCost * 2f);
        }

        // ---------- A4 ----------

        [Fact]
        public void StopsCloserThanHalfTheReachAreInfo()
        {
            TransitLine line = Line(1, 1, 2000f, new float[] { 0f, 199f, 1000f, 2000f });   // gaps 199, 801, 1000
            Advice card = Find(Settled(Input(lines: new[] { line })), "|close");
            Assert.Equal(Severity.Info, card.Severity);
            Assert.Equal(1, card.Args[1]);
            Assert.Equal(199, card.Args[3]);
        }

        [Fact]
        public void ExactlyHalfTheReachIsNotTooClose()
        {
            TransitLine line = Line(1, 1, 2000f, new float[] { 0f, 200f, 1000f, 2000f });
            Assert.Null(Find(Settled(Input(lines: new[] { line })), "|close"));
        }

        [Fact]
        public void StopsOnOneKerbPointAreOneStop()
        {
            TransitLine line = Line(1, 1, 2000f, new float[] { 0f, 1f, 1000f, 2000f });
            Assert.Null(Find(Settled(Input(lines: new[] { line })), "|close"));
        }

        [Fact]
        public void ALongGapWithDemandIsAWarning()
        {
            TransitLine line = Line(1, 1, 3000f, new float[] { 0f, 801f, 3000f });   // gaps 801 and 2199
            List<LotPoint> lots = new() { new LotPoint(1900f, 0f, 100, 0) };       // the middle of the 2199 gap is at 1900.5
            Advice card = Find(Settled(Input(lines: new[] { line }, lots: lots)), "|far");
            Assert.Equal(Severity.Warning, card.Severity);
            Assert.Equal(100, card.Args[3]);
            Assert.Single(card.Places);
        }

        [Fact]
        public void ALongGapWithFewPeopleIsNotACard()
        {
            TransitLine line = Line(1, 1, 3000f, new float[] { 0f, 3000f });
            List<LotPoint> lots = new() { new LotPoint(1500f, 0f, 99, 99) };
            Assert.Null(Find(Settled(Input(lines: new[] { line }, lots: lots)), "|far"));
        }

        [Fact]
        public void AGapOfExactlyTwoReachesIsNotTooFar()
        {
            TransitLine line = Line(1, 1, 800f, new float[] { 0f, 800f });
            List<LotPoint> lots = new() { new LotPoint(400f, 0f, 500, 500) };
            Assert.Null(Find(Settled(Input(lines: new[] { line }, lots: lots)), "|far"));
        }

        [Fact]
        public void StopsAreSortedAlongTheRouteNotInTheListOrder()
        {
            TransitLine line = Line(1, 1, 2000f, new float[] { 1000f, 0f, 2000f, 150f });   // gaps 150, 850, 1000: one close pair
            Assert.Equal(1, Find(Settled(Input(lines: new[] { line })), "|close").Args[1]);
        }

        [Fact]
        public void AStopOnAOneWayStreetWithNoStopForTheWayBackIsInfo()
        {
            // A loop: out along z = 0, back along z = 100 (the same streets in two parallel one-way lines).
            List<MapPoint> points = new();
            for (float x = 0f; x <= 3000f; x += 50f) points.Add(new MapPoint(x, 0f, 0f));
            for (float x = 3000f; x >= 0f; x -= 50f) points.Add(new MapPoint(x, 0f, 100f));
            TransitLine line = new()
            {
                Id = 1, Number = 1, Points = points,
                Stops = new[] { new MapPoint(500f, 0f, 0f), new MapPoint(1500f, 0f, 0f), new MapPoint(1500f, 0f, 100f) },
                Stats = new TransitLineStats { LineId = 1, Users = 100, Assigned = 4, Optimal = 4, Stops = 3, LengthMeters = 6100f, Speed = 1f },
            };
            RoadSnapshot[] roads = { Road(1, 1f, 3000f, 1500f, oneWay: true) };   // the street out is one-way
            Advice card = Find(Settled(Input(roads, new[] { line })), "|oneWay");
            Assert.NotNull(card);
            Assert.Equal(1, card.Args[1]);   // 500 has no return stop within 400; 1500 has one at (1500, 100), 100 away
        }

        [Fact]
        public void AStopOnATwoWayStreetIsNotAOneWayCard()
        {
            TransitLine line = Line(1, 1, 2000f, new float[] { 0f, 1000f, 2000f });
            RoadSnapshot[] roads = { Road(1, 1f, 2000f, 1000f, oneWay: false) };
            Assert.Null(Find(Settled(Input(roads, new[] { line })), "|oneWay"));
        }

        // ---------- general ----------

        [Fact]
        public void EmptyAndNullInputGiveNoCards()
        {
            Assert.Empty(TransitAdvisor.Evaluate(null).Cards);
            Assert.Empty(TransitAdvisor.Evaluate(new TransitAdviceInput()).Cards);
        }

        [Fact]
        public void LinesWithoutNumbersGiveNoLineCards()
        {
            TransitLine line = Line(1, 1, 2000f, new float[] { 0f, 100f, 2000f }) with { Stats = null };
            TransitAdviceResult r = Settled(Input(lines: new[] { line }));
            Assert.DoesNotContain(r.Cards, c => c.Id.EndsWith("|riders") || c.Id.EndsWith("|slow"));
        }

        [Fact]
        public void EveryCardIsTransportWithUniqueIdAndKnownKeys()
        {
            TransitLineStats stats = new() { LineId = 1, Users = 10, Assigned = 10, Optimal = 10, Stops = 4, LengthMeters = 3000f, Speed = 0.5f, CostPerCommuter = 5f };
            TransitLine line = Line(1, 1, 3000f, new float[] { 0f, 100f, 2900f, 3000f }, stats);
            List<LotPoint> lots = Homes(5000f, 5000f, 1, 500);
            lots.Add(new LotPoint(1500f, 0f, 200, 200));
            TransitAdviceResult r = Settled(Input(new[] { Road(1, 0.2f, 100f, 1500f) }, new[] { line }, lots));
            Assert.True(r.Cards.Count >= 5);
            Assert.Equal(r.Cards.Count, r.Cards.Select(c => c.Id).Distinct().Count());
            HashSet<string> keys = BusAdviceKeys.Keys.ToHashSet();
            foreach (Advice c in r.Cards)
            {
                Assert.Equal(Category.Transport, c.Category);
                Assert.Contains(c.TitleKey, keys);
                Assert.Contains(c.CauseKey, keys);
                Assert.Contains(c.FixKey, keys);
                Assert.True(c.NoteKey == null || keys.Contains(c.NoteKey));
            }
        }

        [Fact]
        public void NoCardEverSaysToRemoveBuses()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            foreach (string key in BusAdviceKeys.Keys)
            {
                Assert.DoesNotContain("remove bus", english[key].ToLowerInvariant());
                Assert.DoesNotContain("fewer bus", english[key].ToLowerInvariant());
            }
        }

        [Fact]
        public void EveryBusAdviceKeyIsInEveryLanguageWithTheSamePlaceholders()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            System.Text.RegularExpressions.Regex ph = new(@"\{(\d+)\}");
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in BusAdviceKeys.Keys)
                {
                    Assert.True(texts.ContainsKey(key), file + " lacks " + key);
                    string a = string.Join(",", ph.Matches(english[key]).Select(m => m.Value).OrderBy(v => v));
                    string b = string.Join(",", ph.Matches(texts[key]).Select(m => m.Value).OrderBy(v => v));
                    Assert.True(a == b, file + ": placeholders differ in " + key);
                }
            }
        }
    }
}
