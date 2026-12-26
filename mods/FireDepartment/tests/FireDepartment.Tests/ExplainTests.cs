using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class ExplainTests
    {
        private const double Tolerance = 1e-9;

        // Forecast from the same rules as the map and the fires; Explain reads only its numbers.
        private static Explanation ExplainAt(double distance, double estimate, int floors, double quality, NoCover noCover, double limitFactor = 1.0)
        {
            FireForecast forecast = FireRules.Forecast(distance, estimate, floors, quality, noCover, limitFactor);
            return Core.Explain.Of(forecast, quality, floors);
        }

        // Rows 5 and 6 use the map's limit factor (1.0) only, as the map does.

        // Row 1: no station.
        [Fact]
        public void Row1_no_station_is_the_reason_and_the_building_is_red()
        {
            Explanation e = ExplainAt(0, 55, 1, 100, NoCover.NoStation);
            Assert.Equal(ExplainReason.NoStation, e.Reason);
            Assert.Equal(Safety.Lost, e.Level);
        }

        // Row 2: station closed.
        [Fact]
        public void Row2_station_closed_is_the_reason()
        {
            Explanation e = ExplainAt(0, 55, 1, 100, NoCover.StationClosed);
            Assert.Equal(ExplainReason.StationClosed, e.Reason);
            Assert.Equal(Safety.Lost, e.Level);
        }

        // Row 3: no road.
        [Fact]
        public void Row3_no_road_is_the_reason()
        {
            Explanation e = ExplainAt(0, 55, 1, 100, NoCover.NoRoad);
            Assert.Equal(ExplainReason.NoRoad, e.Reason);
            Assert.Equal(Safety.Lost, e.Level);
        }

        // Row 4: green, a crew arrives with time to spare.
        [Fact]
        public void Row4_green_building_gives_the_green_reason()
        {
            Explanation e = ExplainAt(0, 55, 1, 100, NoCover.None);
            Assert.Equal(ExplainReason.Green, e.Reason);
            Assert.Equal(Safety.Safe, e.Level);
        }

        // Row 5: slow station. Quality is the bigger cause: 25 % near a station costs 39 s, the distance 0 s.
        [Fact]
        public void Row5_quality_25_near_a_station_is_slow()
        {
            Explanation e = ExplainAt(0, 55, 1, 25, NoCover.None);
            Assert.Equal(ExplainReason.SlowStation, e.Reason);
            Assert.Equal(Safety.Uncertain, e.Level);
        }

        [Fact]
        public void Row5_quality_20_near_a_station_is_slow()
        {
            Explanation e = ExplainAt(0, 55, 1, 20, NoCover.None);
            Assert.Equal(ExplainReason.SlowStation, e.Reason);
            Assert.Equal(Safety.Uncertain, e.Level);
        }

        // Row 5 is not named when the distance is the bigger cause: quality 70 %, arrival 95 s is far, not slow.
        [Fact]
        public void Row5_quality_70_with_arrival_95_s_is_far_not_slow()
        {
            double estimate = 95.0 / 0.6; // arrival = 0.6 x estimate = 95 s, at 1,600 m (free 155 s)
            Explanation e = ExplainAt(1600, estimate, 1, 70, NoCover.None);
            Assert.Equal(ExplainReason.FarStation, e.Reason);
            Assert.Equal(Safety.Uncertain, e.Level);
        }

        // Row 6: arrival above 60 % of the limit. Quality 90 %, so row 5 cannot apply.
        [Fact]
        public void Row6_far_station_is_the_reason()
        {
            Explanation e = ExplainAt(1600, 160, 1, 90, NoCover.None);
            Assert.Equal(ExplainReason.FarStation, e.Reason);
            Assert.Equal(Safety.Uncertain, e.Level);
        }

        // Row 6 boundary, at quality 40 %: the limit is 103 s, 60 % of it is 61.8 s. Control is 32.5 s.
        [Fact]
        public void Row6_arrival_of_exactly_60_percent_of_the_limit_is_not_far()
        {
            Explanation e = ExplainAt(0, 103, 1, 40, NoCover.None);
            Assert.Equal(ExplainReason.Other, e.Reason);
        }

        [Fact]
        public void Row6_arrival_just_above_60_percent_of_the_limit_is_far()
        {
            Explanation e = ExplainAt(0, 104, 1, 40, NoCover.None);
            Assert.Equal(ExplainReason.FarStation, e.Reason);
            Assert.Equal(Safety.Uncertain, e.Level);
        }

        // Row 5 never applies at 75 % or more. Here it is far, not slow, at exactly 75 %.
        [Fact]
        public void Quality_of_75_percent_is_never_named_slow()
        {
            Explanation e = ExplainAt(1600, 160, 1, 75, NoCover.None);
            Assert.NotEqual(ExplainReason.SlowStation, e.Reason);
            Assert.Equal(ExplainReason.FarStation, e.Reason);
        }

        // Row 7: other. Quality 40 % and arrival exactly 60 % of the limit: neither slow nor far.
        [Fact]
        public void Row7_other_is_reached_at_40_percent_quality_and_60_percent_arrival()
        {
            Explanation e = ExplainAt(0, 103, 1, 40, NoCover.None);
            Assert.Equal(ExplainReason.Other, e.Reason);
            Assert.Equal(Safety.Uncertain, e.Level);
        }

        // Row 7 safety net: the factor 0.5 limit is not used on the map; it keeps the last row covered.
        [Fact]
        public void Row7_safety_net_other_with_limit_factor_one_half()
        {
            Explanation e = ExplainAt(0, 55, 30, 100, NoCover.None, 0.5);
            Assert.Equal(ExplainReason.Other, e.Reason);
            Assert.Equal(Safety.Uncertain, e.Level);
        }

        [Fact]
        public void Far_and_lost_gives_red_with_the_far_reason()
        {
            Explanation e = ExplainAt(2000, 0, 1, 100, NoCover.None);
            Assert.Equal(ExplainReason.FarStation, e.Reason);
            Assert.Equal(Safety.Lost, e.Level);
        }

        // Order: the first matching row wins.
        [Fact]
        public void No_station_wins_over_far_and_slow()
        {
            Explanation e = ExplainAt(0, 200, 1, 20, NoCover.NoStation);
            Assert.Equal(ExplainReason.NoStation, e.Reason);
        }

        [Fact]
        public void Slow_station_wins_over_far()
        {
            // Arrival 66 s (far), quality 25 %: quality costs 39 s, distance 33 s.
            Explanation e = ExplainAt(0, 200, 1, 20, NoCover.None);
            Assert.Equal(ExplainReason.SlowStation, e.Reason);
        }

        [Fact]
        public void Green_wins_over_slow_station()
        {
            Explanation e = ExplainAt(0, 55, 1, 50, NoCover.None);
            Assert.Equal(ExplainReason.Green, e.Reason);
            Assert.Equal(Safety.Safe, e.Level);
        }

        [Fact]
        public void Margin_and_floors_are_the_forecast_values()
        {
            FireForecast forecast = FireRules.Forecast(0, 55, 1, 100, NoCover.None);
            Explanation e = Core.Explain.Of(forecast, 100, 1);
            Assert.Equal(forecast.Margin, e.Margin);
            Assert.Equal(1, e.Floors);
        }

        [Fact]
        public void Thresholds_are_75_percent_and_60_percent()
        {
            Assert.Equal(75.0, Core.Explain.SlowQualityPercent);
            Assert.Equal(0.6, Core.Explain.FarArrivalShare);
        }

        [Fact]
        public void Min_arrival_is_the_arrival_of_a_station_next_door()
        {
            Assert.Equal(33.0, FireRules.MinArrival, 9);
            FireForecast next = FireRules.Forecast(0, 55, 1, 100, NoCover.None);
            Assert.InRange(next.Arrival - FireRules.MinArrival, -Tolerance, Tolerance);
        }

        [Fact]
        public void Tall_starts_at_7_floors_the_same_as_the_ladder_truck()
        {
            Assert.Equal(7, Core.Explain.TallFloors);
            Assert.Equal(1, FireLevels.Ladders(FireLevel.Moderate, Core.Explain.TallFloors));
            Assert.Equal(0, FireLevels.Ladders(FireLevel.Moderate, Core.Explain.TallFloors - 1));
        }

        [Theory]
        [InlineData(6, false)]
        [InlineData(7, true)]
        [InlineData(18, true)]
        public void Tall_is_floors_of_7_or_more(int floors, bool tall)
        {
            FireForecast forecast = FireRules.Forecast(0, 55, floors, 100, NoCover.None);
            Explanation e = Core.Explain.Of(forecast, 100, floors);
            Assert.Equal(tall, e.Tall);
        }
    }
}
