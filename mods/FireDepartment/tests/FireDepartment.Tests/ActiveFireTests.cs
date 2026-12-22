using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class ActiveFireTests
    {
        // Saved: free roads at distance 0, 2 floors, quality 100 -> arrival 33 s, control 14 s, limit 106 s.
        private static FireForecast SavedForecast() => FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.None);

        // Not saved by time: 1,000 m, free roads, quality 25 -> arrival 70.5 s, control 56 s, limit 106 s.
        private static FireForecast LateForecast() => FireRules.Forecast(1000.0, 117.5, 2, 25.0, NoCover.None);

        // No cover: no crew at all, limit 106 s.
        private static FireForecast NoCoverForecast() => FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.NoStation);

        private static ActiveFire Fire(FireForecast forecast)
        {
            return new ActiveFire(12, 3.5f, -7.25f, 40, 4, forecast);
        }

        [Fact]
        public void Constructor_copies_the_lot_values_and_starts_burning()
        {
            ActiveFire fire = Fire(SavedForecast());
            Assert.Equal(12, fire.LotIndex);
            Assert.Equal(3.5f, fire.X);
            Assert.Equal(-7.25f, fire.Z);
            Assert.Equal(40, fire.BuiltMonth);
            Assert.Equal(4, fire.StationLot);
            Assert.Equal(0.0, fire.Elapsed);
            Assert.Equal(33.0, fire.Arrival, 9);
            Assert.Equal(14.0, fire.Control, 9);
            Assert.Equal(106.0, fire.Limit, 9);
            Assert.True(fire.WillBeSaved);
            Assert.Equal(NoCover.None, fire.NoCover);
            Assert.Equal(FirePhase.Burning, fire.Phase);
        }

        [Fact]
        public void Saved_path_goes_burning_then_crew_arrived_then_saved()
        {
            ActiveFire fire = Fire(SavedForecast());
            Assert.Equal(FirePhase.Burning, fire.Advance(32.0));
            Assert.Equal(FirePhase.CrewArrived, fire.Advance(1.0)); // 33 s = arrival
            Assert.Equal(FirePhase.CrewArrived, fire.Advance(13.0)); // 46 s
            Assert.Equal(FirePhase.Saved, fire.Advance(1.0)); // 47 s = arrival + control
        }

        [Fact]
        public void Not_saved_with_crew_goes_crew_arrived_then_lost_at_the_limit()
        {
            ActiveFire fire = Fire(LateForecast());
            Assert.False(fire.WillBeSaved);
            Assert.Equal(FirePhase.Burning, fire.Advance(70.0));
            Assert.Equal(FirePhase.CrewArrived, fire.Advance(0.5)); // 70.5 s = arrival
            Assert.Equal(FirePhase.CrewArrived, fire.Advance(35.0)); // 105.5 s
            Assert.Equal(FirePhase.Lost, fire.Advance(0.5)); // 106 s = limit
        }

        [Fact]
        public void No_cover_never_gets_a_crew_and_is_lost_at_the_limit()
        {
            ActiveFire fire = Fire(NoCoverForecast());
            Assert.Equal(FirePhase.Burning, fire.Advance(33.0));
            Assert.Equal(FirePhase.Burning, fire.Advance(72.0)); // 105 s
            Assert.Equal(FirePhase.Lost, fire.Advance(1.0)); // 106 s = limit
        }

        [Fact]
        public void Big_step_saved_fire_goes_straight_to_saved()
        {
            ActiveFire fire = Fire(SavedForecast());
            Assert.Equal(FirePhase.Saved, fire.Advance(1000.0));
        }

        [Fact]
        public void Big_step_not_saved_fire_goes_straight_to_lost()
        {
            ActiveFire fire = Fire(LateForecast());
            Assert.Equal(FirePhase.Lost, fire.Advance(1000.0));
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-5.0)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void Zero_negative_nan_and_infinite_steps_count_as_zero(double seconds)
        {
            ActiveFire fire = Fire(SavedForecast());
            Assert.Equal(FirePhase.Burning, fire.Advance(seconds));
            Assert.Equal(0.0, fire.Elapsed);
        }

        [Fact]
        public void Phase_never_goes_back()
        {
            ActiveFire fire = Fire(SavedForecast());
            fire.Advance(33.0);
            Assert.Equal(FirePhase.CrewArrived, fire.Phase);
            Assert.Equal(FirePhase.CrewArrived, fire.Advance(-100.0));
            Assert.Equal(FirePhase.CrewArrived, fire.Advance(0.0));
            fire.Advance(14.0);
            Assert.Equal(FirePhase.Saved, fire.Phase);
            Assert.Equal(FirePhase.Saved, fire.Advance(10000.0));
        }

        [Fact]
        public void Phase_of_a_lost_fire_does_not_change()
        {
            ActiveFire fire = Fire(LateForecast());
            fire.Advance(200.0);
            Assert.Equal(FirePhase.Lost, fire.Phase);
            Assert.Equal(FirePhase.Lost, fire.Advance(0.0));
        }

        [Fact]
        public void Intensity_is_always_between_0_and_1()
        {
            foreach (FireForecast forecast in new[] { SavedForecast(), LateForecast(), NoCoverForecast() })
            {
                ActiveFire fire = Fire(forecast);
                for (int step = 0; step <= 200; step++)
                {
                    double value = fire.Intensity;
                    Assert.True(value >= 0.0 && value <= 1.0, $"intensity {value} at {fire.Elapsed} s");
                    fire.Advance(1.0);
                }
            }
        }

        [Fact]
        public void Intensity_before_the_crew_follows_the_ramp_to_the_limit()
        {
            ActiveFire fire = Fire(SavedForecast());
            fire.Advance(10.0);
            Near.Assert(0.25 + 0.75 * 10.0 / 106.0, fire.Intensity, 1e-9);
        }

        [Fact]
        public void Intensity_falls_in_a_straight_line_after_the_crew_arrives_and_is_0_when_saved()
        {
            ActiveFire fire = Fire(SavedForecast());
            fire.Advance(33.0);
            double atArrival = 0.25 + 0.75 * 33.0 / 106.0;
            Near.Assert(atArrival, fire.Intensity, 1e-9);

            // Midway between arrival (33 s) and arrival + control (47 s): halfway to 0.1.
            fire.Advance(7.0);
            Near.Assert(atArrival + (0.1 - atArrival) * 0.5, fire.Intensity, 1e-9);

            fire.Advance(7.0);
            Assert.Equal(FirePhase.Saved, fire.Phase);
            Assert.Equal(0.0, fire.Intensity);
        }

        [Fact]
        public void Intensity_after_the_crew_arrives_falls_step_by_step()
        {
            ActiveFire fire = Fire(SavedForecast());
            fire.Advance(33.0);
            double previous = fire.Intensity;
            for (int step = 0; step < 13; step++)
            {
                fire.Advance(1.0);
                Assert.Equal(FirePhase.CrewArrived, fire.Phase);
                double now = fire.Intensity;
                Assert.True(now < previous, $"{now} is not below {previous}");
                previous = now;
            }
        }

        [Fact]
        public void Intensity_of_a_fire_without_crew_keeps_growing_after_the_crew_would_arrive()
        {
            ActiveFire fire = Fire(LateForecast());
            fire.Advance(70.0);
            double before = fire.Intensity;
            fire.Advance(10.0);
            Assert.Equal(FirePhase.CrewArrived, fire.Phase);
            Assert.True(fire.Intensity > before);
        }

        [Fact]
        public void Intensity_is_0_when_saved_and_1_when_lost()
        {
            ActiveFire saved = Fire(SavedForecast());
            saved.Advance(1000.0);
            Assert.Equal(0.0, saved.Intensity);

            ActiveFire lost = Fire(LateForecast());
            lost.Advance(1000.0);
            Assert.Equal(1.0, lost.Intensity);
        }
    }
}
