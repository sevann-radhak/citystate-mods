using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.5.0 P4: the bus lane corridor. The planner (pure), the route's street table, and the card.</summary>
    public class BusCorridorTests
    {
        /// <summary>A route of the given real and free seconds, with its streets.</summary>
        private static LineTimeLoss Route(double real, double free, params RouteRoad[] roads) =>
            new(real, free, Array.Empty<RoadLoss>()) { Roads = roads };

        /// <summary>A street of a route with no bus lane: its metres, real and free seconds, and the seconds as a bus lane.</summary>
        private static RouteRoad Road(int road, double meters, double real, double free, double busLaneTime) =>
            new(road, meters, real, free, Math.Max(real - free, 0.0), 0.0, busLaneTime);

        [Fact]
        public void AStreetUsedByTwoLinesIsCountedOnceWithTheGainOfBoth()
        {
            LineTimeLoss one = Route(100.0, 40.0, Road(10, 500.0, 60.0, 20.0, 30.0), Road(11, 300.0, 40.0, 20.0, 15.0));
            LineTimeLoss two = Route(80.0, 30.0, Road(10, 500.0, 60.0, 20.0, 30.0), Road(12, 200.0, 20.0, 10.0, 8.0));

            BusCorridorPlan plan = BusCorridorPlanner.Plan(new[] { new CorridorLine(1, one), new CorridorLine(2, two) });

            // Street 10 saves 30 s for each line: 60 s in all. It alone brings both lines over 60 %, so the plan stops there.
            Assert.Equal(new[] { 10 }, plan.Roads.Select(r => r.Road).ToArray());
            Assert.Equal(new[] { 1, 2 }, plan.Roads[0].Lines.ToArray());
            Assert.Equal(60.0, plan.Roads[0].Gain, 6);
            Assert.Equal(500.0, plan.Meters, 6);
            Assert.Equal(1, plan.SharedRoads);
        }

        [Fact]
        public void PredictedSpeedsAreFreeOverRealBeforeAndAfterThePlan()
        {
            LineTimeLoss one = Route(100.0, 40.0, Road(10, 500.0, 60.0, 20.0, 30.0), Road(11, 300.0, 40.0, 20.0, 15.0));
            LineTimeLoss two = Route(80.0, 30.0, Road(10, 500.0, 60.0, 20.0, 30.0), Road(12, 200.0, 20.0, 10.0, 8.0));

            BusCorridorPlan plan = BusCorridorPlanner.Plan(new[] { new CorridorLine(1, one), new CorridorLine(2, two) });

            // Line 1: real 100 - 60 + 30 = 70, free 40 - 20 + 30 = 50. Line 2: real 80 - 60 + 30 = 50, free 30 - 20 + 30 = 40.
            CorridorLineSpeed first = plan.Lines[0];
            CorridorLineSpeed second = plan.Lines[1];
            Assert.Equal(1, first.Number);
            Assert.Equal(0.40, first.Before, 6);
            Assert.Equal(50.0 / 70.0, first.After, 6);
            Assert.Equal(2, second.Number);
            Assert.Equal(30.0 / 80.0, second.Before, 6);
            Assert.Equal(40.0 / 50.0, second.After, 6);
        }

        [Fact]
        public void TheRoadLengthsGiveTheCostOfAStreet()
        {
            LineTimeLoss one = Route(100.0, 40.0, Road(10, 500.0, 60.0, 20.0, 30.0), Road(11, 300.0, 40.0, 20.0, 15.0));
            LineTimeLoss two = Route(80.0, 30.0, Road(10, 500.0, 60.0, 20.0, 30.0), Road(12, 200.0, 20.0, 10.0, 8.0));

            BusCorridorPlan plan = BusCorridorPlanner.Plan(
                new[] { new CorridorLine(1, one), new CorridorLine(2, two) },
                new Dictionary<int, double> { [10] = 1000.0 });

            // Per metre, street 11 (300 m, 25 s saved) now beats street 10 (1000 m, 60 s): both are chosen, and the cost is 1300 m.
            Assert.Equal(new[] { 11, 10 }, plan.Roads.Select(r => r.Road).ToArray());
            Assert.Equal(1300.0, plan.Meters, 6);   // the whole roads, not the metres on the route
        }

        [Fact]
        public void TheStreetsAreAddedUntilTwelveAreChosen()
        {
            // 20 identical streets: 10 s real, 1 s free, 4 s as a bus lane (6 s saved each). Twelve of them leave the line at 44 %.
            RouteRoad[] roads = Enumerable.Range(1, 20).Select(i => Road(i, 100.0, 10.0, 1.0, 4.0)).ToArray();

            BusCorridorPlan plan = BusCorridorPlanner.Plan(new[] { new CorridorLine(1, Route(200.0, 20.0, roads)) });

            Assert.Equal(BusCorridorPlanner.MaxRoads, plan.Roads.Count);
            Assert.Equal(Enumerable.Range(1, 12).ToArray(), plan.Roads.Select(r => r.Road).ToArray());   // equal gains: the lower index first
            Assert.Equal(56.0 / 128.0, plan.Lines[0].After, 6);                                           // real 200 - 72, free 20 + 36
        }

        [Fact]
        public void AStreetThatSavesLessThanTwoPercentOfTheLostTimeEndsThePlan()
        {
            // Street 1 saves 89 s but is long (gain per metre 0.089); street 2 saves 0.5 s per metre: it is tried first and is too small.
            LineTimeLoss line = Route(102.0, 11.0, Road(1, 1000.0, 100.0, 10.0, 11.0), Road(2, 1.0, 2.0, 1.0, 1.5));

            BusCorridorPlan plan = BusCorridorPlanner.Plan(new[] { new CorridorLine(1, line) });

            Assert.Empty(plan.Roads);
            Assert.Equal(11.0 / 102.0, plan.Lines[0].Before, 6);
            Assert.Equal(11.0 / 102.0, plan.Lines[0].After, 6);
        }

        [Fact]
        public void StreetsThatAreBusLanesAlreadyOrLoseNothingAreSkipped()
        {
            var busLaneAlready = new RouteRoad(1, 100.0, 10.0, 5.0, 5.0, 100.0, 6.0);   // every metre is a bus lane
            RouteRoad noLoss = Road(2, 100.0, 10.0, 10.0, 9.0);
            RouteRoad slow = Road(3, 100.0, 10.0, 2.0, 5.0);

            BusCorridorPlan plan = BusCorridorPlanner.Plan(new[] { new CorridorLine(1, Route(30.0, 17.0, busLaneAlready, noLoss, slow)) });

            Assert.Equal(new[] { 3 }, plan.Roads.Select(r => r.Road).ToArray());
        }

        [Fact]
        public void LinesWithoutARouteAreLeftOut()
        {
            BusCorridorPlan plan = BusCorridorPlanner.Plan(new[] { new CorridorLine(3, LineTimeLoss.None), new CorridorLine(4, null) });

            Assert.Empty(plan.Roads);
            Assert.Empty(plan.Lines);
            Assert.Equal(0, plan.SharedRoads);
        }

        [Fact]
        public void TheRouteKeepsEveryStreetWithItsTimes()
        {
            var edges = new[]
            {
                new RouteEdge(3, 200.0, 25.0, 0.2, 0),   // real 40, free 8, as a bus lane 200 / 21
                new RouteEdge(1, 100.0, 50.0, 0.5, 0),   // real 4, free 2, as a bus lane 100 / 46
                new RouteEdge(2, 100.0, 50.0, 1.0, 2),   // on a bus lane: no loss, 100 m of bus lane
            };

            LineTimeLoss loss = LineTimeLosses.Of(edges);

            Assert.Equal(new[] { 1, 2, 3 }, loss.Roads.Select(r => r.Road).ToArray());
            RouteRoad three = loss.Roads.Single(r => r.Road == 3);
            Assert.Equal(200.0, three.Meters, 6);
            Assert.Equal(40.0, three.RealTime, 6);
            Assert.Equal(8.0, three.FreeTime, 6);
            Assert.Equal(32.0, three.Lost, 6);
            Assert.Equal(200.0 / 21.0, three.BusLaneTime, 6);
            Assert.Equal(100.0, loss.Roads.Single(r => r.Road == 2).BusLaneMeters, 6);
            Assert.Equal(0.0, loss.Roads.Single(r => r.Road == 2).Lost, 6);
            Assert.Equal(new[] { 3, 1 }, loss.Top.Select(t => t.Road).ToArray());   // Top keeps its order
        }

        private static RoadSnapshot Street(int index, float length, int lanes) => new()
        {
            Index = index, Start = new MapPoint(0f, 0f, 0f), Mid = new MapPoint(length / 2f, 0f, 0f), End = new MapPoint(length, 0f, 0f),
            LengthMeters = length, CarLanes = lanes, Flow = 0.2f, Volume = 1f,
        };

        private static TransitAdviceResult EvaluateTwice(IReadOnlyList<RoadSnapshot> roads, TransitLine line)
        {
            var input = new TransitAdviceInput { Roads = roads, Lines = new[] { line }, CongestionPasses = 20 };
            TransitAdviceResult first = TransitAdvisor.Evaluate(input);
            return TransitAdvisor.Evaluate(input with { State = first.State });
        }

        private static TransitLine SlowLine(double speed, params RouteEdge[] edges) => new()
        {
            Id = 1, Number = 2, Points = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(2000f, 0f, 0f) },
            Stats = new TransitLineStats { LineId = 1, Users = 100, Assigned = 4, Optimal = 4, Stops = 2, LengthMeters = 2000f, Speed = (float)speed },
            Loss = LineTimeLosses.Of(edges),
        };

        [Fact]
        public void TheCorridorWaitsUntilTheLineIsSlowForLong()
        {
            TransitLine slowLine = SlowLine(0.2f, new RouteEdge(3, 200.0, 25.0, 0.2, 0), new RouteEdge(1, 100.0, 50.0, 0.5, 0));
            TransitLine fineLine = SlowLine(0.95f, new RouteEdge(3, 200.0, 5.0, 1.0, 0), new RouteEdge(1, 100.0, 25.0, 1.0, 0));
            TransitAdviceResult At(double seconds, TransitLine line, TransitAdviceState state) => TransitAdvisor.Evaluate(new TransitAdviceInput
            {
                Roads = new[] { Street(3, 200f, 2), Street(1, 100f, 1) }, Lines = new[] { line }, CongestionPasses = 20,
                GameSeconds = seconds, State = state,
            });
            bool Shown(TransitAdviceResult r) => r.Cards.Any(c => c.Id == TransitAdvisor.CorridorCardId);

            TransitAdviceResult slow = At(10, slowLine, At(0, fineLine, null).State);
            Assert.False(Shown(slow));
            Assert.False(Shown(At(189, slowLine, slow.State)));
            Assert.True(Shown(At(190, slowLine, slow.State)));
        }

        [Fact]
        public void ASlowLineGetsTheCorridorCardWithItsStreetMarked()
        {
            TransitLine line = SlowLine(0.2f, new RouteEdge(3, 200.0, 25.0, 0.2, 0), new RouteEdge(1, 100.0, 50.0, 0.5, 0));

            TransitAdviceResult r = EvaluateTwice(new[] { Street(3, 200f, 2), Street(1, 100f, 1) }, line);

            Advice card = r.Cards.Single(c => c.Id == TransitAdvisor.CorridorCardId);
            Assert.Equal(BusAdviceKeys.CorridorTitle, card.TitleKey);
            Assert.Equal(BusAdviceKeys.CorridorCause, card.CauseKey);
            Assert.Equal(BusAdviceKeys.CorridorNote, card.NoteKey);
            Assert.Equal(CardMapAction.CorridorStreets, card.MapAction);
            Assert.Equal(Severity.Info, card.Severity);
            Assert.Equal(AdviceDomain.Transit, card.Domain);
            // Street 3 alone takes the line from about 23 % to about 85 %: one street, marked, and the plan stops there.
            Assert.Equal(1, (int)card.Args[0]);
            Assert.Equal(200, (int)card.Args[1]);
            Assert.Equal(0, (int)card.Args[2]);
            Assert.Single(card.Places);
            Assert.Equal(new[] { 3 }, r.LossRoads[card.Id].Select(m => m.RoadIndex).ToArray());
        }

        // 1.6.0 §3.8: a follow-up is born from the corridor card only on the lines that use one of its streets.
        [Fact]
        public void TheCorridorNamesOnlyTheLinesOfItsStreets()
        {
            TransitLine slow = SlowLine(0.2f, new RouteEdge(3, 200.0, 25.0, 0.2, 0), new RouteEdge(1, 100.0, 50.0, 0.5, 0));
            TransitLine other = SlowLine(1f, new RouteEdge(8, 200.0, 25.0, 1.0, 0)) with { Id = 9, Number = 1 };
            var input = new TransitAdviceInput { Roads = new[] { Street(3, 200f, 2), Street(1, 100f, 1), Street(8, 200f, 1) }, Lines = new[] { other, slow }, CongestionPasses = 20 };
            TransitAdviceResult r = TransitAdvisor.Evaluate(input with { State = TransitAdvisor.Evaluate(input).State });

            Assert.Contains(r.Cards, c => c.Id == TransitAdvisor.CorridorCardId);
            Assert.Equal(new[] { 1 }, r.CorridorLines);
        }

        [Fact]
        public void TheSlowLineCardSaysHowMuchOfItsRouteIsBusLane()
        {
            TransitLine line = SlowLine(0.2f, new RouteEdge(3, 200.0, 25.0, 0.2, 0), new RouteEdge(1, 100.0, 50.0, 1.0, 2));

            TransitAdviceResult r = EvaluateTwice(new[] { Street(3, 200f, 2), Street(1, 100f, 1) }, line);

            Advice slow = r.Cards.Single(c => c.Id.EndsWith("|slow", StringComparison.Ordinal));
            Assert.Equal(BusAdviceKeys.SlowLossNoteNoLane, slow.NoteKey);   // 1.6.0 §1.9.2 rule 3: the worst street has no bus lane
            Assert.Equal(100, (int)slow.Args[7]);   // Bus lane now: 100 of 300 m
            Assert.Equal(300, (int)slow.Args[8]);
        }

        [Fact]
        public void AFastLineGetsNoCorridorCard()
        {
            TransitLine line = SlowLine(1f, new RouteEdge(3, 200.0, 25.0, 1.0, 0));   // no congestion: nothing lost

            TransitAdviceResult r = EvaluateTwice(new[] { Street(3, 200f, 2) }, line);

            Assert.DoesNotContain(r.Cards, c => c.Id == TransitAdvisor.CorridorCardId);
        }

        [Fact]
        public void TheCorridorTextsAreInEveryLanguageFile()
        {
            string[] keys =
            {
                BusAdviceKeys.CorridorTitle, BusAdviceKeys.CorridorCause, BusAdviceKeys.CorridorItem, BusAdviceKeys.CorridorNote,
                TextKeys.ActionShowCorridorStreets, BusAdviceKeys.SlowLossNote, BusAdviceKeys.SlowFix,
            };
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in keys)
                {
                    Assert.True(texts.ContainsKey(key) && texts[key].Length > 0, file + " misses " + key);
                }
            }
        }
    }
}
