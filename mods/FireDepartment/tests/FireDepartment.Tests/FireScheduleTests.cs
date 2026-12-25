using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireScheduleTests
    {
        [Fact]
        public void Grace_after_the_first_station_is_three_full_months()
        {
            var s = new FireSchedule();
            s.Begin(0);
            s.StationOpened(2, 28);
            Assert.Equal(NoFires.Grace, s.Blocker(5, FireFrequency.Normal, 500, 27));
            Assert.Equal(NoFires.None, s.Blocker(5, FireFrequency.Normal, 500, 28));
        }

        private const int SimulationMonths = 10000;
        private const int SimulationSeed = 20260101;
        private const int SimulationSeedWithLimit = 20260202;
        private const int FireLifeDays = 60; // a fire lasts about 120 s of game time = 60 days

        [Fact]
        public void Nothing_happens_before_begin()
        {
            var s = new FireSchedule();
            var dice = new FixedDice(0.0);
            Assert.False(s.ShouldStart(100, FireFrequency.Normal, 5000, 0, dice));
            Assert.Equal(0, dice.Calls);
            Assert.Equal(-1, s.StartMonth);
        }

        [Fact]
        public void Begin_has_effect_only_once()
        {
            var s = new FireSchedule();
            s.Begin(0);
            s.Begin(5);
            Assert.Equal(0, s.StartMonth);
            Assert.Equal(FireSchedule.GraceMonths, s.GraceEndMonth);
        }

        [Fact]
        public void Grace_without_station_is_12_months()
        {
            var s = new FireSchedule();
            s.Begin(0);
            var dice = new FixedDice(0.0);
            for (int month = 0; month < 12; month++)
            {
                Assert.False(s.ShouldStart(month, FireFrequency.High, 5000, 0, dice));
            }
            Assert.Equal(0, dice.Calls);
            Assert.True(s.ShouldStart(12, FireFrequency.High, 5000, 0, dice));
        }

        [Fact]
        public void Grace_with_station_is_3_months_after_the_station()
        {
            var s = new FireSchedule();
            s.Begin(0);
            s.StationOpened(2);
            Assert.Equal(5, s.GraceEndMonth);
            var dice = new FixedDice(0.0);
            Assert.False(s.ShouldStart(4, FireFrequency.Normal, 500, 0, dice));
            Assert.True(s.ShouldStart(5, FireFrequency.Normal, 500, 0, dice));
        }

        [Fact]
        public void Blocker_tells_why_no_fire_can_start()
        {
            var s = new FireSchedule();
            Assert.Equal(NoFires.Grace, s.Blocker(2, FireFrequency.Normal, 100));
            s.Begin(2);
            Assert.Equal(NoFires.Off, s.Blocker(2, FireFrequency.Off, 50));
            Assert.Equal(NoFires.SmallCity, s.Blocker(2, FireFrequency.Normal, 99));
            Assert.Equal(NoFires.Grace, s.Blocker(13, FireFrequency.Normal, 100));
            Assert.Equal(NoFires.None, s.Blocker(14, FireFrequency.Normal, 100));
            Assert.Equal(NoFires.SmallCity, s.Blocker(14, FireFrequency.Low, 99));
        }

        [Fact]
        public void Station_after_the_grace_end_does_not_extend_it()
        {
            var s = new FireSchedule();
            s.Begin(0);
            s.StationOpened(20);
            Assert.Equal(12, s.GraceEndMonth);
        }

        [Fact]
        public void Station_opened_has_effect_only_once()
        {
            var s = new FireSchedule();
            s.Begin(0);
            s.StationOpened(2);
            s.StationOpened(0);
            Assert.Equal(5, s.GraceEndMonth);
            Assert.True(s.StationSeen);
        }

        [Fact]
        public void Station_opened_before_begin_starts_the_grace_period()
        {
            var s = new FireSchedule();
            s.StationOpened(4);
            Assert.Equal(4, s.StartMonth);
            Assert.Equal(7, s.GraceEndMonth);
            s.Begin(20);
            Assert.Equal(7, s.GraceEndMonth);
        }

        [Fact]
        public void First_fire_comes_on_the_first_possible_day_without_a_draw()
        {
            var s = new FireSchedule();
            s.Begin(0);
            var dice = new FixedDice(0.999);
            Assert.True(s.ShouldStart(12, FireFrequency.Normal, 100, 0, dice));
            Assert.True(s.FirstFireDone);
            Assert.Equal(0, dice.Calls);
        }

        [Fact]
        public void Off_never_starts_a_fire()
        {
            var s = new FireSchedule();
            s.Begin(0);
            var dice = new FixedDice(0.0);
            for (int month = 0; month < 200; month++)
            {
                Assert.False(s.ShouldStart(month, FireFrequency.Off, 10000, 0, dice));
            }
            Assert.False(s.FirstFireDone);
        }

        [Fact]
        public void Below_100_buildings_no_fire_and_100_buildings_allows_the_first_one()
        {
            var s = new FireSchedule();
            s.Begin(0);
            var dice = new FixedDice(0.0);
            Assert.False(s.ShouldStart(20, FireFrequency.Normal, 99, 0, dice));
            Assert.False(s.FirstFireDone);
            Assert.True(s.ShouldStart(20, FireFrequency.Normal, 100, 0, dice));
        }

        [Fact]
        public void Active_fire_limit_stops_new_fires()
        {
            var s = new FireSchedule();
            s.Begin(0);
            var dice = new FixedDice(0.0);
            Assert.True(s.ShouldStart(12, FireFrequency.High, 500, 0, dice)); // first fire, forced
            // 500 buildings: at most 2 at the same time.
            Assert.False(s.ShouldStart(12, FireFrequency.High, 500, 2, dice));
            Assert.Equal(0, dice.Calls); // the limit is checked before the draw
            Assert.True(s.ShouldStart(12, FireFrequency.High, 500, 1, dice));
        }

        [Fact]
        public void Daily_draw_with_a_high_value_gives_no_fire()
        {
            var s = new FireSchedule();
            s.Begin(0);
            Assert.True(s.ShouldStart(12, FireFrequency.Normal, 2500, 0, new FixedDice(0.0))); // first fire
            Assert.False(s.ShouldStart(13, FireFrequency.Normal, 2500, 0, new FixedDice(0.999)));
        }

        [Fact]
        public void Limit_factor_is_between_085_and_115()
        {
            Near.Assert(0.85, FireSchedule.LimitFactor(new FixedDice(0.0)), 1e-12);
            Near.Assert(1.15, FireSchedule.LimitFactor(new FixedDice(1.0)), 1e-12);
            Near.Assert(1.0, FireSchedule.LimitFactor(new FixedDice(0.5)), 1e-12);
        }

        [Fact]
        public void Ten_thousand_months_at_2500_buildings_match_the_expected_value_within_5_percent()
        {
            var s = new FireSchedule();
            s.Begin(0);
            var dice = new SeededDice(SimulationSeed);
            long fires = 0;
            for (int month = 0; month < SimulationMonths; month++)
            {
                for (int day = 0; day < FireSchedule.DaysPerMonth; day++)
                {
                    if (s.ShouldStart(month, FireFrequency.Normal, 2500, 0, dice)) fires++;
                }
            }
            double expected = FireRules.ExpectedPerMonth(FireFrequency.Normal, 2500) * (SimulationMonths - FireSchedule.GraceMonths);
            Near.Assert(expected, fires, 0.05 * expected);
        }

        [Fact]
        public void Real_durations_at_500_buildings_match_the_expected_value_within_15_percent()
        {
            var s = new FireSchedule();
            s.Begin(0);
            var dice = new SeededDice(SimulationSeedWithLimit);
            var endDays = new List<int>();
            long fires = 0;
            int days = SimulationMonths * FireSchedule.DaysPerMonth;
            for (int day = 0; day < days; day++)
            {
                endDays.RemoveAll(end => end <= day);
                int month = day / FireSchedule.DaysPerMonth;
                if (s.ShouldStart(month, FireFrequency.Normal, 500, endDays.Count, dice))
                {
                    fires++;
                    endDays.Add(day + FireLifeDays);
                }
            }
            double expected = FireRules.ExpectedPerMonth(FireFrequency.Normal, 500) * (SimulationMonths - FireSchedule.GraceMonths);
            Near.Assert(expected, fires, 0.15 * expected);
        }
    }
}
