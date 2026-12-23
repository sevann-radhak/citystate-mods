using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class DamageTests
    {
        [Fact]
        public void A_quick_crew_leaves_no_damage_up_to_35_percent_burned()
        {
            Assert.Equal(0.0, Damage.Of(0.0, 100.0), 9);
            Assert.Equal(0.0, Damage.Of(35.0, 100.0), 9);
            Assert.Equal(0.0, Damage.Of(20.0, 100.0), 9);
        }

        [Fact]
        public void Half_way_between_50_and_100_percent_is_about_half_the_damage()
        {
            Assert.Equal(0.5, Damage.Of(75.0, 100.0), 9);
        }

        [Fact]
        public void Full_burning_gives_1_and_more_is_limited_to_1()
        {
            Assert.Equal(1.0, Damage.Of(100.0, 100.0), 9);
            Assert.Equal(1.0, Damage.Of(250.0, 100.0), 9);
        }

        [Fact]
        public void Zero_or_bad_limit_gives_0()
        {
            Assert.Equal(0.0, Damage.Of(80.0, 0.0), 9);
            Assert.Equal(0.0, Damage.Of(80.0, -5.0), 9);
            Assert.Equal(0.0, Damage.Of(80.0, double.NaN), 9);
        }

        [Fact]
        public void Bad_burned_seconds_give_0()
        {
            Assert.Equal(0.0, Damage.Of(double.NaN, 100.0), 9);
        }

        [Fact]
        public void Repair_months_are_0_without_damage_and_1_plus_eighths_up()
        {
            Assert.Equal(0, Damage.RepairMonths(0.0));
            Assert.Equal(0, Damage.RepairMonths(-0.5));
            Assert.Equal(0, Damage.RepairMonths(double.NaN));
            Assert.Equal(2, Damage.RepairMonths(0.1));   // 1 + ceil(0.8)
            Assert.Equal(4, Damage.RepairMonths(0.35));  // 1 + ceil(2.8)
            Assert.Equal(5, Damage.RepairMonths(0.5));   // 1 + ceil(4)
            Assert.Equal(9, Damage.RepairMonths(1.0));   // 1 + 8
        }

        [Fact]
        public void Repair_steps_fall_in_equal_steps_to_0()
        {
            const double share = 0.5;
            Assert.Equal(0.5, Damage.Now(share, 0), 9);
            Assert.Equal(0.4, Damage.Now(share, 1), 9);
            Assert.Equal(0.1, Damage.Now(share, 4), 9);

            double last = share;
            for (int age = 1; age <= Damage.RepairMonths(share); age++)
            {
                double now = Damage.Now(share, age);
                Assert.True(now < last, $"age {age} does not fall");
                last = now;
            }
            Assert.Equal(0.0, Damage.Now(share, Damage.RepairMonths(share)), 9);
        }

        [Fact]
        public void Repair_is_0_after_the_end_and_before_the_fire()
        {
            Assert.Equal(0.0, Damage.Now(0.5, 5), 9);
            Assert.Equal(0.0, Damage.Now(0.5, 100), 9);
            Assert.Equal(0.0, Damage.Now(0.5, -1), 9);
            Assert.Equal(0.0, Damage.Now(0.0, 0), 9);
        }

        // Saved fire: arrival 70.5 s, control 14 s, limit 106 s (1,000 m, free roads, quality 100).
        private static ActiveFire SavedLateFire()
        {
            FireForecast forecast = FireRules.Forecast(1000.0, 117.5, 2, 100.0, NoCover.None);
            return new ActiveFire(3, 0f, 0f, 10, 4, forecast);
        }

        // Not saved in time: same distance, quality 25 -> control 56 s, the crew comes at 70.5 s.
        private static ActiveFire LostFire()
        {
            FireForecast forecast = FireRules.Forecast(1000.0, 117.5, 2, 25.0, NoCover.None);
            return new ActiveFire(3, 0f, 0f, 10, 4, forecast);
        }

        [Fact]
        public void Saved_fire_damage_does_not_grow_after_the_crew_arrives()
        {
            ActiveFire fire = SavedLateFire();
            Assert.True(fire.WillBeSaved);

            fire.Advance(70.5); // arrival
            double atArrival = fire.Damage;
            Assert.True(atArrival > 0.0);
            Assert.Equal(Damage.Of(70.5, 106.0), atArrival, 9);

            fire.Advance(5.0);
            Assert.Equal(atArrival, fire.Damage, 9);

            fire.Advance(10.0); // saved at 84.5 s
            Assert.Equal(FirePhase.Saved, fire.Phase);
            Assert.Equal(atArrival, fire.Damage, 9);
        }

        [Fact]
        public void Saved_before_the_arrival_damage_is_the_time_burned_so_far()
        {
            ActiveFire fire = SavedLateFire();
            fire.Advance(35.0);
            Assert.Equal(Damage.Of(35.0, 106.0), fire.Damage, 9);
            Assert.Equal(0.0, fire.Damage, 9); // 35 s is 33 % of 106 s: no damage yet
        }

        [Fact]
        public void Lost_fire_damage_grows_to_1()
        {
            ActiveFire fire = LostFire();
            Assert.False(fire.WillBeSaved);

            fire.Advance(80.0);
            double at80 = fire.Damage;
            fire.Advance(10.0);
            Assert.True(fire.Damage > at80);

            fire.Advance(16.0); // 106 s = limit
            Assert.Equal(FirePhase.Lost, fire.Phase);
            Assert.Equal(1.0, fire.Damage, 9);
        }

        [Fact]
        public void Small_fire_has_no_damage()
        {
            ActiveFire fire = ActiveFire.Small(3, 0f, 0f, 10, 60.0);
            fire.Advance(100.0);
            Assert.Equal(0.0, fire.Damage, 9);
        }

        [Theory]
        [InlineData(0.0, 0.0)]
        [InlineData(-1.0, 0.0)]
        [InlineData(double.NaN, 0.0)]
        [InlineData(1.0, 1.0)]
        [InlineData(2.0, 1.0)]
        public void Look_at_the_ends(double share, double look) => Assert.Equal(look, Damage.Look(share), 9);

        [Fact]
        public void Every_damage_can_be_seen_and_a_larger_one_looks_darker()
        {
            Assert.True(Damage.Look(0.01) > 0.4);
            Assert.True(Damage.Look(0.5) > Damage.Look(0.15));
        }
    }
}
