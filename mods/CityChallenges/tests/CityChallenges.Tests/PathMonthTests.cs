using System;
using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>P2 (no path, no effect), P5 to P9 (payment, limit, festival, switch), P11 (notice), P12 (level kept).</summary>
    public class PathMonthTests
    {
        private const double Tolerance = 1e-6;

        /// <summary>A month with clear numbers: industry base 10,000; commerce 20,000; middle 30,000; education 5,000; traffic 4,000 + transit 1,000.</summary>
        private static PathReading Reading(int month = 12, double tax = 100000, double interest = 1000)
        {
            var reading = new PathReading
            {
                TotalMonths = month,
                Population = 50000,
                DebtInterest = interest,
                TotalTaxRevenue = tax,
                TaxIndustry = 10000,
                TaxCommerce = 20000,
                TaxMiddle = 30000,
                ExpensesEducation = 5000,
                ExpensesTraffic = 4000,
                TransitCost = 1000,
                LastLCMigration = 100,
                LastMCMigration = 50
            };
            reading.Classes[0] = new ClassReading { Population = 30000, Demand = 10, MaxDemand = 100 };
            reading.Classes[1] = new ClassReading { Population = 15000, Demand = 0, MaxDemand = 100 };
            reading.Classes[2] = new ClassReading { Population = 5000, Demand = 0, MaxDemand = 100 };
            return reading;
        }

        private static RewardsState WithPath(string path, int highest = 3)
        {
            return new RewardsState { Path = path, HighestLevel = highest, PathMonth = 0, AskedPath = true };
        }

        [Fact]
        public void P2_Without_a_path_nothing_is_paid_and_no_festival_comes()
        {
            var state = new RewardsState { HighestLevel = 5, AskedPath = true };
            PathsStep step = PathsMonth.Run(state, Reading(month: 12), 5, true, true);

            Assert.Equal(0, step.PaymentTotal);
            Assert.Null(step.FestivalDemand);
            Assert.Equal(-1, state.LastPaidMonth);
        }

        [Theory]
        [InlineData(3, PathIds.Industry, 2)]
        [InlineData(5, PathIds.Industry, 4)]
        [InlineData(7, PathIds.Industry, 6)]
        [InlineData(4, PathIds.Commerce, 2)]
        [InlineData(8, PathIds.Middle, 6)]
        [InlineData(3, PathIds.Education, 3)]
        [InlineData(7, PathIds.Education, 9)]
        [InlineData(3, PathIds.Traffic, 3)]
        [InlineData(6, PathIds.Traffic, 6)]
        public void P4_The_path_pays_its_percent_of_its_base(int level, string path, int percent)
        {
            PathReading reading = Reading(month: 13);
            double baseValue = PathsMonth.BaseOf(path, reading);
            PathsStep step = PathsMonth.Run(WithPath(path, level), reading, level, true, false);

            Assert.Equal(percent / 100.0 * baseValue, step.PathPaid, Tolerance);
        }

        [Fact]
        public void P4_The_traffic_base_is_the_expenses_and_the_transit_cost_before_tickets()
        {
            Assert.Equal(5000, PathsMonth.BaseOf(PathIds.Traffic, Reading()), Tolerance);
        }

        [Theory]
        [InlineData(3, 100)]
        [InlineData(5, 200)]
        [InlineData(7, 250)]
        public void P5_The_interest_return_follows_the_step(int level, double expected)
        {
            PathsStep step = PathsMonth.Run(WithPath(PathIds.Industry, level), Reading(month: 13, interest: 1000), level, true, false);
            Assert.Equal(expected, step.InterestPaid, Tolerance);
        }

        [Fact]
        public void P6_Both_money_benefits_are_cut_in_the_same_proportion_above_3_percent()
        {
            // Tax 1,000: the limit is 30. Path 200 (industry, level 3) and interest 100: total 300, so both are cut by a tenth.
            PathsStep step = PathsMonth.Run(WithPath(PathIds.Industry, 3), Reading(month: 13, tax: 1000, interest: 1000), 3, true, false);

            Assert.Equal(20, step.PathPaid, Tolerance);
            Assert.Equal(10, step.InterestPaid, Tolerance);
            Assert.Equal(30, step.PaymentTotal, Tolerance);
        }

        [Fact]
        public void P6_Below_the_limit_nothing_is_cut()
        {
            PathsStep step = PathsMonth.Run(WithPath(PathIds.Industry, 3), Reading(month: 13, tax: 100000, interest: 1000), 3, true, false);
            Assert.Equal(200, step.PathPaid, Tolerance);
            Assert.Equal(100, step.InterestPaid, Tolerance);
        }

        [Fact]
        public void P6_Negative_or_not_finite_tax_counts_as_zero_so_nothing_is_paid()
        {
            PathReading reading = Reading(month: 13, tax: -5);
            PathsStep negative = PathsMonth.Run(WithPath(PathIds.Industry), reading, 3, true, false);
            Assert.Equal(0, negative.PaymentTotal);

            var state = WithPath(PathIds.Industry);
            reading = Reading(month: 13, tax: double.NaN);
            Assert.Equal(0, PathsMonth.Run(state, reading, 3, true, false).PaymentTotal);
        }

        [Fact]
        public void P6_A_value_the_game_could_not_read_counts_as_zero()
        {
            PathReading reading = Reading(month: 13);
            reading.TaxIndustry = double.NaN;
            reading.DebtInterest = double.PositiveInfinity;
            PathsStep step = PathsMonth.Run(WithPath(PathIds.Industry), reading, 3, true, false);

            Assert.Equal(0, step.PathPaid);
            Assert.Equal(0, step.InterestPaid);
        }

        [Fact]
        public void P7_A_month_is_paid_once_and_the_last_paid_month_is_kept()
        {
            var state = WithPath(PathIds.Industry);
            PathsStep first = PathsMonth.Run(state, Reading(month: 13), 3, true, false);
            Assert.Equal(13, state.LastPaidMonth);
            Assert.True(first.PaymentTotal > 0);

            PathsStep again = PathsMonth.Run(state, Reading(month: 13), 3, true, false);
            Assert.Equal(0, again.PaymentTotal);

            PathsStep older = PathsMonth.Run(state, Reading(month: 12), 3, true, false);
            Assert.Equal(0, older.PaymentTotal);
            Assert.Equal(13, state.LastPaidMonth);

            PathsStep next = PathsMonth.Run(state, Reading(month: 14), 3, true, false);
            Assert.True(next.PaymentTotal > 0);
            Assert.Equal(14, state.LastPaidMonth);
        }

        [Fact]
        public void P7_The_last_amounts_are_kept_for_the_window()
        {
            var state = WithPath(PathIds.Industry);
            PathsMonth.Run(state, Reading(month: 13), 3, true, false);

            Assert.Equal(200, state.LastPath, Tolerance);
            Assert.Equal(100, state.LastInterest, Tolerance);
            Assert.Equal(0, state.LastFestival, Tolerance);
        }

        [Fact]
        public void P9_With_the_switch_off_nothing_is_paid_and_no_festival_comes()
        {
            var state = WithPath(PathIds.Industry);
            PathsStep step = PathsMonth.Run(state, Reading(month: 12), 3, false, true);

            Assert.Equal(0, step.PaymentTotal);
            Assert.Null(step.FestivalDemand);
            Assert.Equal(-1, state.LastPaidMonth);
            Assert.Equal(PathIds.Industry, state.Path);
        }

        [Fact]
        public void P9_When_the_switch_is_turned_on_again_the_current_month_is_paid_once()
        {
            var state = WithPath(PathIds.Industry);
            PathsMonth.Run(state, Reading(month: 13), 3, false, false);
            PathsStep step = PathsMonth.Run(state, Reading(month: 14), 3, true, false);

            Assert.True(step.PaymentTotal > 0);
            Assert.Equal(14, state.LastPaidMonth);
        }

        [Fact]
        public void P8_The_festival_is_once_a_year_and_adds_30_days_of_the_daily_base_split_by_population()
        {
            var state = WithPath(PathIds.Industry);
            PathsStep step = PathsMonth.Run(state, Reading(month: 24), 3, true, false);

            double total = 30 * PathsMonth.DailyBaseGrowth(50000);
            Assert.NotNull(step.FestivalDemand);
            Assert.Equal(total * 30000 / 50000, step.FestivalDemand[0], Tolerance);
            Assert.Equal(total * 15000 / 50000, step.FestivalDemand[1], Tolerance);
            Assert.Equal(total * 5000 / 50000, step.FestivalDemand[2], Tolerance);
            Assert.Equal(total, state.LastFestival, Tolerance);
        }

        [Fact]
        public void P8_No_festival_in_a_month_that_is_not_a_year()
        {
            PathsStep step = PathsMonth.Run(WithPath(PathIds.Industry), Reading(month: 13), 3, true, false);
            Assert.Null(step.FestivalDemand);
        }

        [Fact]
        public void P8_No_class_gets_more_than_its_maximum_minus_its_demand()
        {
            PathReading reading = Reading(month: 24);
            reading.Classes[0] = new ClassReading { Population = 30000, Demand = 95, MaxDemand = 100 };
            double[] demand = PathsMonth.FestivalDemand(reading);

            Assert.Equal(5, demand[0], Tolerance);
            Assert.True(demand[1] > 0 && demand[2] > 0);
        }

        [Fact]
        public void P8_A_class_above_its_maximum_gets_nothing()
        {
            PathReading reading = Reading(month: 24);
            reading.Classes[1] = new ClassReading { Population = 15000, Demand = 150, MaxDemand = 100 };
            Assert.Equal(0, PathsMonth.FestivalDemand(reading)[1], Tolerance);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(-10, 5)]
        [InlineData(-5, -5)]
        [InlineData(double.NaN, 3)]
        public void P8_No_festival_when_nobody_moved_in(double lc, double mc)
        {
            PathReading reading = Reading(month: 24);
            reading.LastLCMigration = lc;
            reading.LastMCMigration = mc;
            Assert.Null(PathsMonth.FestivalDemand(reading));
        }

        [Fact]
        public void P8_No_festival_without_people()
        {
            PathReading reading = Reading(month: 24);
            foreach (ClassReading c in reading.Classes) c.Population = 0;
            Assert.Null(PathsMonth.FestivalDemand(reading));
        }

        [Fact]
        public void P8_The_festival_needs_a_path_and_benefits_on()
        {
            Assert.Null(PathsMonth.Run(new RewardsState { HighestLevel = 3, AskedPath = true }, Reading(month: 24), 3, true, true).FestivalDemand);
            Assert.Null(PathsMonth.Run(WithPath(PathIds.Industry), Reading(month: 24), 3, false, true).FestivalDemand);
        }

        [Fact]
        public void P8_The_daily_base_is_3_for_a_small_city_and_9_for_a_big_one_by_smoothstep()
        {
            Assert.Equal(3, PathsMonth.DailyBaseGrowth(0), Tolerance);
            Assert.Equal(3, PathsMonth.DailyBaseGrowth(1000), Tolerance);
            Assert.Equal(6, PathsMonth.DailyBaseGrowth(100500), Tolerance);
            Assert.Equal(9, PathsMonth.DailyBaseGrowth(200000), Tolerance);
            Assert.Equal(9, PathsMonth.DailyBaseGrowth(1000000), Tolerance);
        }

        [Fact]
        public void P8_The_festival_year_is_the_notice_count()
        {
            var state = WithPath(PathIds.Industry);
            PathsStep step = PathsMonth.Run(state, Reading(month: 36), 3, true, true);

            Notice notice = Assert.Single(step.Notices, n => n.Kind == NoticeKind.Festival);
            Assert.Equal(3, notice.Count);
        }

        [Fact]
        public void P11_The_choose_path_notice_is_shown_once_per_city()
        {
            var state = new RewardsState { HighestLevel = 3 };
            PathsStep first = PathsMonth.Run(state, null, 3, true, true);
            Assert.Single(first.Notices, n => n.Kind == NoticeKind.ChoosePath);
            Assert.True(state.AskedPath);

            PathsStep second = PathsMonth.Run(state, null, 3, true, true);
            Assert.Empty(second.Notices);
        }

        [Fact]
        public void P11_Below_level_3_there_is_no_choose_path_notice()
        {
            var state = new RewardsState();
            Assert.Empty(PathsMonth.Run(state, null, 2, true, true).Notices);
            Assert.False(state.AskedPath);
        }

        [Fact]
        public void P11_With_the_notices_off_the_notice_waits_for_them_to_come_on()
        {
            var state = new RewardsState { HighestLevel = 3 };
            Assert.Empty(PathsMonth.Run(state, null, 3, true, false).Notices);
            Assert.False(state.AskedPath);

            Assert.Single(PathsMonth.Run(state, null, 3, true, true).Notices);
        }

        [Fact]
        public void P11_No_notice_once_a_path_is_chosen()
        {
            var state = WithPath(PathIds.Industry);
            state.AskedPath = false;
            Assert.DoesNotContain(PathsMonth.Run(state, null, 3, true, true).Notices, n => n.Kind == NoticeKind.ChoosePath);
        }

        [Fact]
        public void P12_The_highest_level_is_kept_when_the_medals_are_lower()
        {
            var state = new RewardsState { HighestLevel = 6, AskedPath = true };
            PathsMonth.Run(state, null, 2, true, false);
            Assert.Equal(6, state.HighestLevel);
        }

        [Fact]
        public void P12_The_file_takes_a_higher_medal_level_and_the_benefit_uses_it()
        {
            var state = WithPath(PathIds.Industry, highest: 3);
            PathsStep step = PathsMonth.Run(state, Reading(month: 13), 7, true, false);

            Assert.Equal(7, state.HighestLevel);
            Assert.Equal(6 / 100.0 * 10000, step.PathPaid, Tolerance);
        }

        [Fact]
        public void P12_An_unknown_medal_level_uses_the_file()
        {
            var state = WithPath(PathIds.Industry, highest: 5);
            PathsStep step = PathsMonth.Run(state, Reading(month: 13), -1, true, false);

            Assert.Equal(5, state.HighestLevel);
            Assert.Equal(4 / 100.0 * 10000, step.PathPaid, Tolerance);
        }

        [Fact]
        public void An_unreadable_file_changes_nothing()
        {
            var state = new RewardsState { Unreadable = "{}", HighestLevel = 3 };
            PathsStep step = PathsMonth.Run(state, Reading(month: 13), 7, true, true);

            Assert.Equal(0, step.PaymentTotal);
            Assert.Empty(step.Notices);
            Assert.Equal(3, state.HighestLevel);
        }

        [Fact]
        public void A_path_is_paid_only_to_the_city_once_per_monthly_event_even_with_two_calls()
        {
            var state = WithPath(PathIds.Education);
            double total = 0;
            for (int i = 0; i < 3; i++) total += PathsMonth.Run(state, Reading(month: 13), 3, true, false).PaymentTotal;
            Assert.Equal(3 / 100.0 * 5000 + 0.1 * 1000, total, Tolerance);
        }
    }
}
