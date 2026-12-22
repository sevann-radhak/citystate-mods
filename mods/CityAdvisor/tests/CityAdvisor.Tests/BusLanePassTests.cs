using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 M1 core: the game's cost of a bus pass and the cause of a missed bus lane (DESIGN-v1.6.0 §1.4, §1.7 tests 3–7).</summary>
    public class BusLanePassTests
    {
        private static readonly PassCosts Costs = PassCosts.Default;

        [Fact]
        public void ACarLaneCostsOneAndAQuarterMoreThanABusLane()
        {
            var car = new PassStep(100.0, 10.0, true, CrossingKind.None, false);
            var bus = new PassStep(100.0, 10.0, false, CrossingKind.None, false);

            Assert.Equal(12.5, BusLanePass.StepSeconds(car, Costs), 6);
            Assert.Equal(10.0, BusLanePass.StepSeconds(bus, Costs), 6);
        }

        [Fact]
        public void AJunctionAddsTwoSecondsAndAJunctionWithLightsSixSeconds()
        {
            var junction = new PassStep(0.0, 10.0, false, CrossingKind.Junction, false);
            var lights = new PassStep(0.0, 10.0, false, CrossingKind.JunctionLights, false);
            var none = new PassStep(0.0, 10.0, false, CrossingKind.None, false);

            Assert.Equal(2.0, BusLanePass.StepSeconds(junction, Costs), 6);
            Assert.Equal(6.0, BusLanePass.StepSeconds(lights, Costs), 6);
            Assert.Equal(0.0, BusLanePass.StepSeconds(none, Costs), 6);
        }

        [Fact]
        public void ALaneChangeAddsTwoSeconds()
        {
            var change = new PassStep(0.0, 10.0, false, CrossingKind.None, true);

            Assert.Equal(2.0, BusLanePass.StepSeconds(change, Costs), 6);
        }

        [Fact]
        public void TheGameCostsOfTheTrafficManagerReplaceTheDefaults()
        {
            var costs = new PassCosts(3.0, 7.0, 4.0);
            var change = new PassStep(0.0, 10.0, false, CrossingKind.None, true);

            Assert.Equal(4.0, BusLanePass.StepSeconds(change, costs), 6);
        }

        [Fact]
        public void APassIsTheSumOfItsStepsAndNullStepsCountNothing()
        {
            var steps = new List<PassStep>
            {
                new(100.0, 10.0, true, CrossingKind.None, false),   // 12.5
                null,
                new(50.0, 10.0, false, CrossingKind.Junction, false), // 5 + 2
                new(50.0, 10.0, false, CrossingKind.None, true),      // 5 + 2
            };

            Assert.Equal(26.5, BusLanePass.Seconds(steps, Costs), 6);
            Assert.Equal(0.0, BusLanePass.Seconds(null, Costs), 6);
        }

        [Fact]
        public void AChangeOfRoadNeverAddsTheLaneChange()
        {
            // The game: the crossing when the road changes, else the lane change (TrafficPathfind, all.cs:110127).
            var both = new PassStep(0.0, 10.0, false, CrossingKind.Junction, true);

            Assert.Equal(2.0, BusLanePass.StepSeconds(both, Costs), 6);
        }

        [Fact]
        public void ARoadWithNoSpeedLimitIsNeverTheBetterRoute()
        {
            var step = new PassStep(30.0, 0.0, false, CrossingKind.None, false);

            Assert.True(double.IsPositiveInfinity(BusLanePass.StepSeconds(step, Costs)));
            Assert.False(BusLanePass.IsOldRoute(100.0, BusLanePass.StepSeconds(step, Costs)));
            Assert.False(BusLanePass.IsOldRoute(double.PositiveInfinity, 100.0));
        }

        [Fact]
        public void NullCostsAreTheDefaultsOfTheGame()
        {
            Assert.Equal(6.0, BusLanePass.StepSeconds(new PassStep(0.0, 10.0, false, CrossingKind.JunctionLights, false), null), 6);
        }

        [Fact]
        public void TheCostIsTheOneOfTheBusLineSearch()
        {
            // Road 0 bus slot 8 -> 18, a junction with lights into road 1 car slot 7 -> bus slot 18. The same path in both models.
            const int nodes = 40;
            int[] path = { 8, 18, 27, 38 };
            int[] start = new int[nodes + 1];
            for (int n = 0; n <= nodes; n++)
            {
                start[n] = path.Take(3).Count(p => p < n);
            }
            byte[] commute = new byte[nodes];
            commute[8] = commute[18] = commute[38] = 2;
            byte[] crossing = new byte[nodes];
            crossing[18] = 2;
            var graph = new LaneGraph(start, new[] { 18, 27, 38 }, new[] { 100.0, 20.0, 150.0 }, commute, crossing,
                Enumerable.Repeat(0.3, nodes).ToArray(), new[] { -1, -1 }, new[] { 10.0, 15.0 }, 2.0, 6.0, 2.0);
            var steps = new[]
            {
                new PassStep(100.0, 10.0, false, CrossingKind.None, false),
                new PassStep(20.0, 15.0, true, CrossingKind.JunctionLights, false),
                new PassStep(150.0, 15.0, false, CrossingKind.None, true),
            };

            double? search = DetourFinder.PathSeconds(graph, path, DetourFinder.SearchMode.BusLine);

            Assert.True(search.HasValue);
            Assert.Equal(search.Value, BusLanePass.Seconds(steps, Costs), 6);
        }

        [Fact]
        public void AnOldRouteNeedsARealSaving()
        {
            Assert.True(BusLanePass.IsOldRoute(100.0, 99.0));
            Assert.False(BusLanePass.IsOldRoute(100.0, 100.0));
            Assert.False(BusLanePass.IsOldRoute(100.0, 99.999));   // A rounding error is not a better route
            Assert.False(BusLanePass.IsOldRoute(100.0, 120.0));
        }

        [Fact]
        public void AnAlternativeThatSavesUntilItsEndButLosesAfterwardIsOther()
        {
            // 1.6.0 §1.9.6 item 2, test 2: the current pass 40 → 60 → 61 → 80 → 82 against the linked alternative 40 → 100 → 101 → 84 → 82.
            // Up to its end the alternative saves 3 s (21 against 24); its lane change before 82 then costs more: 37 against 36.
            var links = new Dictionary<(int, int), PassStep>
            {
                [(40, 60)] = new(100.0, 10.0, false, CrossingKind.Junction, false),
                [(60, 61)] = new(100.0, 10.0, false, CrossingKind.None, false),
                [(61, 80)] = new(0.0, 10.0, false, CrossingKind.Junction, false),
                [(80, 82)] = new(100.0, 10.0, false, CrossingKind.None, true),
                [(40, 100)] = new(100.0, 10.0, false, CrossingKind.Junction, false),
                [(100, 101)] = new(0.0, 10.0, false, CrossingKind.None, false),
                [(101, 84)] = new(70.0, 10.0, false, CrossingKind.Junction, false),
                [(84, 82)] = new(140.0, 10.0, false, CrossingKind.None, true),
            };
            Func<int, int, PassStep> stepOf = (from, to) => links.TryGetValue((from, to), out PassStep step) ? step : null;

            double current = BusLanePass.ChainSeconds(new[] { 40, 60, 61, 80, 82 }, stepOf, Costs).Value;
            double alternative = BusLanePass.ChainSeconds(new[] { 40, 100, 101, 84, 82 }, stepOf, Costs).Value;
            double currentToEnd = BusLanePass.ChainSeconds(new[] { 40, 60, 61, 80 }, stepOf, Costs).Value;
            double alternativeToEnd = BusLanePass.ChainSeconds(new[] { 40, 100, 101, 84 }, stepOf, Costs).Value;

            Assert.Equal(36.0, current, 6);
            Assert.Equal(37.0, alternative, 6);
            Assert.Equal(24.0, currentToEnd, 6);
            Assert.Equal(21.0, alternativeToEnd, 6);
            Assert.False(BusLanePass.IsOldRoute(current, alternative));
            Assert.Equal(MissedLaneReason.Other, BusLanePass.Classify(true, true, BusLanePass.IsOldRoute(current, alternative)));
        }

        [Fact]
        public void AMissingExitLinkIsExitWhateverTheRest()
        {
            Assert.Equal(MissedLaneReason.Exit, BusLanePass.Classify(false, false, true));
            Assert.Equal(MissedLaneReason.Exit, BusLanePass.Classify(false, true, false));
        }

        [Fact]
        public void AMissingEntryLinkIsEntry()
        {
            Assert.Equal(MissedLaneReason.Entry, BusLanePass.Classify(true, false, true));
        }

        [Fact]
        public void LinkedAndCheaperIsOldRouteLinkedAndNotCheaperIsOther()
        {
            Assert.Equal(MissedLaneReason.OldRoute, BusLanePass.Classify(true, true, true));
            Assert.Equal(MissedLaneReason.Other, BusLanePass.Classify(true, true, false));
        }

        // 1.6.0 §1.9.6 item 1 and tests 1–4.

        [Fact]
        public void AStepBetweenStreetsPaysTheCrossingOfItsStartNode()
        {
            // node = road × 20 + slot: 40 is road 2, slot 0; 60 is road 3, slot 0. A car lane at the arrival: 100 m at 10 → 12.5 s, plus the junction.
            PassStep step = BusLanePass.Step(100.0, 10.0, 0, 1, 40, 60);

            Assert.Equal(CrossingKind.Junction, step.Crossing);
            Assert.False(step.LaneChange);
            Assert.Equal(14.5, BusLanePass.StepSeconds(step, Costs), 6);
        }

        [Fact]
        public void AStepInsideOneStreetPaysOnlyTheLaneChange()
        {
            // 41 and 43 are slots 1 and 3 of road 2: the slot changes, so a lane change; a bus lane at the arrival: 100 / 10 = 10 s, plus 2.
            PassStep step = BusLanePass.Step(100.0, 10.0, 2, 1, 41, 43);

            Assert.Equal(CrossingKind.None, step.Crossing);
            Assert.True(step.LaneChange);
            Assert.Equal(12.0, BusLanePass.StepSeconds(step, Costs), 6);
        }

        [Fact]
        public void AJointOfTwoStreetsCostsNoCrossing()
        {
            // The crossing of a joint of two streets is 0 (none): only the car-lane factor counts.
            PassStep step = BusLanePass.Step(100.0, 10.0, 0, 0, 40, 60);

            Assert.Equal(CrossingKind.None, step.Crossing);
            Assert.Equal(12.5, BusLanePass.StepSeconds(step, Costs), 6);
        }

        [Fact]
        public void AChainWithAMissingLinkHasNoSeconds()
        {
            Func<int, int, PassStep> onlyFirst = (from, to) => from == 40 && to == 41 ? BusLanePass.Step(10.0, 10.0, 2, 0, from, to) : null;

            Assert.Null(BusLanePass.ChainSeconds(new[] { 40, 41, 43 }, onlyFirst, Costs));
            Assert.NotNull(BusLanePass.ChainSeconds(new[] { 40, 41 }, onlyFirst, Costs));
        }

        [Fact]
        public void TheTurnsOfTheDesignVectors()
        {
            // The design's d = (exit − approach − 180) mod 360. Approach 0, so the exit is (d + 180) mod 360.
            foreach (double d in new[] { 0.0, 44.0, 316.0 })
            {
                Assert.Equal(0, BusLanePass.TurnOf(0.0, (d + 180.0) % 360.0));
            }
            foreach (double d in new[] { 46.0, 134.0, 136.0, 179.0 })
            {
                Assert.Equal(2, BusLanePass.TurnOf(0.0, (d + 180.0) % 360.0));
            }
            foreach (double d in new[] { 181.0, 224.0, 226.0, 314.0 })
            {
                Assert.Equal(1, BusLanePass.TurnOf(0.0, (d + 180.0) % 360.0));
            }
        }

        [Fact]
        public void TheTurnsAtTheExactBoundsAreTheOnesOfTheGame()
        {
            // TrafficManager.TurnRank: straight below 45 and from 315; LaneTurn: backwards is left below 180, else right.
            Assert.Equal(2, BusLanePass.TurnOf(0.0, 225.0));   // d = 45
            Assert.Equal(1, BusLanePass.TurnOf(0.0, 0.0));     // d = 180
            Assert.Equal(0, BusLanePass.TurnOf(0.0, 135.0));   // d = 315
        }

        [Fact]
        public void ALineIsALoopSoItsStartHasNeighbours()
        {
            int[] loop = { 10, 11, 20, 21, 30, 31, 10 };
            Assert.Equal(31, BusLanePass.NodeAt(loop, -1));   // The node before the first
            Assert.Equal(10, BusLanePass.NodeAt(loop, 6));
            Assert.Equal(11, BusLanePass.NodeAt(loop, 7));    // The node after the last

            int[] open = { 10, 11, 20 };
            Assert.Equal(-1, BusLanePass.NodeAt(open, -1));
            Assert.Equal(20, BusLanePass.NodeAt(open, 2));
            Assert.Equal(-1, BusLanePass.NodeAt(open, 3));
            Assert.Equal(-1, BusLanePass.NodeAt(null, 0));
        }

        [Fact]
        public void ABusLaneTakesFourOffTheSpeedAtItsNodeAsTheGameDoes()
        {
            // 1.6.0 §1.9.6 item 4: a street of a bus lane at the start: limit 10 → 6 m/s, so 100 m take 16.7 s, not 10 s.
            var busStart = new RouteEdge(1, 100.0, 10.0, 1.0, 2);
            var carStart = new RouteEdge(1, 100.0, 10.0, 1.0, 0);

            Assert.Equal(100.0 / 6.0, LineTimeLosses.EdgeTime(busStart, 1.0), 6);
            Assert.Equal(10.0, LineTimeLosses.EdgeTime(carStart, 1.0), 6);
        }
    }
}
