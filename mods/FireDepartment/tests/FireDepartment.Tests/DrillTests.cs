using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class DrillTests
    {
        // Saved in time: arrival 33 s, control 14 s, limit 106 s.
        private static FireForecast SavedForecast() => FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.None);

        // Not saved by time: arrival 70.5 s, control 56 s, limit 106 s.
        private static FireForecast LateForecast() => FireRules.Forecast(1000.0, 117.5, 2, 25.0, NoCover.None);

        // No cover: no crew at all, limit 106 s.
        private static FireForecast NoCoverForecast() => FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.NoStation);

        private static ActiveFire Drill(FireForecast real) =>
            new ActiveFire(12, 3.5f, -7.25f, 40, 4, Drills.Forecast(real)).With(FireLevel.Large, 1, Array.Empty<Crew>(), false).AsDrill();

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void A_drill_has_no_damage_at_any_time(int which)
        {
            FireForecast real = which == 0 ? SavedForecast() : which == 1 ? LateForecast() : NoCoverForecast();
            ActiveFire fire = Drill(real);
            for (int second = 0; second <= 400; second++)
            {
                Assert.Equal(0.0, fire.Damage);
                fire.Advance(1.0);
            }
            Assert.Equal(0.0, fire.Damage);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void A_drill_always_ends_saved_and_never_lost(int which)
        {
            FireForecast real = which == 0 ? SavedForecast() : which == 1 ? LateForecast() : NoCoverForecast();
            ActiveFire fire = Drill(real);
            Assert.True(fire.WillBeSaved);
            Assert.Equal(NoCover.None, fire.NoCover);

            FirePhase last = FirePhase.Burning;
            for (int second = 0; second <= 400; second++) last = fire.Advance(1.0);

            Assert.Equal(FirePhase.Saved, last);
        }

        [Fact]
        public void A_drill_keeps_its_arrival_and_control_of_the_real_fire()
        {
            FireForecast real = LateForecast();
            ActiveFire fire = Drill(real);
            Assert.Equal(real.Arrival, fire.Arrival, 9);
            Assert.Equal(real.Control, fire.Control, 9);
            Assert.True(fire.Drill);
        }

        [Fact]
        public void A_real_fire_is_not_a_drill()
        {
            var fire = new ActiveFire(12, 0f, 0f, 40, 4, SavedForecast());
            Assert.False(fire.Drill);
        }

        [Fact]
        public void Drill_limit_is_the_real_limit_when_that_is_larger()
        {
            FireForecast real = SavedForecast(); // 33 + 14 = 47 s of work, limit 106 s
            FireForecast drill = Drills.Forecast(real);
            Assert.Equal(106.0, drill.Limit, 9);
            Assert.Equal(real.Arrival, drill.Arrival, 9);
            Assert.Equal(real.Control, drill.Control, 9);
            Assert.Equal(real.Score, drill.Score, 9);
        }

        [Fact]
        public void Drills_Forecast_is_saved_late_in_time_with_twice_the_work_as_limit()
        {
            FireForecast real = LateForecast(); // 70.5 + 56 = 126.5 s of work, real limit 106 s
            FireForecast drill = Drills.Forecast(real);

            Assert.True(drill.Saved);
            Assert.Equal(NoCover.None, drill.NoCover);
            Assert.Equal(2.0 * 126.5, drill.Limit, 9);
            Assert.Equal(126.5, drill.Margin, 9);
            Assert.Equal(real.Arrival, drill.Arrival, 9);
            Assert.Equal(real.Control, drill.Control, 9);
            Assert.Equal(real.Score, drill.Score, 9);
        }

        [Fact]
        public void A_drill_starts_at_least_100_metres_away()
        {
            Assert.Equal(100.0, Drills.MinDrive, 9);
        }
    }
}
