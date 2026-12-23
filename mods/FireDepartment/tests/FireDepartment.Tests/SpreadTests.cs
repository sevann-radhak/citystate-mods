using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class SpreadTests
    {
        private static Spread.Neighbour N(int lot, double gap)
        {
            return new Spread.Neighbour(lot, gap);
        }

        [Fact]
        public void Chance_is_035_for_a_factory_and_025_otherwise()
        {
            Assert.Equal(0.35, Spread.Chance(BuildingKind.Factory), 12);
            Assert.Equal(0.25, Spread.Chance(BuildingKind.Home), 12);
            Assert.Equal(0.25, Spread.Chance(BuildingKind.Shop), 12);
            Assert.Equal(0.25, Spread.Chance(BuildingKind.Office), 12);
        }

        [Fact]
        public void Limits_are_6_metres_and_3_buildings()
        {
            Assert.Equal(6.0, Spread.MaxGap);
            Assert.Equal(3, Spread.MaxChain);
            Assert.Equal(0.6, Spread.CheckShare);
        }

        [Fact]
        public void No_neighbours_gives_minus_one_without_a_draw()
        {
            var dice = new FixedDice(0.0);
            Assert.Equal(-1, Spread.Pick(new List<Spread.Neighbour>(), BuildingKind.Home, 1, dice));
            Assert.Equal(0, dice.Calls);
        }

        [Fact]
        public void Null_neighbours_gives_minus_one_without_a_draw()
        {
            var dice = new FixedDice(0.0);
            Assert.Equal(-1, Spread.Pick(null, BuildingKind.Home, 1, dice));
            Assert.Equal(0, dice.Calls);
        }

        [Fact]
        public void A_chain_of_three_stops_without_a_draw()
        {
            var dice = new FixedDice(0.0);
            var list = new List<Spread.Neighbour> { N(5, 1.0) };
            Assert.Equal(-1, Spread.Pick(list, BuildingKind.Factory, 3, dice));
            Assert.Equal(0, dice.Calls);
        }

        [Fact]
        public void A_chain_of_two_can_still_spread()
        {
            var dice = new FixedDice(0.0);
            var list = new List<Spread.Neighbour> { N(5, 1.0) };
            Assert.Equal(5, Spread.Pick(list, BuildingKind.Home, 2, dice));
        }

        [Fact]
        public void Gaps_outside_0_to_6_are_not_in_reach_and_use_no_draw()
        {
            var dice = new FixedDice(0.0);
            var list = new List<Spread.Neighbour>
            {
                N(1, 6.01),
                N(2, -0.5),
                N(3, double.PositiveInfinity),
                N(4, double.NegativeInfinity),
            };
            Assert.Equal(-1, Spread.Pick(list, BuildingKind.Home, 1, dice));
            Assert.Equal(0, dice.Calls);
        }

        [Fact]
        public void Gap_of_0_and_6_are_in_reach()
        {
            var zero = new List<Spread.Neighbour> { N(7, 0.0) };
            Assert.Equal(7, Spread.Pick(zero, BuildingKind.Home, 1, new FixedDice(0.0)));

            var six = new List<Spread.Neighbour> { N(8, 6.0) };
            Assert.Equal(8, Spread.Pick(six, BuildingKind.Home, 1, new FixedDice(0.0)));
        }

        [Fact]
        public void Nan_gaps_are_ignored()
        {
            var dice = new FixedDice(0.0);
            var list = new List<Spread.Neighbour> { N(1, double.NaN), N(2, 5.0) };
            Assert.Equal(2, Spread.Pick(list, BuildingKind.Home, 1, dice));

            var onlyNan = new FixedDice(0.0);
            var nanList = new List<Spread.Neighbour> { N(1, double.NaN) };
            Assert.Equal(-1, Spread.Pick(nanList, BuildingKind.Home, 1, onlyNan));
            Assert.Equal(0, onlyNan.Calls);
        }

        [Fact]
        public void Nearest_neighbour_is_picked()
        {
            var list = new List<Spread.Neighbour> { N(5, 3.0), N(7, 1.0), N(9, 4.0) };
            Assert.Equal(7, Spread.Pick(list, BuildingKind.Home, 1, new FixedDice(0.0)));
        }

        [Fact]
        public void Equal_gaps_pick_the_lower_lot()
        {
            var list = new List<Spread.Neighbour> { N(9, 2.0), N(4, 2.0), N(6, 2.5) };
            Assert.Equal(4, Spread.Pick(list, BuildingKind.Home, 1, new FixedDice(0.0)));
        }

        [Fact]
        public void A_draw_below_the_chance_gives_the_lot_and_one_draw_is_used()
        {
            var dice = new FixedDice(0.24);
            var list = new List<Spread.Neighbour> { N(5, 1.0) };
            Assert.Equal(5, Spread.Pick(list, BuildingKind.Home, 1, dice));
            Assert.Equal(1, dice.Calls);
        }

        [Fact]
        public void A_draw_at_or_above_the_chance_gives_minus_one()
        {
            var list = new List<Spread.Neighbour> { N(5, 1.0) };
            Assert.Equal(-1, Spread.Pick(list, BuildingKind.Home, 1, new FixedDice(0.25)));
            Assert.Equal(-1, Spread.Pick(list, BuildingKind.Shop, 1, new FixedDice(0.99)));
        }

        [Fact]
        public void A_factory_spreads_with_draws_below_0_35()
        {
            var list = new List<Spread.Neighbour> { N(5, 1.0) };
            Assert.Equal(5, Spread.Pick(list, BuildingKind.Factory, 1, new FixedDice(0.34)));
            Assert.Equal(-1, Spread.Pick(list, BuildingKind.Factory, 1, new FixedDice(0.35)));
        }
    }
}
