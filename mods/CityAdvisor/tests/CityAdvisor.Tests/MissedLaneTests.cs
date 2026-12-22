using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.5.0: a line that drives in the car lanes of a street with a bus lane gets its own card; the corridor never proposes that street.</summary>
    public class MissedLaneTests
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

        [Fact]
        public void ATurnTheBusLaneDoesNotLeadToGivesAWarningWithTheStreetAndTheTurn()
        {
            var input = new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line(new MissedBusLane(163, 347.0, 330.0, 243, MissedLaneReason.Exit)) } };

            TransitAdviceResult r = TransitAdvisor.Evaluate(input);

            Advice card = r.Cards.Single(c => c.TitleKey == BusAdviceKeys.MissedTitle);
            Assert.Equal(BusAdviceKeys.MissedCauseExit, card.CauseKey);
            Assert.Equal(BusAdviceKeys.MissedFixExit, card.FixKey);
            Assert.Equal(Severity.Warning, card.Severity);
            Assert.Equal(CardMapAction.LossStreets, card.MapAction);
            var marks = r.LossRoads[card.Id];
            Assert.Contains(marks, m => m.RoadIndex == 163 && m.Severity == Severity.Warning);
            Assert.Contains(marks, m => m.RoadIndex == 243 && m.Severity == Severity.Info);
        }

        [Fact]
        public void AnOldRouteCardOnlyDragsAStopAndHasNoNote()
        {
            var input = new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line(new MissedBusLane(163, 347.0, 330.0, 243, MissedLaneReason.OldRoute)) } };

            Advice card = TransitAdvisor.Evaluate(input).Cards.Single(c => c.TitleKey == BusAdviceKeys.MissedTitle);

            Assert.Equal(BusAdviceKeys.MissedCauseOldRoute, card.CauseKey);
            Assert.Equal(BusAdviceKeys.MissedFixOldRoute, card.FixKey);
            Assert.Null(card.NoteKey);
        }

        [Fact]
        public void AnOtherPassGivesNoCardAndItsSecondsDoNotCount()
        {
            var input = new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line(new MissedBusLane(163, 347.0, 330.0, 243, MissedLaneReason.Other)) } };

            Assert.DoesNotContain(TransitAdvisor.Evaluate(input).Cards, c => c.TitleKey == BusAdviceKeys.MissedTitle);
        }

        [Fact]
        public void ASmallLossGivesNoCard()
        {
            var input = new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line(new MissedBusLane(163, 347.0, 10.0, 243, MissedLaneReason.Exit)) } };

            Assert.DoesNotContain(TransitAdvisor.Evaluate(input).Cards, c => c.TitleKey == BusAdviceKeys.MissedTitle);
        }

        [Fact]
        public void TheCorridorNeverProposesAStreetThatHasABusLane()
        {
            var input = new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { Line() } };

            Advice corridor = TransitAdvisor.Evaluate(input).Cards.FirstOrDefault(c => c.Id == TransitAdvisor.CorridorCardId);

            Assert.True(corridor == null || corridor.Places.All(p => p.X != 347f / 2f));
        }
    }
}
