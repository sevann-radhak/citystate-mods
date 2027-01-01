using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>
    /// 1.6.0 §1.9.7 (part 1C): the old traffic of bus-lane edges the game does not measure again (street 150 of San Donato: 255 m, limit 18,
    /// congestion 0.2, both nodes commute 2 → 237 s frozen), the cards that judge only the live traffic, and the rule that waits for 20 passes.
    /// </summary>
    public class FrozenTrafficTests
    {
        private const int BusStreet = 150;
        private const int CarStreet = 2;

        /// <summary>Street 150 as the game had it: a bus lane whose last reading (0.2) was taken before the change.</summary>
        private static readonly RouteEdge Frozen = new(BusStreet, 255.0, 18.0, 0.2, 2, 2);

        private static RoadSnapshot Street(int index, float length, bool busLane) => new()
        {
            Index = index, Start = new MapPoint(0f, 0f, 0f), Mid = new MapPoint(length / 2f, 0f, 0f), End = new MapPoint(length, 0f, 0f),
            LengthMeters = length, CarLanes = 2, HasBusLane = busLane, Flow = 0.6f, Volume = 1f,
        };

        internal static TransitLine Line(LineTimeLoss loss, float gameSpeed) => new()
        {
            Id = 5, Number = 2, Points = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(1000f, 0f, 0f) },
            Stats = new TransitLineStats { LineId = 5, Users = 100, Assigned = 4, Optimal = 4, Stops = 2, LengthMeters = 1000f, Speed = gameSpeed },
            Loss = loss,
        };

        private static readonly RoadSnapshot[] Roads = { Street(BusStreet, 255f, true), Street(CarStreet, 3000f, false) };

        private static TransitAdviceResult Evaluate(LineTimeLoss loss, float gameSpeed, int passes = 20, IReadOnlyList<MissedBusLane> missed = null)
        {
            LineTimeLoss withMissed = missed == null ? loss : loss with { Missed = missed.ToList() };
            return TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = Roads, Lines = new[] { Line(withMissed, gameSpeed) }, CongestionPasses = passes });
        }

        private static Advice Card(TransitAdviceResult r, string suffix) => r.Cards.SingleOrDefault(c => c.Id.EndsWith("|" + suffix, System.StringComparison.Ordinal));

        // 1. The case of street 150 (§1.9.7 test 1).
        [Fact]
        public void AFrozenBusLaneEdgeLosesItsWholeJamAsOldTraffic()
        {
            LineTimeLoss loss = LineTimeLosses.Of(new[] { Frozen });

            Assert.Equal(237.0, loss.FrozenLost, 0);
            Assert.Equal(237.0, loss.RealTime - loss.FreeTime, 0);
        }

        // 2. Same edge with congestion 1: nothing frozen. A bus lane edge that takes a car lane at the end: live loss, not frozen (§1.9.7 test 2).
        [Fact]
        public void AnEdgeWithoutJamOrNotEndingOnABusLaneIsNotFrozen()
        {
            Assert.Equal(0.0, LineTimeLosses.Of(new[] { new RouteEdge(BusStreet, 255.0, 18.0, 1.0, 2, 2) }).FrozenLost, 6);

            LineTimeLoss toCar = LineTimeLosses.Of(new[] { new RouteEdge(BusStreet, 255.0, 18.0, 0.2, 2, 0) });
            Assert.Equal(0.0, toCar.FrozenLost, 6);
            Assert.True(toCar.Roads.Single().Lost > 200.0);   // It still costs time: it is live
            Assert.Equal(toCar.Roads.Single().Lost, toCar.Roads.Single().LiveLost, 6);
        }

        // 3. A line slow only by old traffic: the frozen card, and no slow card (§1.9.7 test 3). Line 2 real: 1.255 s, 237 s frozen.
        [Fact]
        public void ALineSlowOnlyByOldTrafficGetsTheFrozenCardAndNoSlowCard()
        {
            LineTimeLoss loss = LineTimeLosses.Of(new[] { Frozen, new RouteEdge(CarStreet, 10000.0, 10.0, 1.0, 0, 0) });

            TransitAdviceResult r = Evaluate(loss, gameSpeed: 0.7f);

            Advice frozen = Card(r, "frozen");
            Assert.NotNull(frozen);
            Assert.Equal(Severity.Warning, frozen.Severity);   // 237 s ≥ 120 s
            Assert.Equal(BusAdviceKeys.FrozenTitle, frozen.TitleKey);
            Assert.Equal(CardMapAction.LossStreets, frozen.MapAction);
            Assert.Contains(r.LossRoads[frozen.Id], m => m.RoadIndex == BusStreet);
            Assert.Null(Card(r, "slow"));
        }

        // 4. A slow line with old traffic and a live jam (§1.9.7 test 4): slow at the live speed, without the frozen street in its marks, and frozen too.
        [Fact]
        public void ASlowLineWithOldAndLiveTrafficMarksOnlyTheLiveStreetAndAlsoGetsFrozen()
        {
            LineTimeLoss loss = LineTimeLosses.Of(new[] { Frozen, new RouteEdge(CarStreet, 3000.0, 10.0, 0.3, 0, 0) });

            TransitAdviceResult r = Evaluate(loss, gameSpeed: 0.3f);

            Advice slow = Card(r, "slow");
            Assert.NotNull(slow);
            Assert.Equal(Severity.Warning, slow.Severity);
            Assert.NotNull(Card(r, "frozen"));
            Assert.Equal(new[] { CarStreet }, r.LossRoads[slow.Id].Select(m => m.RoadIndex).ToArray());
            Assert.Equal(BusAdviceKeys.SlowLossNoteNoLane, slow.NoteKey);
            Assert.Equal(BusAdviceKeys.SlowFix, slow.FixKey);
            Assert.Equal(56, (int)slow.Args[5]);   // 700 s of live loss on street 2 over 1.255 s of real time: 56 %, the frozen 237 s are not in it
        }

        // 5. Only a street that has a bus lane loses live time (rule 4): the card says the lanes are there, and never asks for a bus lane.
        [Fact]
        public void AStreetWithABusLaneThatLosesTimeGetsTheHasLaneFixNeverTheBuildOne()
        {
            LineTimeLoss loss = LineTimeLosses.Of(new[] { new RouteEdge(BusStreet, 3000.0, 10.0, 0.3, 0, 0) });

            TransitAdviceResult r = Evaluate(loss, gameSpeed: 0.3f);

            Advice slow = Card(r, "slow");
            Assert.NotNull(slow);
            Assert.Equal(BusAdviceKeys.SlowFixHasLane, slow.FixKey);
            Assert.Equal(BusAdviceKeys.SlowLossNote, slow.NoteKey);
        }

        // 6. Only streets whose missed bus lane the M1 card explains lose time (rule 5): no slow card.
        [Fact]
        public void OnlyMissedStreetsLosingTimeGiveNoSlowCard()
        {
            LineTimeLoss loss = LineTimeLosses.Of(new[] { new RouteEdge(BusStreet, 3000.0, 10.0, 0.3, 0, 0) });
            var missed = new[] { new MissedBusLane(BusStreet, 3000.0, 700.0, -1, MissedLaneReason.OldRoute) };

            TransitAdviceResult r = Evaluate(loss, gameSpeed: 0.3f, missed: missed);

            Assert.Null(Card(r, "slow"));
        }

        // Rule 5 holds only for the streets the M1 card explains: "Other" has no card, so the slow line still shows.
        [Theory]
        [InlineData(MissedLaneReason.Other, 700.0)]
        [InlineData(MissedLaneReason.OldRoute, 10.0)]
        public void AMissedStreetWithoutItsOwnCardStillGivesTheSlowCard(MissedLaneReason reason, double lost)
        {
            LineTimeLoss loss = LineTimeLosses.Of(new[] { new RouteEdge(BusStreet, 3000.0, 10.0, 0.3, 0, 0) });

            TransitAdviceResult r = Evaluate(loss, gameSpeed: 0.3f, missed: new[] { new MissedBusLane(BusStreet, 3000.0, lost, -1, reason) });

            Assert.Null(Card(r, "missedLane"));
            Assert.Equal(BusAdviceKeys.SlowFixHasLane, Card(r, "slow").FixKey);
        }

        // §1.7 test 10: the left-turn note goes with the advice to build a bus lane, never with streets that already have one.
        [Theory]
        [InlineData(CarStreet, true)]
        [InlineData(BusStreet, false)]
        public void TheLeftTurnNoteGoesOnlyWithStreetsWithoutABusLane(int street, bool note)
        {
            LineTimeLoss loss = LineTimeLosses.Of(new[] { new RouteEdge(street, 3000.0, 10.0, 0.3, 0, 0) }) with { LeftTurnRoads = new[] { street } };

            Advice slow = Card(Evaluate(loss, gameSpeed: 0.3f), "slow");

            Assert.Equal(note, slow.FixAfter != null && slow.FixAfter.Any(t => t.Key == BusAdviceKeys.MissedLeftTurn));
        }

        // 7. The rule of 20 passes (§1.9.7 test 7): slow waits, frozen does not.
        [Fact]
        public void SlowWaitsForTwentyPassesButFrozenDoesNot()
        {
            LineTimeLoss loss = LineTimeLosses.Of(new[] { Frozen, new RouteEdge(CarStreet, 3000.0, 10.0, 0.3, 0, 0) });

            TransitAdviceResult before = Evaluate(loss, gameSpeed: 0.3f, passes: 19);
            TransitAdviceResult after = Evaluate(loss, gameSpeed: 0.3f, passes: 20);

            Assert.NotNull(Card(before, "frozen"));
            Assert.Null(Card(before, "slow"));
            Assert.NotNull(Card(after, "slow"));
        }

        // Frozen thresholds (rule 1): from 30 s, a warning from 120 s.
        [Fact]
        public void TheFrozenCardStartsAt30SecondsAndWarnsAt120()
        {
            LineTimeLoss small = LineTimeLosses.Of(new[] { new RouteEdge(BusStreet, 20.0, 10.0, 0.2, 2, 2) });
            Assert.Null(Card(Evaluate(small, 0.7f, passes: 0), "frozen"));

            LineTimeLoss medium = LineTimeLosses.Of(new[] { new RouteEdge(BusStreet, 100.0, 10.0, 0.2, 2, 2) });
            Advice info = Card(Evaluate(medium, 0.7f, passes: 0), "frozen");
            Assert.NotNull(info);
            Assert.Equal(Severity.Info, info.Severity);
        }

        // 8. The notices of the list (§1.9.7 test 8).
        [Fact]
        public void WarmingUpShowsReadingAndNeverNoProblems()
        {
            ProblemsNoticeRows warm = ProblemsNotice.Of(warmingUp: true, trafficSettling: false, cards: 0);
            Assert.True(warm.Reading);
            Assert.False(warm.NoProblems);

            Assert.True(ProblemsNotice.Of(warmingUp: true, trafficSettling: true, cards: 2).Reading);
        }

        [Fact]
        public void UnmeasuredTrafficShowsTheTrafficNoticeWithOrWithoutCards()
        {
            ProblemsNoticeRows bare = ProblemsNotice.Of(warmingUp: false, trafficSettling: true, cards: 0);
            Assert.True(bare.Traffic);
            Assert.False(bare.NoProblems);

            ProblemsNoticeRows withCards = ProblemsNotice.Of(warmingUp: false, trafficSettling: true, cards: 3);
            Assert.True(withCards.Traffic);
            Assert.False(withCards.Reading);
        }

        [Fact]
        public void TheRestWithoutCardsSaysNoProblems()
        {
            ProblemsNoticeRows none = ProblemsNotice.Of(warmingUp: false, trafficSettling: false, cards: 0);
            Assert.True(none.NoProblems);
            Assert.False(none.Reading);
            Assert.False(none.Traffic);

            Assert.False(ProblemsNotice.Of(warmingUp: false, trafficSettling: false, cards: 1).NoProblems);
        }
    }
}
