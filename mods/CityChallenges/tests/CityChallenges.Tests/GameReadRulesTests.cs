using System;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    public class GameReadRulesTests
    {
        [Theory]
        [InlineData(0, false)]
        [InlineData(-1, false)]
        [InlineData(624, false)]
        [InlineData(625, true)]
        [InlineData(626, true)]
        public void A_park_is_big_from_625_cells_of_16_square_metres(int cells, bool expected)
        {
            // 625 cells x 16 m2 = 10,000 m2, the limit of the park challenge.
            Assert.Equal(expected, GameReadRules.IsBigPark(cells));
        }

        [Theory]
        [InlineData(9999, false, false)]
        [InlineData(10000, false, true)]
        [InlineData(10000, true, false)]
        [InlineData(50000, false, true)]
        [InlineData(50000, true, false)]
        [InlineData(0, false, false)]
        public void Floor_scan_runs_from_10000_residents_and_only_without_lowrise_gold(int population, bool lowriseHasGold, bool expected)
        {
            Assert.Equal(expected, GameReadRules.ShouldScanFloors(population, lowriseHasGold));
        }

        [Fact]
        public void Middle_upper_share_is_the_sum_of_both_classes_in_percent_of_the_city_population()
        {
            Assert.Equal(40.0, GameReadRules.MiddleUpperShare(3000, 1000, 10000));
            Assert.Equal(0.0, GameReadRules.MiddleUpperShare(0, 0, 10000));
            Assert.Equal(100.0, GameReadRules.MiddleUpperShare(6000, 4000, 10000));
        }

        [Fact]
        public void Middle_upper_share_with_no_population_is_refused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => GameReadRules.MiddleUpperShare(1, 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => GameReadRules.MiddleUpperShare(1, 1, -5));
        }
    }
}
