using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.5.0 P5: detours between stops. The lane graph search, the bus-line prediction and the thresholds, on small hand-made graphs.</summary>
    public class DetourTests
    {
        /// <summary>A small net: nodes 0..99 (roads 0..4, slot 0 of road r is node r × 20). Edges are added by hand.</summary>
        private sealed class Net
        {
            private readonly List<(int From, int To, double Length)> edges = new();

            public double[] Congestion { get; } = Enumerable.Repeat(1.0, 100).ToArray();

            public byte[] Commute { get; } = new byte[100];

            public byte[] Crossing { get; } = new byte[100];

            public int[] Zone { get; } = Enumerable.Repeat(-1, 5).ToArray();

            public double[] Limit { get; } = Enumerable.Repeat(10.0, 5).ToArray();

            public void Edge(int from, int to, double length) => edges.Add((from, to, length));

            public LaneGraph Build()
            {
                int[] start = new int[101];
                foreach (var e in edges)
                {
                    start[e.From + 1]++;
                }
                for (int i = 0; i < 100; i++)
                {
                    start[i + 1] += start[i];
                }
                int[] target = new int[edges.Count];
                double[] length = new double[edges.Count];
                int[] fill = (int[])start.Clone();
                foreach ((int from, int to, double len) in edges.OrderBy(e => e.From))
                {
                    target[fill[from]] = to;
                    length[fill[from]] = len;
                    fill[from]++;
                }
                return new LaneGraph(start, target, length, Commute, Crossing, Congestion, Zone, Limit, 2.0, 6.0, 2.0);
            }
        }

        private static int N(int road, int slot = 0) => LaneGraph.NodeOf(road, slot);

        /// <summary>A → B (roads 1 → 3). Jammed short way through road 2 (500 m + 500 m, node 40 at congestion 0.2); green way through road 4 (700 m + 700 m).</summary>
        private static Net Crossroads()
        {
            Net net = new();
            net.Congestion[N(2)] = 0.2;
            net.Edge(N(1), N(2), 500.0);
            net.Edge(N(2), N(3), 500.0);
            net.Edge(N(1), N(4), 700.0);
            net.Edge(N(4), N(3), 700.0);
            return net;
        }

        private static DetourFinder.SearchResult Search(LaneGraph g, int from, int to, DetourFinder.SearchMode mode, int startZone = -1, int goalZone = -1, int cap = 200000) =>
            DetourFinder.Search(g, new[] { from }, new HashSet<int> { to }, mode, startZone, goalZone, cap);

        [Fact]
        public void TheFastestRouteAvoidsTheJammedEdge()
        {
            LaneGraph g = Crossroads().Build();

            DetourFinder.SearchResult fast = Search(g, N(1), N(3), DetourFinder.SearchMode.Real);

            // Jammed: 500 / (10 × 0.2) = 250 s, then 500 / 10 = 50 s = 300 s. Green: 70 + 70 = 140 s.
            Assert.Equal(new[] { N(1), N(4), N(3) }, fast.Path);
            Assert.Equal(140.0, fast.Seconds, 6);
        }

        [Fact]
        public void JunctionCostsAreAddedWhenTheRoadChanges()
        {
            Net net = Crossroads();
            net.Crossing[N(1)] = 1;   // junction: 2 s when the road changes from node 1's road
            net.Crossing[N(4)] = 2;   // junction with lights: 6 s when the road changes from node 4's road
            LaneGraph g = net.Build();

            DetourFinder.SearchResult fast = Search(g, N(1), N(3), DetourFinder.SearchMode.Real);

            Assert.Equal(new[] { N(1), N(4), N(3) }, fast.Path);
            Assert.Equal(140.0 + 2.0 + 6.0, fast.Seconds, 6);
        }

        [Fact]
        public void ALaneChangeOnTheSameRoadCostsTheLaneChangeSeconds()
        {
            Net net = new();
            net.Edge(N(1, 0), N(1, 1), 100.0);
            LaneGraph g = net.Build();

            DetourFinder.SearchResult result = Search(g, N(1, 0), N(1, 1), DetourFinder.SearchMode.Real);

            // 100 / 10 = 10 s on the edge, plus 2 s for the lane change (slot 0 and slot 1 are different lanes).
            Assert.Equal(12.0, result.Seconds, 6);
        }

        [Fact]
        public void ALotsPrivateZoneIsNeverCrossedUnlessItIsTheStartOrGoalZone()
        {
            Net net = Crossroads();
            net.Zone[4] = 7;   // the green street is a lot's private zone
            LaneGraph g = net.Build();

            DetourFinder.SearchResult viaJam = Search(g, N(1), N(3), DetourFinder.SearchMode.Real, startZone: -1, goalZone: -1);
            Assert.Equal(new[] { N(1), N(2), N(3) }, viaJam.Path);
            Assert.Equal(300.0, viaJam.Seconds, 6);

            DetourFinder.SearchResult allowed = Search(g, N(1), N(3), DetourFinder.SearchMode.Real, startZone: 7, goalZone: -1);
            Assert.Equal(new[] { N(1), N(4), N(3) }, allowed.Path);
        }

        [Fact]
        public void TheGameBusLinePicksTheShortJammedStreet()
        {
            LaneGraph g = Crossroads().Build();

            // Bus line: length / limit, car lanes × 1.25, no congestion. Short: 2 × 62.5 = 125; green: 2 × 87.5 = 175.
            DetourFinder.SearchResult game = Search(g, N(1), N(3), DetourFinder.SearchMode.BusLine);

            Assert.Equal(new[] { N(1), N(2), N(3) }, game.Path);
            Assert.Equal(125.0, game.Seconds, 6);
        }

        [Fact]
        public void AStopOnTheGreenStreetMakesTheLineTakeTheDetour()
        {
            LaneGraph g = Crossroads().Build();
            // Stops at the ends (commute 1 nodes outside the lane graph); the part between them is 1 → 2 → 3.
            RouteNode[] route =
            {
                new(5, true), new(N(1), false), new(N(2), false), new(N(3), false), new(65, true),
            };

            DetourSuggestion s = DetourFinder.Find(g, route);

            Assert.NotNull(s);
            Assert.Equal(4, s.NewRoad);
            Assert.Equal(300.0, s.CurrentSeconds, 6);
            Assert.Equal(140.0, s.PredictedSeconds, 6);
            Assert.Equal(160.0, s.SavedSeconds, 6);
            Assert.Equal(1, s.FromStop);
            Assert.Equal(2, s.ToStop);
            Assert.Contains(4, s.NewRoads);
            Assert.Contains(2, s.OldRoads);
        }

        [Fact]
        public void NoDetourWhenTheLineAlreadyTakesTheFastWay()
        {
            LaneGraph g = Crossroads().Build();
            RouteNode[] route = { new(5, true), new(N(1), false), new(N(4), false), new(N(3), false), new(65, true) };

            Assert.Null(DetourFinder.Find(g, route));
        }

        [Fact]
        public void ThresholdsNeedSixtySecondsAndTwentyFivePercent()
        {
            DetourOptions o = DetourOptions.Default;

            Assert.False(DetourFinder.Meets(59.0, 100.0, o));    // under 60 s
            Assert.True(DetourFinder.Meets(60.0, 200.0, o));     // 60 s and 30 %
            Assert.False(DetourFinder.Meets(60.0, 300.0, o));    // 60 s but 20 %
            Assert.True(DetourFinder.Meets(70.0, 250.0, o));     // 28 %
            Assert.False(DetourFinder.Meets(90.0, 0.0, o));      // nothing to save from
        }

        [Fact]
        public void AFastWayThatSavesLessThanTheThresholdGivesNoSuggestion()
        {
            Net net = new();
            net.Congestion[N(2)] = 0.5;   // 500 / 5 = 100 s, then 50 s: 150 s
            net.Edge(N(1), N(2), 500.0);
            net.Edge(N(2), N(3), 500.0);
            net.Edge(N(1), N(4), 900.0);  // 90 + 90 = 180 s: not faster
            net.Edge(N(4), N(3), 900.0);
            LaneGraph g = net.Build();
            RouteNode[] route = { new(5, true), new(N(1), false), new(N(2), false), new(N(3), false), new(65, true) };

            Assert.Null(DetourFinder.Find(g, route));
        }

        [Fact]
        public void TheVisitCapStopsTheSearch()
        {
            LaneGraph g = Crossroads().Build();

            Assert.Null(Search(g, N(1), N(3), DetourFinder.SearchMode.Real, cap: 2));
            Assert.NotNull(Search(g, N(1), N(3), DetourFinder.SearchMode.Real, cap: 10));

            RouteNode[] route = { new(5, true), new(N(1), false), new(N(2), false), new(N(3), false), new(65, true) };
            Assert.Null(DetourFinder.Find(g, route, new DetourOptions(MaxVisits: 1)));
        }

        [Fact]
        public void SegmentsAreTheNodesBetweenStopVisits()
        {
            RouteNode[] route =
            {
                new(5, false), new(6, true), new(N(1), false), new(N(2), false), new(65, true), new(N(3), false), new(66, true), new(N(4), false),
            };

            IReadOnlyList<DetourSegment> parts = DetourFinder.Segments(route);

            Assert.Equal(2, parts.Count);
            Assert.Equal(new[] { N(1), N(2) }, parts[0].Nodes);
            Assert.Equal(1, parts[0].FromStop);
            Assert.Equal(2, parts[0].ToStop);
            Assert.Equal(new[] { N(3) }, parts[1].Nodes);
            Assert.Equal(2, parts[1].FromStop);
        }

        [Fact]
        public void APartWithAStopEdgeNodeInsideIsLeftOut()
        {
            Net net = Crossroads();
            net.Commute[N(2)] = 1;   // not a drivable lane: the part through road 2 cannot be driven
            LaneGraph g = net.Build();
            RouteNode[] route = { new(5, true), new(N(1), false), new(N(2), false), new(N(3), false), new(65, true) };

            Assert.Null(DetourFinder.Find(g, route));
        }

        [Fact]
        public void EmptyInputGivesNothing()
        {
            LaneGraph g = Crossroads().Build();

            Assert.Null(DetourFinder.Find(null, new RouteNode[0]));
            Assert.Null(DetourFinder.Find(g, null));
            Assert.Empty(DetourFinder.Segments(new RouteNode[0]));
        }

        [Fact]
        public void TheGraphRejectsArraysOfTheWrongSize()
        {
            Assert.Throws<ArgumentException>(() => new LaneGraph(new int[2], new int[0], new double[0], new byte[5], new byte[5],
                new double[5], new int[1], new double[1], 2, 6, 2));
        }
    }
}
