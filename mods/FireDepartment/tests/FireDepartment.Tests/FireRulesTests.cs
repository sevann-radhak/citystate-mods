using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireRulesTests
    {
        // Free drive time of a distance, in seconds.
        private static double Free(double distance) => 55.0 + distance / 16.0;

        // Margin for a distance when the game estimate is the free time (free roads) or twice the free time (heavy traffic).
        private static double MarginAt(double distance, int floors, bool heavyTraffic)
        {
            double estimate = heavyTraffic ? 2.0 * Free(distance) : Free(distance);
            return FireRules.Forecast(distance, estimate, floors, 100.0, NoCover.None).Margin;
        }

        // Margin falls as the distance grows: bisection finds the distance where the margin is 0.
        private static double DistanceWhereMarginIsZero(int floors, bool heavyTraffic)
        {
            double lo = 0.0, hi = 10000.0;
            for (int i = 0; i < 200; i++)
            {
                double mid = (lo + hi) / 2.0;
                if (MarginAt(mid, floors, heavyTraffic) >= 0.0) lo = mid; else hi = mid;
            }
            return (lo + hi) / 2.0;
        }

        [Theory]
        [InlineData((int)FireFrequency.Low, 500, 0.06)]
        [InlineData((int)FireFrequency.Normal, 500, 0.14)]
        [InlineData((int)FireFrequency.High, 500, 0.35)]
        [InlineData((int)FireFrequency.Low, 2500, 0.13)]
        [InlineData((int)FireFrequency.Normal, 2500, 0.32)]
        [InlineData((int)FireFrequency.High, 2500, 0.79)]
        [InlineData((int)FireFrequency.Low, 10000, 0.25)]
        [InlineData((int)FireFrequency.Normal, 10000, 0.63)]
        [InlineData((int)FireFrequency.High, 10000, 1.58)]
        public void Frequency_matches_the_expected_table(int frequency, int buildings, double expected)
        {
            Near.Assert(expected, FireRules.ExpectedPerMonth((FireFrequency)frequency, buildings), 0.005);
        }

        [Fact]
        public void Frequency_is_zero_when_off_or_below_100_buildings()
        {
            Assert.Equal(0.0, FireRules.ExpectedPerMonth(FireFrequency.Off, 10000));
            Assert.Equal(0.0, FireRules.ExpectedPerMonth(FireFrequency.Normal, 99));
            Assert.Equal(0.0, FireRules.ExpectedPerMonth(FireFrequency.High, 0));
        }

        [Fact]
        public void Frequency_at_100_buildings_is_normal_rate_times_sqrt_of_a_tenth()
        {
            Near.Assert(0.20 * Math.Sqrt(0.1), FireRules.ExpectedPerMonth(FireFrequency.Normal, 100), 1e-12);
        }

        [Theory]
        [InlineData(0, 2)]
        [InlineData(499, 2)]
        [InlineData(500, 2)]
        [InlineData(1000, 3)]
        [InlineData(3500, 8)]
        [InlineData(10000, 8)]
        [InlineData(-5, 2)]
        public void MaxActive_follows_the_rule(int buildings, int expected)
        {
            Assert.Equal(expected, FireRules.MaxActive(buildings));
        }

        [Fact]
        public void Minimum_buildings_is_100()
        {
            Assert.Equal(100, FireRules.MinBuildings);
        }

        [Fact]
        public void Weights_are_factory_3_shop_1_5_office_1_home_1()
        {
            Assert.Equal(3.0, FireRules.Weight(BuildingKind.Factory));
            Assert.Equal(1.5, FireRules.Weight(BuildingKind.Shop));
            Assert.Equal(1.0, FireRules.Weight(BuildingKind.Office));
            Assert.Equal(1.0, FireRules.Weight(BuildingKind.Home));
        }

        [Fact]
        public void Drive_on_free_roads_equals_the_free_time()
        {
            Assert.Equal(Free(1600.0), FireRules.DriveSeconds(1600.0, Free(1600.0)), 9);
        }

        [Fact]
        public void Drive_with_heavy_traffic_is_twice_the_free_time()
        {
            Assert.Equal(2.0 * Free(800.0), FireRules.DriveSeconds(800.0, 2.0 * Free(800.0)), 9);
        }

        [Fact]
        public void Drive_above_twice_the_free_time_is_capped()
        {
            Assert.Equal(2.0 * Free(0.0), FireRules.DriveSeconds(0.0, 10000.0), 9);
        }

        [Fact]
        public void Drive_below_the_free_time_is_raised_to_the_free_time()
        {
            // The result is always between the free time and twice the free time.
            Assert.Equal(Free(0.0), FireRules.DriveSeconds(0.0, 40.0), 9);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        [InlineData(0.0)]
        [InlineData(-5.0)]
        public void Bad_game_estimate_gives_twice_the_free_time(double estimate)
        {
            Assert.Equal(2.0 * Free(160.0), FireRules.DriveSeconds(160.0, estimate), 9);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(-300.0)]
        public void Bad_distance_counts_as_zero(double distance)
        {
            Assert.Equal(Free(0.0), FireRules.DriveSeconds(distance, Free(0.0)), 9);
        }

        [Theory]
        [InlineData(2, 1570.0)]
        [InlineData(10, 2000.0)]
        [InlineData(30, 2590.0)]
        public void Free_roads_reach_matches_the_expected_table(int floors, double expectedMetres)
        {
            Near.Assert(expectedMetres, DistanceWhereMarginIsZero(floors, heavyTraffic: false), 5.0);
        }

        [Theory]
        [InlineData(2, 350.0)]
        [InlineData(10, 560.0)]
        [InlineData(30, 850.0)]
        public void Heavy_traffic_reach_matches_the_expected_table(int floors, double expectedMetres)
        {
            Near.Assert(expectedMetres, DistanceWhereMarginIsZero(floors, heavyTraffic: true), 5.0);
        }

        [Theory]
        [InlineData(NoCover.NoStation)]
        [InlineData(NoCover.StationClosed)]
        [InlineData(NoCover.NoRoad)]
        public void No_cover_gives_not_saved_score_zero(NoCover reason)
        {
            FireForecast f = FireRules.Forecast(0.0, 55.0, 2, 100.0, reason);
            Assert.False(f.Saved);
            Assert.Equal(0.0, f.Score);
            Assert.Equal(0.0, f.Arrival);
            Assert.Equal(0.0, f.Control);
            Assert.Equal(-f.Limit, f.Margin, 9);
            Assert.Equal(reason, f.NoCover);
            Assert.Equal(106.0, f.Limit, 9);
        }

        [Fact]
        public void Quality_zero_means_station_closed()
        {
            FireForecast f = FireRules.Forecast(0.0, 55.0, 2, 0.0, NoCover.None);
            Assert.False(f.Saved);
            Assert.Equal(0.0, f.Score);
            Assert.Equal(NoCover.StationClosed, f.NoCover);
        }

        [Theory]
        [InlineData(50.0, 28.0)]      // 14 / 0.5
        [InlineData(100.0, 14.0)]     // 14 / 1.0
        [InlineData(150.0, 14.0 / 1.5)]
        [InlineData(400.0, 14.0 / 1.5)] // quality clamped to 1.5
        public void Control_time_follows_the_quality(double quality, double expectedControl)
        {
            FireForecast f = FireRules.Forecast(0.0, 55.0, 2, quality, NoCover.None);
            Near.Assert(expectedControl, f.Control, 1e-9);
        }

        [Fact]
        public void Quality_below_the_minimum_is_clamped_to_025()
        {
            // 10 -> 0.1 is clamped to 0.25: control = 14 / 0.25 = 56.
            Near.Assert(56.0, FireRules.Forecast(0.0, 55.0, 2, 10.0, NoCover.None).Control, 1e-9);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(-50.0)]
        public void Bad_quality_is_not_saved(double quality)
        {
            FireForecast f = FireRules.Forecast(0.0, 55.0, 2, quality, NoCover.None);
            Assert.False(f.Saved);
            Assert.Equal(0.0, f.Score);
            Assert.Equal(0.0, f.Arrival);
            Assert.Equal(0.0, f.Control);
            Assert.Equal(-f.Limit, f.Margin, 9);
            Assert.Equal(NoCover.StationClosed, f.NoCover);
        }

        [Fact]
        public void Zero_or_negative_floors_count_as_one()
        {
            FireForecast one = FireRules.Forecast(500.0, 100.0, 1, 100.0, NoCover.None);
            FireForecast zero = FireRules.Forecast(500.0, 100.0, 0, 100.0, NoCover.None);
            FireForecast minus = FireRules.Forecast(500.0, 100.0, -4, 100.0, NoCover.None);
            Assert.Equal(one.Limit, zero.Limit, 9);
            Assert.Equal(one.Margin, zero.Margin, 9);
            Assert.Equal(one.Margin, minus.Margin, 9);
        }

        [Fact]
        public void Limit_is_capped_at_160_and_uses_the_limit_factor()
        {
            Assert.Equal(160.0, FireRules.Forecast(0.0, 55.0, 30, 100.0, NoCover.None).Limit, 9);
            Assert.Equal(106.0 * 0.85, FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.None, 0.85).Limit, 9);
        }

        [Fact]
        public void Nan_distance_and_negative_distance_give_the_same_as_zero()
        {
            FireForecast zero = FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.None);
            FireForecast nan = FireRules.Forecast(double.NaN, 55.0, 2, 100.0, NoCover.None);
            FireForecast negative = FireRules.Forecast(-900.0, 55.0, 2, 100.0, NoCover.None);
            Assert.Equal(zero.Margin, nan.Margin, 9);
            Assert.Equal(zero.Margin, negative.Margin, 9);
        }

        [Fact]
        public void Infinite_distance_is_not_saved_and_does_not_throw()
        {
            FireForecast f = FireRules.Forecast(double.PositiveInfinity, 55.0, 2, 100.0, NoCover.None);
            Assert.False(f.Saved);
            Assert.Equal(0.0, f.Score);
        }

        [Fact]
        public void Nan_limit_factor_is_read_as_one()
        {
            Assert.Equal(106.0, FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.None, double.NaN).Limit, 9);
        }

        [Fact]
        public void Score_is_50_at_margin_zero()
        {
            // Distance where margin is 0 (floors 2, free roads, quality 100).
            double d = DistanceWhereMarginIsZero(2, heavyTraffic: false);
            FireForecast f = FireRules.Forecast(d, Free(d), 2, 100.0, NoCover.None);
            Near.Assert(0.0, f.Margin, 0.01);
            Near.Assert(50.0, f.Score, 0.01);
        }

        [Fact]
        public void Score_is_clamped_between_0_and_100()
        {
            Assert.Equal(100.0, FireRules.Forecast(0.0, 55.0, 2, 1000.0, NoCover.None).Score, 9);
            Assert.Equal(0.0, FireRules.Forecast(5000.0, 55.0, 2, 100.0, NoCover.None).Score, 9);
        }

        [Fact]
        public void Saved_when_margin_is_not_negative()
        {
            FireForecast f = FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.None);
            Assert.True(f.Saved);
            Assert.True(f.Margin >= 0.0);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(30)]
        public void Saved_changes_at_margin_zero(int floors)
        {
            double limit = DistanceWhereMarginIsZero(floors, heavyTraffic: false);
            FireForecast before = FireRules.Forecast(limit - 1.0, Free(limit - 1.0), floors, 100.0, NoCover.None);
            FireForecast after = FireRules.Forecast(limit + 1.0, Free(limit + 1.0), floors, 100.0, NoCover.None);
            Assert.True(before.Saved);
            Assert.InRange(before.Margin, 0.0, 0.1);
            Assert.False(after.Saved);
            Assert.InRange(after.Margin, -0.1, 0.0);
        }

        [Theory]
        [InlineData(-1.0, Safety.Lost)]
        [InlineData(0.0, Safety.Lost)]
        [InlineData(29.99, Safety.Lost)]
        [InlineData(30.0, Safety.Uncertain)]
        [InlineData(50.0, Safety.Uncertain)]
        [InlineData(70.0, Safety.Uncertain)]
        [InlineData(70.01, Safety.Safe)]
        [InlineData(100.0, Safety.Safe)]
        public void Level_of_score_uses_30_and_70(double score, Safety expected)
        {
            Assert.Equal(expected, FireRules.LevelOf(score));
        }
    }
}
