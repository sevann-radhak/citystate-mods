using System;
using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The order of a build: place, pay, record; and each failure leaves the city as it was.</summary>
    public class WonderBuildTests
    {
        private static readonly WonderDefinition Lighthouse = new WonderDefinition("lighthouse", 4, 3, 100000, new[] { 2, 4, 8 });

        private static RewardsState City()
        {
            return new RewardsState { HighestLevel = 4, Path = PathIds.Industry };
        }

        private static WonderFacts Ready()
        {
            return new WonderFacts { Month = 500, TaxIncome = 3200, Balance = 200000, Presence = WonderPresence.Absent };
        }

        private static BuildOutcome Build(RewardsState state, List<string> calls, Func<bool> place, Func<bool> pay,
            WonderFacts facts = null, double price = 100000, int medal = 0)
        {
            return WonderBuild.Run(state, Lighthouse, medal, facts ?? Ready(), price,
                () => { calls.Add("place"); return place(); },
                () => { calls.Add("pay"); return pay(); },
                () => calls.Add("undo"));
        }

        [Fact]
        public void A_build_places_then_pays_then_records()
        {
            var calls = new List<string>();
            var state = City();
            BuildOutcome outcome = Build(state, calls, () => true, () => true);

            Assert.Equal(BuildOutcome.Built, outcome);
            Assert.Equal(new[] { "place", "pay" }, calls.ToArray());
            Assert.Single(state.Wonders);
            Assert.Equal(500, state.Wonders[0].StartMonth);
            Assert.Contains("lighthouse", state.AskedWonders);
        }

        [Fact]
        public void A_refused_place_takes_no_money_and_records_nothing()
        {
            var calls = new List<string>();
            var state = City();
            BuildOutcome outcome = Build(state, calls, () => false, () => true);

            Assert.Equal(BuildOutcome.Refused, outcome);
            Assert.Equal(new[] { "place" }, calls.ToArray());
            Assert.Empty(state.Wonders);
        }

        [Fact]
        public void A_place_that_throws_counts_as_refused()
        {
            var calls = new List<string>();
            var state = City();
            BuildOutcome outcome = Build(state, calls, () => { throw new InvalidOperationException(); }, () => true);

            Assert.Equal(BuildOutcome.Refused, outcome);
            Assert.Equal(new[] { "place" }, calls.ToArray());
            Assert.Empty(state.Wonders);
        }

        [Fact]
        public void A_failed_payment_is_undone_and_records_nothing()
        {
            var calls = new List<string>();
            var state = City();
            BuildOutcome outcome = Build(state, calls, () => true, () => false);

            Assert.Equal(BuildOutcome.PaymentFailed, outcome);
            Assert.Equal(new[] { "place", "pay", "undo" }, calls.ToArray());
            Assert.Empty(state.Wonders);
            Assert.Empty(state.AskedWonders);
        }

        [Fact]
        public void A_payment_that_throws_is_a_failed_payment()
        {
            var calls = new List<string>();
            var state = City();
            BuildOutcome outcome = Build(state, calls, () => true, () => { throw new InvalidOperationException(); });

            Assert.Equal(BuildOutcome.PaymentFailed, outcome);
            Assert.Equal(new[] { "place", "pay", "undo" }, calls.ToArray());
            Assert.Empty(state.Wonders);
        }

        [Fact]
        public void An_undo_that_throws_still_records_nothing()
        {
            var state = City();
            BuildOutcome outcome = WonderBuild.Run(state, Lighthouse, 0, Ready(), 100000, () => true, () => false,
                () => { throw new InvalidOperationException(); });

            Assert.Equal(BuildOutcome.PaymentFailed, outcome);
            Assert.Empty(state.Wonders);
        }

        [Fact]
        public void A_build_that_is_not_ready_calls_nothing()
        {
            var calls = new List<string>();
            var locked = new RewardsState { HighestLevel = 2, Path = PathIds.Industry };
            Assert.Equal(BuildOutcome.NotAllowed, Build(locked, calls, () => true, () => true, medal: 2));
            Assert.Empty(calls);

            var building = City();
            building.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 400 });
            var underway = Ready();
            underway.Presence = WonderPresence.Unknown;
            Assert.Equal(BuildOutcome.NotAllowed, Build(building, calls, () => true, () => true, underway));
            Assert.Empty(calls);
        }

        [Fact]
        public void The_balance_below_the_shown_price_calls_nothing()
        {
            var calls = new List<string>();
            var facts = Ready();
            facts.Balance = 150000;
            Assert.Equal(BuildOutcome.NotAllowed, Build(City(), calls, () => true, () => true, facts, price: 160000));
            Assert.Empty(calls);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void A_shown_price_that_is_not_a_number_above_zero_calls_nothing(double price)
        {
            var calls = new List<string>();
            Assert.Equal(BuildOutcome.NotAllowed, Build(City(), calls, () => true, () => true, price: price));
            Assert.Empty(calls);
        }
    }
}
