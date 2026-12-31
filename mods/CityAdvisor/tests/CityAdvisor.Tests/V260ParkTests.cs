using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Nature;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Domain;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 part A5-A7: the park list and the park gap, with the example of the design.</summary>
    public class V260ParkTests
    {
        /// <summary>The example of the design: 375 cells, the game's score 28, the potential 46.</summary>
        private static ParkFacts Example(float gameScore = 28f)
        {
            var p = new ParkFacts
            {
                X = 0, Y = 0, Z = 0,
                Cells = 375,
                TreeShare = 0.02f,
                PathPart = 0.65f,
                Entrances = 1,
                EntrancesWanted = 2,
                DeadEnds = 1,
                Visits = 26,
                VisitsWanted = 120,
                GameScore = gameScore,
                GamePotential = 46f,
            };
            p.Have[1] = 4; p.Wanted[1] = 10;   // seats
            p.Have[2] = 3; p.Wanted[2] = 8;    // lights
            p.Have[3] = 6; p.Wanted[3] = 15;   // greenery
            p.Have[4] = 0; p.Wanted[4] = 1;    // monument
            p.Have[5] = 0; p.Wanted[5] = 1;    // water
            return p;
        }

        private static ParkCard Card(ParkFacts p) => ParkSummary.Of(new List<ParkFacts> { p }, new List<HomeHealthInput>()).Parks.Single();

        [Fact]
        public void ExampleParkScoresTwentyEightAndCanReachFortySix()
        {
            ParkCard card = Card(Example());
            Assert.InRange(card.Calculated, 28.08, 28.09);
            Assert.Equal(28, card.Score);
            Assert.Equal(46, card.CanReach);
            Assert.True(card.Exact);
            Assert.Equal(Severity.Critical, card.Level);
            Assert.Equal(2, card.Gains.Count);
        }

        [Fact]
        public void ExampleShowsTreesThenEntrances()
        {
            IReadOnlyList<ParkGain> gains = Card(Example()).Gains;
            Assert.Equal(ParkWork.Trees, gains[0].Work);
            Assert.Equal(10, gains[0].Points);
            Assert.Equal(0, gains[0].Missing);
            Assert.Equal(ParkWork.Entrances, gains[1].Work);
            Assert.Equal(5, gains[1].Points);
            Assert.Equal(1, gains[1].Missing);
        }

        [Fact]
        public void ExactDependsOnOneGamePoint()
        {
            Assert.True(Card(Example(28f)).Exact);
            ParkCard near = Card(Example(29.1f));
            Assert.False(near.Exact);
            Assert.Empty(near.Gains);
            Assert.False(Card(Example(30f)).Exact);
            Assert.Equal(28, Card(Example(30f)).Score);
        }

        [Fact]
        public void SmallParksAreNotListed()
        {
            ParkFacts small = Example();
            small.Cells = 24;
            Assert.Empty(ParkSummary.Of(new List<ParkFacts> { small }, new List<HomeHealthInput>()).Parks);
        }

        [Fact]
        public void ZeroWantedDoesNotFail()
        {
            ParkFacts p = Example();
            p.Wanted[1] = 0; p.Wanted[2] = 0; p.Wanted[3] = 0; p.Wanted[4] = 0; p.Wanted[5] = 0;
            p.EntrancesWanted = 0;
            p.VisitsWanted = 0;
            ParkCard card = Card(p);
            Assert.True(card.CanReach >= 0);
        }

        [Fact]
        public void AllZeroScoresMeanComputing()
        {
            ParkFacts p = Example(0f);
            p.GamePotential = 0;
            ParkSummary summary = ParkSummary.Of(new List<ParkFacts> { p }, new List<HomeHealthInput>());
            Assert.True(summary.Computing);
            Assert.Null(summary.Average);
            Assert.Equal(Severity.Info, summary.Parks[0].Level);
            Assert.Empty(summary.Parks[0].Gains);
        }

        [Fact]
        public void AverageWeighsByArea()
        {
            ParkFacts big = Example(28f);
            ParkFacts small = Example(28f);
            small.Cells = 50;
            small.X = 100;
            ParkSummary summary = ParkSummary.Of(new List<ParkFacts> { big, small }, new List<HomeHealthInput>());
            Assert.Equal(28, summary.Average);
        }

        [Fact]
        public void NumbersFollowPosition()
        {
            ParkFacts right = Example();
            right.X = 100;
            ParkFacts left = Example();
            left.X = 0;
            ParkSummary summary = ParkSummary.Of(new List<ParkFacts> { right, left }, new List<HomeHealthInput>());
            Assert.Same(left, summary.Parks.Single(c => c.Number == 1).Park);
        }

        [Fact]
        public void GapNeedsTwoHundredResidents()
        {
            var homes199 = new List<HomeHealthInput>
            {
                new() { X = 1000, Z = 1000, Residents = 199, ParksNature = 0 },
            };
            Assert.Null(ParkGap.Of(homes199, new List<ParkFacts>()));

            var homes200 = new List<HomeHealthInput>
            {
                new() { X = 1000, Z = 1000, Residents = 100, ParksNature = 0 },
                new() { X = 1010, Z = 1000, Residents = 100, ParksNature = 0 },
            };
            ParkGap gap = ParkGap.Of(homes200, new List<ParkFacts>());
            Assert.NotNull(gap);
            Assert.Equal(200, gap.Residents);
        }

        [Fact]
        public void HomeNearAParkIsNotAGap()
        {
            var park = Example();
            park.X = 0; park.Z = 0;
            var homes = new List<HomeHealthInput>
            {
                new() { X = 100, Z = 0, Residents = 500, ParksNature = 0 },
            };
            Assert.Null(ParkGap.Of(homes, new List<ParkFacts> { park }));
        }

        [Fact]
        public void HomeWithEnoughNatureIsNotAGap()
        {
            var homes = new List<HomeHealthInput>
            {
                new() { X = 1000, Z = 1000, Residents = 500, ParksNature = 50 },
            };
            Assert.Null(ParkGap.Of(homes, new List<ParkFacts>()));
        }

        [Fact]
        public void EmptyCityHasNoParkAndNoGap()
        {
            ParkSummary summary = ParkSummary.Of(new List<ParkFacts>(), new List<HomeHealthInput>());
            Assert.Empty(summary.Parks);
            Assert.Null(summary.Average);
            Assert.Null(summary.Gap);
        }
    }
}
