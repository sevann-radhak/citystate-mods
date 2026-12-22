using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 §1.4 (parte 1B): the bus lane card of an Exit or Entry cause acts on its junction; OldRoute keeps its streets.</summary>
    public class JunctionCardTests
    {
        private static RoadSnapshot Street(int index, float length, bool busLane) => new()
        {
            Index = index, Start = new MapPoint(0f, 0f, 0f), Mid = new MapPoint(length / 2f, 0f, 0f), End = new MapPoint(length, 0f, 0f),
            LengthMeters = length, CarLanes = 2, HasBusLane = busLane, Flow = 0.6f, Volume = 1f,
        };

        private static TransitLine Line(params MissedBusLane[] missed) => new()
        {
            Id = 5, Number = 2, Points = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(1000f, 0f, 0f) },
            Stats = new TransitLineStats { LineId = 5, Users = 100, Assigned = 4, Optimal = 4, Stops = 2, LengthMeters = 1000f, Speed = 0.4f },
            Loss = LineTimeLosses.Of(new[] { new RouteEdge(163, 347.0, 16.0, 0.1, 0), new RouteEdge(243, 100.0, 16.0, 1.0, 0) }) with { Missed = missed },
        };

        private static readonly RoadSnapshot[] Roads = { Street(163, 347f, true), Street(243, 100f, false) };

        private static readonly MapPoint Junction = new(170f, 0f, 20f);

        [Fact]
        public void AnExitCardWithAJunctionMarksTheJunctionAndKeepsTheStreets()
        {
            var input = new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line(new MissedBusLane(163, 347.0, 330.0, 243, MissedLaneReason.Exit, Junction)) } };

            TransitAdviceResult r = TransitAdvisor.Evaluate(input);

            Advice card = r.Cards.Single(c => c.TitleKey == BusAdviceKeys.MissedTitle);
            Assert.Equal(CardMapAction.Junction, card.MapAction);
            Assert.Equal(5, card.LineId);
            Assert.Single(card.Places);
            Assert.Equal(PlaceKind.Junction, card.KindOfPlace(0));
            Assert.Equal(170f, card.Places[0].X);
            Assert.Equal(20f, card.Places[0].Z);
            Assert.Equal(170f, card.Target.X);
            Assert.Contains(r.LossRoads[card.Id], m => m.RoadIndex == 163 && m.Severity == Severity.Warning);
            Assert.Contains(r.LossRoads[card.Id], m => m.RoadIndex == 243 && m.Severity == Severity.Info);
        }

        [Fact]
        public void AnEntryCardWithAJunctionMarksTheJunction()
        {
            var input = new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line(new MissedBusLane(163, 347.0, 330.0, 243, MissedLaneReason.Entry, Junction)) } };

            Advice card = TransitAdvisor.Evaluate(input).Cards.Single(c => c.TitleKey == BusAdviceKeys.MissedTitle);

            Assert.Equal(CardMapAction.Junction, card.MapAction);
            Assert.Equal(170f, card.Places[0].X);
        }

        [Fact]
        public void AnOldRouteCardKeepsItsStreetsEvenWhenItHasAJunction()
        {
            var input = new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line(new MissedBusLane(163, 347.0, 330.0, 243, MissedLaneReason.OldRoute, Junction)) } };

            TransitAdviceResult r = TransitAdvisor.Evaluate(input);

            Advice card = r.Cards.Single(c => c.TitleKey == BusAdviceKeys.MissedTitle);
            Assert.Equal(CardMapAction.LossStreets, card.MapAction);
            Assert.Contains(r.LossRoads[card.Id], m => m.RoadIndex == 163);
        }

        [Fact]
        public void AnExitCardWithoutAJunctionStillMarksItsStreets()
        {
            var input = new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line(new MissedBusLane(163, 347.0, 330.0, 243, MissedLaneReason.Exit)) } };

            Advice card = TransitAdvisor.Evaluate(input).Cards.Single(c => c.TitleKey == BusAdviceKeys.MissedTitle);

            Assert.Equal(CardMapAction.LossStreets, card.MapAction);
        }

        [Fact]
        public void TheSameJunctionPassedTwiceIsNotAnotherJunction()
        {
            var there = new MissedBusLane(163, 347.0, 330.0, 243, MissedLaneReason.Exit, Junction);
            var again = new MissedBusLane(163, 347.0, 100.0, 243, MissedLaneReason.Exit, Junction);
            var other = new MissedBusLane(243, 100.0, 50.0, 163, MissedLaneReason.Exit, new MapPoint(900f, 0f, 0f));

            Advice same = TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line(there, again) } }).Cards.Single(c => c.TitleKey == BusAdviceKeys.MissedTitle);
            Advice two = TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line(there, again, other) } }).Cards.Single(c => c.TitleKey == BusAdviceKeys.MissedTitle);

            Assert.Null(same.FixAfter);
            Assert.Equal(1, two.Args[4]);
        }

        private static TransitLine LineOfLength(float length) => new()
        {
            Id = 5, Number = 2, Points = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(1000f, 0f, 0f) },
            Stats = new TransitLineStats { LineId = 5, Users = 100, Assigned = 4, Optimal = 4, Stops = 2, LengthMeters = length, Speed = 0.4f },
        };

        [Fact]
        public void ALineThatChangedItsRouteIsSettlingUntilItIsStable()
        {
            TransitAdviceResult first = TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { LineOfLength(1000f) } });

            TransitAdviceResult changed = TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { LineOfLength(1200f) }, State = first.State });
            TransitAdviceResult next = TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { LineOfLength(1200f) }, State = changed.State });
            TransitAdviceResult stable = TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { LineOfLength(1200f) }, State = next.State });

            Assert.Contains(5, changed.SettlingLines);
            Assert.Contains(5, next.SettlingLines);
            Assert.DoesNotContain(5, stable.SettlingLines);
        }
    }
}
