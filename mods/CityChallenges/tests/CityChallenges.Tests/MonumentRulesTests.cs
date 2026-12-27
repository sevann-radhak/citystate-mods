using System;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The rules of the monuments (no stages, no path for the Obelisk, a level for the Stonehenge).</summary>
    public class MonumentRulesTests
    {
        private static WonderDefinition Obelisk()
        {
            return new WonderDefinition("obelisk", 0, 0, 10000, new int[0], isMonument: true, needsPath: false);
        }

        private static WonderDefinition Stonehenge()
        {
            return new WonderDefinition("stonehenge", 1, 0, 30000, new int[0], isMonument: true, needsPath: false);
        }

        private static WonderDefinition Lighthouse()
        {
            return new WonderDefinition("lighthouse", 4, 3, 100000, new[] { 2, 4, 8 });
        }

        /// <summary>A usable city with no path chosen and the given highest level.</summary>
        private static RewardsState City(int highest = 0)
        {
            return new RewardsState { HighestLevel = highest, Path = null };
        }

        private static WonderFacts Facts(WonderPresence presence = WonderPresence.Absent, int month = 500,
            double income = 3200, double balance = 200000)
        {
            return new WonderFacts { Month = month, TaxIncome = income, Balance = balance, Presence = presence };
        }

        [Fact]
        public void A_monument_has_no_stages_so_no_build_months_and_one_stage()
        {
            Assert.Equal(0, Obelisk().BuildMonths);
            Assert.Equal(1, Obelisk().StageCount);
            Assert.True(Obelisk().IsMonument);
            Assert.False(Obelisk().NeedsPath);
        }

        [Fact]
        public void A_wonder_defaults_to_a_path_and_is_not_a_monument()
        {
            Assert.False(Lighthouse().IsMonument);
            Assert.True(Lighthouse().NeedsPath);
        }

        [Fact]
        public void The_obelisk_costs_its_minimum_whatever_the_tax_income()
        {
            Assert.Equal(10000, WonderRules.Price(Obelisk(), 3200));
            Assert.Equal(10000, WonderRules.Price(Obelisk(), 0));
            Assert.Equal(10000, WonderRules.Price(Obelisk(), 154000));
        }

        [Fact]
        public void The_obelisk_is_ready_with_no_level_medal_minus_one_and_no_path()
        {
            WonderStatus status = WonderRules.StatusOf(Obelisk(), City(highest: 0), -1, Facts());
            Assert.Equal(WonderStatus.Ready, status);
        }

        [Fact]
        public void The_obelisk_is_ready_with_a_medal_level_of_zero_too()
        {
            Assert.Equal(WonderStatus.Ready, WonderRules.StatusOf(Obelisk(), City(highest: 0), 0, Facts()));
        }

        [Fact]
        public void The_obelisk_needs_money_below_its_price()
        {
            WonderStatus status = WonderRules.StatusOf(Obelisk(), City(), -1, Facts(balance: 9999));
            Assert.Equal(WonderStatus.NoMoney, status);
        }

        [Fact]
        public void The_obelisk_is_ready_when_the_balance_equals_its_price()
        {
            Assert.Equal(WonderStatus.Ready, WonderRules.StatusOf(Obelisk(), City(), -1, Facts(balance: 10000)));
        }

        [Fact]
        public void The_obelisk_is_complete_in_the_month_of_its_start()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "obelisk", StartMonth = 500 });
            WonderStatus status = WonderRules.StatusOf(Obelisk(), state, -1, Facts(WonderPresence.Unknown, month: 500));
            Assert.Equal(WonderStatus.Complete, status);
        }

        [Fact]
        public void The_obelisk_is_complete_with_an_unknown_month()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "obelisk", StartMonth = 500 });
            WonderStatus status = WonderRules.StatusOf(Obelisk(), state, -1, Facts(WonderPresence.Unknown, month: -1));
            Assert.Equal(WonderStatus.Complete, status);
        }

        [Fact]
        public void The_obelisk_is_complete_with_an_unknown_start()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "obelisk", StartMonth = -1 });
            WonderStatus status = WonderRules.StatusOf(Obelisk(), state, -1, Facts(WonderPresence.Unknown));
            Assert.Equal(WonderStatus.Complete, status);
        }

        [Fact]
        public void The_obelisk_is_not_known_when_the_presence_cannot_be_read()
        {
            WonderStatus status = WonderRules.StatusOf(Obelisk(), City(), -1, Facts(WonderPresence.Unknown));
            Assert.Equal(WonderStatus.NotKnown, status);
        }

        [Fact]
        public void The_stonehenge_is_locked_at_level_zero_and_ready_at_level_one()
        {
            Assert.Equal(WonderStatus.Locked, WonderRules.StatusOf(Stonehenge(), City(highest: 0), 0, Facts()));
            Assert.Equal(WonderStatus.Ready, WonderRules.StatusOf(Stonehenge(), City(highest: 1), 1, Facts()));
        }

        [Fact]
        public void The_stonehenge_needs_no_path()
        {
            Assert.Equal(WonderStatus.Ready, WonderRules.StatusOf(Stonehenge(), City(highest: 1), 1, Facts()));
        }

        [Fact]
        public void The_lighthouse_still_needs_its_path_and_its_level()
        {
            Assert.Equal(WonderStatus.NeedsPath, WonderRules.StatusOf(Lighthouse(), City(highest: 4), 4, Facts()));
            Assert.Equal(WonderStatus.Locked, WonderRules.StatusOf(Lighthouse(), City(highest: 3), 3, Facts()));
        }

        [Fact]
        public void A_monument_price_is_not_a_number_when_the_tax_income_is_not_known()
        {
            Assert.Equal(WonderStatus.NotKnown, WonderRules.StatusOf(Obelisk(), City(), -1, Facts(income: double.NaN)));
        }

        [Fact]
        public void Months_left_of_a_complete_monument_is_zero()
        {
            var record = new WonderRecord { Id = "obelisk", StartMonth = 500 };
            Assert.Equal(0, WonderRules.MonthsLeft(Obelisk(), record, 500));
            Assert.Equal(0, WonderRules.MonthsLeft(Obelisk(), record, 900));
        }

        [Fact]
        public void A_monument_has_stage_one_at_the_start_and_the_last_stage_as_complete()
        {
            var record = new WonderRecord { Id = "obelisk", StartMonth = 500 };
            Assert.Equal(1, WonderRules.StageOf(Obelisk(), record, 500));
            Assert.Equal(1, WonderRules.StageOf(Obelisk(), record, 900));
        }

        [Fact]
        public void Start_adds_a_record_for_a_monument_and_asks_once()
        {
            var state = City();
            WonderRules.Start(state, "obelisk", 700);
            WonderRules.Start(state, "obelisk", 800);

            Assert.Single(state.Wonders);
            Assert.Equal(800, state.Wonders[0].StartMonth);
            Assert.Single(state.AskedWonders);
        }
    }
}
