using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The rules of the world wonders: price, stage, months left, state and start.</summary>
    public class WonderRulesTests
    {
        private static WonderDefinition Lighthouse()
        {
            return new WonderDefinition("lighthouse", 4, 3, 100000, new[] { 2, 4, 8 });
        }

        private static WonderRecord Record(int start)
        {
            return new WonderRecord { Id = "lighthouse", StartMonth = start };
        }

        private static RewardsState Usable(int highest = 4)
        {
            return new RewardsState { HighestLevel = highest, Path = PathIds.Industry };
        }

        private static WonderFacts Ready()
        {
            return new WonderFacts { Month = 500, TaxIncome = 3200, Balance = 200000, Presence = WonderPresence.Absent };
        }

        [Theory]
        [InlineData(3200, 100000)]
        [InlineData(48000, 144000)]
        [InlineData(74000, 222000)]
        [InlineData(154000, 462000)]
        [InlineData(0, 100000)]
        [InlineData(-5000, 100000)]
        public void The_price_is_three_months_of_tax_income_and_at_least_the_minimum(double income, double price)
        {
            Assert.Equal(price, WonderRules.Price(Lighthouse(), income));
        }

        [Fact]
        public void The_price_is_not_a_number_when_the_income_is_not_one()
        {
            Assert.True(double.IsNaN(WonderRules.Price(Lighthouse(), double.NaN)));
            Assert.True(double.IsNaN(WonderRules.Price(Lighthouse(), double.PositiveInfinity)));
        }

        [Theory]
        [InlineData(500000, 400000, false, true)]
        [InlineData(500000, 400000, true, true)]
        [InlineData(500000, 500000, false, false)]
        [InlineData(500000, 500000, true, false)]
        [InlineData(500000, 450000, false, false)]
        [InlineData(double.NaN, 400000, false, false)]
        [InlineData(500000, double.NaN, false, true)]
        [InlineData(500000, double.NaN, true, false)]
        public void A_payment_counts_when_the_balance_went_down_by_the_price(double before, double after, bool failed, bool paid)
        {
            Assert.Equal(paid, WonderRules.Paid(before, after, 100000, failed));
        }

        [Fact]
        public void A_price_of_zero_is_never_paid()
        {
            Assert.False(WonderRules.Paid(500000, 500000, 0, false));
            Assert.False(WonderRules.Paid(500000, 500000, double.NaN, false));
        }

        [Theory]
        [InlineData(100, 1)]
        [InlineData(101, 1)]
        [InlineData(102, 2)]
        [InlineData(103, 2)]
        [InlineData(104, 3)]
        [InlineData(107, 3)]
        [InlineData(108, 4)]
        [InlineData(600, 4)]
        public void The_stage_follows_the_months_since_the_start(int month, int stage)
        {
            Assert.Equal(stage, WonderRules.StageOf(Lighthouse(), Record(100), month));
        }

        [Fact]
        public void A_start_in_the_future_is_stage_one()
        {
            Assert.Equal(1, WonderRules.StageOf(Lighthouse(), Record(100), 90));
        }

        [Fact]
        public void A_start_that_is_not_known_is_complete_and_an_unknown_month_is_stage_one()
        {
            Assert.Equal(4, WonderRules.StageOf(Lighthouse(), Record(-1), 500));
            Assert.Equal(1, WonderRules.StageOf(Lighthouse(), Record(100), -1));
        }

        [Fact]
        public void The_months_left_count_down_to_zero()
        {
            Assert.Equal(8, WonderRules.MonthsLeft(Lighthouse(), Record(100), 100));
            Assert.Equal(5, WonderRules.MonthsLeft(Lighthouse(), Record(100), 103));
            Assert.Equal(0, WonderRules.MonthsLeft(Lighthouse(), Record(100), 108));
            Assert.Equal(0, WonderRules.MonthsLeft(Lighthouse(), Record(-1), 108));
        }

        [Fact]
        public void An_unreadable_state_is_unreadable()
        {
            Assert.Equal(WonderStatus.Unreadable, WonderRules.StatusOf(Lighthouse(), null, 4, Ready()));
            var broken = new RewardsState { Unreadable = "{}", HighestLevel = 4, Path = PathIds.Industry };
            Assert.Equal(WonderStatus.Unreadable, WonderRules.StatusOf(Lighthouse(), broken, 4, Ready()));
        }

        [Fact]
        public void A_record_gives_building_then_complete()
        {
            var state = Usable();
            state.Wonders.Add(Record(100));
            var facts = new WonderFacts { Month = 103, Presence = WonderPresence.Unknown };
            Assert.Equal(WonderStatus.Building, WonderRules.StatusOf(Lighthouse(), state, 4, facts));

            facts.Month = 108;
            Assert.Equal(WonderStatus.Complete, WonderRules.StatusOf(Lighthouse(), state, 4, facts));
        }

        [Fact]
        public void A_record_whose_object_is_absent_is_not_building_and_falls_to_the_next_rows()
        {
            var state = Usable();
            state.Wonders.Add(Record(100));
            Assert.Equal(WonderStatus.Ready, WonderRules.StatusOf(Lighthouse(), state, 4, Ready()));
        }

        [Fact]
        public void An_object_without_a_record_is_complete()
        {
            var facts = Ready();
            facts.Presence = WonderPresence.Present;
            Assert.Equal(WonderStatus.Complete, WonderRules.StatusOf(Lighthouse(), Usable(1), 1, facts));
        }

        [Fact]
        public void A_low_level_is_locked_even_with_money_and_a_path()
        {
            Assert.Equal(WonderStatus.Locked, WonderRules.StatusOf(Lighthouse(), Usable(3), 2, Ready()));
        }

        [Fact]
        public void No_path_is_need_path()
        {
            var state = new RewardsState { HighestLevel = 4 };
            Assert.Equal(WonderStatus.NeedsPath, WonderRules.StatusOf(Lighthouse(), state, 4, Ready()));
        }

        [Fact]
        public void Unknown_values_are_not_known()
        {
            var unknownPresence = Ready();
            unknownPresence.Presence = WonderPresence.Unknown;
            Assert.Equal(WonderStatus.NotKnown, WonderRules.StatusOf(Lighthouse(), Usable(), 4, unknownPresence));

            var noMonth = Ready();
            noMonth.Month = -1;
            Assert.Equal(WonderStatus.NotKnown, WonderRules.StatusOf(Lighthouse(), Usable(), 4, noMonth));

            var noIncome = Ready();
            noIncome.TaxIncome = double.NaN;
            Assert.Equal(WonderStatus.NotKnown, WonderRules.StatusOf(Lighthouse(), Usable(), 4, noIncome));

            var noBalance = Ready();
            noBalance.Balance = double.NaN;
            Assert.Equal(WonderStatus.NotKnown, WonderRules.StatusOf(Lighthouse(), Usable(), 4, noBalance));
        }

        [Fact]
        public void Too_little_money_is_no_money()
        {
            var facts = Ready();
            facts.Balance = 99999;
            Assert.Equal(WonderStatus.NoMoney, WonderRules.StatusOf(Lighthouse(), Usable(), 4, facts));
        }

        [Fact]
        public void A_balance_equal_to_the_price_is_ready()
        {
            var facts = Ready();
            facts.Balance = 100000;
            Assert.Equal(WonderStatus.Ready, WonderRules.StatusOf(Lighthouse(), Usable(), 4, facts));
        }

        [Fact]
        public void The_order_of_the_rows_decides_between_two_true_rows()
        {
            var unknownAndLocked = Ready();
            unknownAndLocked.Presence = WonderPresence.Unknown;
            Assert.Equal(WonderStatus.Locked, WonderRules.StatusOf(Lighthouse(), Usable(2), 2, unknownAndLocked));

            var unknownAndNoPath = Ready();
            unknownAndNoPath.Presence = WonderPresence.Unknown;
            Assert.Equal(WonderStatus.NeedsPath, WonderRules.StatusOf(Lighthouse(), new RewardsState { HighestLevel = 4 }, 4, unknownAndNoPath));
        }

        [Fact]
        public void The_higher_of_the_file_and_the_medals_counts_for_the_level()
        {
            Assert.Equal(WonderStatus.Ready, WonderRules.StatusOf(Lighthouse(), Usable(4), 2, Ready()));
        }

        [Fact]
        public void Start_adds_the_record_and_the_asked_id_once()
        {
            var state = Usable();
            WonderRules.Start(state, "lighthouse", 700);
            WonderRules.Start(state, "lighthouse", 800);

            Assert.Single(state.Wonders);
            Assert.Equal(800, state.Wonders[0].StartMonth);
            Assert.Single(state.AskedWonders);
            Assert.Equal("lighthouse", state.AskedWonders[0]);
        }
    }
}
