using System;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    public class ValueRulesTests
    {
        private static LiveValue Apply(string metric, Reading reading, int population = 10000)
        {
            return ValueRules.Apply(metric, reading, population);
        }

        [Fact]
        public void Broken_gives_no_value_for_every_metric()
        {
            foreach (string metric in Metric.All)
            {
                LiveValue live = Apply(metric, Reading.Broken(), 0);
                Assert.False(live.HasValue, metric);
            }
        }

        [Fact]
        public void Broken_wins_over_the_population_zero_rules()
        {
            Assert.False(Apply(Metric.Unemployment, Reading.Broken(), 0).HasValue);
            Assert.False(Apply(Metric.MiddleUpperShare, Reading.Broken(), 0).HasValue);
            Assert.False(Apply(Metric.GdpPerCapita, Reading.Broken(), 0).HasValue);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void NaN_and_infinity_give_no_value(double bad)
        {
            Assert.False(Apply(Metric.Health, Reading.Number(bad)).HasValue);
            Assert.False(Apply(Metric.Unemployment, Reading.Number(bad), 0).HasValue);
            Assert.False(Apply(Metric.GdpRank, Reading.Number(bad)).HasValue);
            Assert.False(Apply(Metric.Debt, Reading.Number(bad)).HasValue);
        }

        [Fact]
        public void Unemployment_with_no_population_is_100_flagged()
        {
            LiveValue live = Apply(Metric.Unemployment, Reading.Number(5), 0);
            Assert.True(live.HasValue);
            Assert.Equal(100, live.Value);
            Assert.True(live.NothingYet);
        }

        [Fact]
        public void Unemployment_with_no_population_and_nothing_yet_is_100_flagged()
        {
            LiveValue live = Apply(Metric.Unemployment, Reading.NothingYet(), 0);
            Assert.True(live.HasValue);
            Assert.Equal(100, live.Value);
            Assert.True(live.NothingYet);
        }

        [Fact]
        public void Unemployment_with_population_is_the_number()
        {
            LiveValue live = Apply(Metric.Unemployment, Reading.Number(5), 10);
            Assert.True(live.HasValue);
            Assert.Equal(5, live.Value);
            Assert.False(live.NothingYet);
        }

        [Fact]
        public void Unemployment_nothing_yet_with_population_has_no_value()
        {
            Assert.False(Apply(Metric.Unemployment, Reading.NothingYet(), 10).HasValue);
        }

        [Fact]
        public void Unemployment_zero_is_a_real_value()
        {
            LiveValue live = Apply(Metric.Unemployment, Reading.Number(0), 10);
            Assert.True(live.HasValue);
            Assert.Equal(0, live.Value);
            Assert.False(live.NothingYet);
        }

        [Fact]
        public void CarShare_zero_is_100_flagged()
        {
            LiveValue live = Apply(Metric.CarShare, Reading.Number(0));
            Assert.Equal(100, live.Value);
            Assert.True(live.NothingYet);
        }

        [Theory]
        [InlineData(-3)]
        [InlineData(-0.001)]
        public void CarShare_below_zero_is_100_flagged(double value)
        {
            LiveValue live = Apply(Metric.CarShare, Reading.Number(value));
            Assert.Equal(100, live.Value);
            Assert.True(live.NothingYet);
        }

        [Fact]
        public void CarShare_nothing_yet_is_100_flagged()
        {
            LiveValue live = Apply(Metric.CarShare, Reading.NothingYet());
            Assert.Equal(100, live.Value);
            Assert.True(live.NothingYet);
        }

        [Fact]
        public void CarShare_above_zero_is_the_number()
        {
            LiveValue live = Apply(Metric.CarShare, Reading.Number(0.5));
            Assert.True(live.HasValue);
            Assert.Equal(0.5, live.Value);
            Assert.False(live.NothingYet);
        }

        [Theory]
        [InlineData(Metric.GdpRank)]
        [InlineData(Metric.HdiRank)]
        public void Rank_nothing_yet_is_999_flagged(string metric)
        {
            LiveValue live = Apply(metric, Reading.NothingYet());
            Assert.Equal(999, live.Value);
            Assert.True(live.NothingYet);
        }

        [Theory]
        [InlineData(Metric.GdpRank)]
        [InlineData(Metric.HdiRank)]
        public void Rank_below_one_is_999_flagged(string metric)
        {
            foreach (double value in new double[] { 0, -4, 0.5, 0.999 })
            {
                LiveValue live = Apply(metric, Reading.Number(value));
                Assert.Equal(999, live.Value);
                Assert.True(live.NothingYet, value.ToString());
            }
        }

        [Theory]
        [InlineData(Metric.GdpRank)]
        [InlineData(Metric.HdiRank)]
        public void Rank_edges_one_and_196_are_the_number(string metric)
        {
            LiveValue one = Apply(metric, Reading.Number(1));
            Assert.True(one.HasValue);
            Assert.Equal(1, one.Value);
            Assert.False(one.NothingYet);

            LiveValue last = Apply(metric, Reading.Number(196));
            Assert.True(last.HasValue);
            Assert.Equal(196, last.Value);
            Assert.False(last.NothingYet);
        }

        [Theory]
        [InlineData(Metric.GdpRank)]
        [InlineData(Metric.HdiRank)]
        public void Rank_above_196_has_no_value(string metric)
        {
            Assert.False(Apply(metric, Reading.Number(196.5)).HasValue);
            Assert.False(Apply(metric, Reading.Number(197)).HasValue);
        }

        [Theory]
        [InlineData(Metric.MiddleUpperShare)]
        [InlineData(Metric.GdpPerCapita)]
        public void Population_zero_is_0_flagged_for_both_readings(string metric)
        {
            LiveValue number = Apply(metric, Reading.Number(12), 0);
            Assert.Equal(0, number.Value);
            Assert.True(number.NothingYet);

            LiveValue nothing = Apply(metric, Reading.NothingYet(), 0);
            Assert.True(nothing.HasValue);
            Assert.Equal(0, nothing.Value);
            Assert.True(nothing.NothingYet);
        }

        [Theory]
        [InlineData(Metric.MiddleUpperShare)]
        [InlineData(Metric.GdpPerCapita)]
        public void With_population_the_number_is_used_and_nothing_yet_has_no_value(string metric)
        {
            LiveValue live = Apply(metric, Reading.Number(12), 5);
            Assert.True(live.HasValue);
            Assert.Equal(12, live.Value);
            Assert.False(live.NothingYet);

            Assert.False(Apply(metric, Reading.NothingYet(), 5).HasValue);
        }

        [Theory]
        [InlineData(Metric.BestParkScore)]
        [InlineData(Metric.MaxFloors)]
        public void Nothing_yet_is_0_and_not_flagged(string metric)
        {
            LiveValue live = Apply(metric, Reading.NothingYet());
            Assert.True(live.HasValue);
            Assert.Equal(0, live.Value);
            Assert.False(live.NothingYet);
        }

        [Theory]
        [InlineData(Metric.BestParkScore)]
        [InlineData(Metric.MaxFloors)]
        public void Number_is_used_as_is(string metric)
        {
            LiveValue zero = Apply(metric, Reading.Number(0));
            Assert.True(zero.HasValue);
            Assert.Equal(0, zero.Value);
            Assert.False(zero.NothingYet);

            LiveValue forty = Apply(metric, Reading.Number(40));
            Assert.Equal(40, forty.Value);
            Assert.False(forty.NothingYet);
        }

        [Theory]
        [InlineData(0.5)]
        [InlineData(0)]
        [InlineData(-4)]
        public void Debt_under_one_is_0_not_flagged(double value)
        {
            LiveValue live = Apply(Metric.Debt, Reading.Number(value));
            Assert.True(live.HasValue);
            Assert.Equal(0, live.Value);
            Assert.False(live.NothingYet);
        }

        [Fact]
        public void Debt_one_or_more_is_the_number()
        {
            LiveValue one = Apply(Metric.Debt, Reading.Number(1));
            Assert.Equal(1, one.Value);
            Assert.False(one.NothingYet);

            LiveValue big = Apply(Metric.Debt, Reading.Number(1500.25));
            Assert.Equal(1500.25, big.Value);
        }

        [Fact]
        public void Debt_nothing_yet_has_no_value()
        {
            Assert.False(Apply(Metric.Debt, Reading.NothingYet()).HasValue);
        }

        [Fact]
        public void Other_metric_with_number_is_the_number()
        {
            LiveValue live = Apply(Metric.CashFlow, Reading.Number(-200));
            Assert.True(live.HasValue);
            Assert.Equal(-200, live.Value);
            Assert.False(live.NothingYet);

            Assert.Equal(75, Apply(Metric.Health, Reading.Number(75)).Value);
        }

        [Theory]
        [InlineData(Metric.CashFlow)]
        [InlineData(Metric.Health)]
        [InlineData(Metric.Reserves)]
        [InlineData(Metric.TrafficFlow)]
        [InlineData(Metric.ResidentialTaxMax)]
        public void Other_metric_with_nothing_yet_has_no_value(string metric)
        {
            Assert.False(Apply(metric, Reading.NothingYet()).HasValue);
        }

        [Fact]
        public void Population_uses_the_game_value_when_above_zero()
        {
            Assert.Equal(5, ValueRules.Population(5, 7));
        }

        [Fact]
        public void Population_uses_the_residents_sum_when_game_value_is_zero_or_less()
        {
            Assert.Equal(7, ValueRules.Population(0, 7));
            Assert.Equal(7, ValueRules.Population(-1, 7));
            Assert.Equal(0, ValueRules.Population(0, 0));
        }

        [Theory]
        [InlineData(Metric.Population, 12000)]
        [InlineData(Metric.Stars, 3)]
        [InlineData(Metric.ResidentialTaxMax, 18)]
        [InlineData(Metric.Reserves, 5000000)]
        public void Plain_metrics_with_a_number_give_the_number(string metric, double value)
        {
            LiveValue live = Apply(metric, Reading.Number(value));
            Assert.True(live.HasValue);
            Assert.Equal(value, live.Value);
            Assert.False(live.NothingYet);
        }

        [Theory]
        [InlineData(Metric.Population)]
        [InlineData(Metric.Stars)]
        [InlineData(Metric.ResidentialTaxMax)]
        [InlineData(Metric.Reserves)]
        [InlineData(Metric.CashFlow)]
        [InlineData(Metric.Education)]
        [InlineData(Metric.QualityOfLife)]
        [InlineData(Metric.CleanAir)]
        [InlineData(Metric.TrafficFlow)]
        [InlineData(Metric.GdpPerCapita)]
        [InlineData(Metric.MiddleUpperShare)]
        public void NaN_gives_no_value_for_the_remaining_metrics(string metric)
        {
            Assert.False(Apply(metric, Reading.Number(double.NaN), 10).HasValue);
            Assert.False(Apply(metric, Reading.Number(double.PositiveInfinity), 10).HasValue);
        }

        [Fact]
        public void Negative_cash_flow_and_zero_reserves_are_real_numbers()
        {
            LiveValue cash = Apply(Metric.CashFlow, Reading.Number(-1234.5));
            Assert.True(cash.HasValue);
            Assert.Equal(-1234.5, cash.Value);

            LiveValue reserves = Apply(Metric.Reserves, Reading.Number(0));
            Assert.True(reserves.HasValue);
            Assert.Equal(0, reserves.Value);
        }

        [Fact]
        public void Best_park_and_floors_with_no_population_are_still_the_number()
        {
            // These two rules do not depend on the population.
            Assert.Equal(63, Apply(Metric.BestParkScore, Reading.Number(63), 0).Value);
            Assert.Equal(12, Apply(Metric.MaxFloors, Reading.Number(12), 0).Value);
        }
    }
}
