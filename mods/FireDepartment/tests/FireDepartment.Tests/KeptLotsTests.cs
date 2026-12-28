using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class KeptLotsTests
    {
        private static Func<string, object> Key(object value) => key => key == KeptLots.Key ? value : null;

        private static Func<string, object> Offers(params (string Mod, Func<int, bool> Check)[] offers)
        {
            var map = new Dictionary<string, Func<int, bool>>();
            foreach (var (mod, check) in offers) map[mod] = check;
            return Key(map);
        }

        [Fact]
        public void The_key_is_citystate_keep_v1()
        {
            Assert.Equal("citystate.keep.v1", KeptLots.Key);
        }

        [Fact]
        public void No_key_means_no_protected_lot()
        {
            var problems = new List<string>();
            Assert.False(KeptLots.IsKept(5, key => null, problems.Add));
            Assert.Empty(problems);
        }

        [Fact]
        public void A_key_of_another_type_is_false_and_is_reported()
        {
            var problems = new List<string>();
            Assert.False(KeptLots.IsKept(5, Key("not a dictionary"), problems.Add));
            Assert.Single(problems);
        }

        [Fact]
        public void A_read_that_throws_is_false_and_is_reported()
        {
            var problems = new List<string>();
            Assert.False(KeptLots.IsKept(5, key => throw new InvalidOperationException("boom"), problems.Add));
            Assert.Single(problems);
        }

        [Fact]
        public void A_protected_lot_is_true_and_another_lot_is_false()
        {
            Func<string, object> read = Offers(("city-challenges", i => i == 5));
            Assert.True(KeptLots.IsKept(5, read, null));
            Assert.False(KeptLots.IsKept(6, read, null));
        }

        [Fact]
        public void A_negative_lot_is_never_protected()
        {
            Assert.False(KeptLots.IsKept(-1, Offers(("m", i => true)), null));
        }

        [Fact]
        public void Two_entries_one_true_is_enough()
        {
            Func<string, object> read = Offers(("first", i => false), ("second", i => i == 7));
            Assert.True(KeptLots.IsKept(7, read, null));
            Assert.False(KeptLots.IsKept(8, read, null));
        }

        [Fact]
        public void An_offer_that_throws_counts_as_false_and_the_others_still_count()
        {
            var problems = new List<string>();
            Func<string, object> read = Offers(("bad", i => throw new InvalidOperationException()), ("good", i => i == 3));
            Assert.True(KeptLots.IsKept(3, read, problems.Add));
            Assert.Single(problems);
        }

        [Fact]
        public void A_null_offer_is_skipped()
        {
            Func<string, object> read = Offers(("empty", null), ("good", i => i == 2));
            Assert.True(KeptLots.IsKept(2, read, null));
        }

        [Fact]
        public void A_protected_lot_that_would_be_lost_is_damaged()
        {
            Assert.Equal(FireOutcome.Damaged, KeptLots.Outcome(true, FireOutcome.Lost));
        }

        [Fact]
        public void Other_outcomes_and_other_lots_do_not_change()
        {
            Assert.Equal(FireOutcome.Lost, KeptLots.Outcome(false, FireOutcome.Lost));
            Assert.Equal(FireOutcome.Saved, KeptLots.Outcome(true, FireOutcome.Saved));
            Assert.Equal(FireOutcome.Damaged, KeptLots.Outcome(true, FireOutcome.Damaged));
        }

        [Fact]
        public void A_protected_lot_damage_is_at_most_moderate()
        {
            Assert.Equal(Damage.Moderate, KeptLots.Cap(true, 0.95), 6);
            Assert.Equal(0.5, KeptLots.Cap(true, 0.5), 6);
        }

        [Fact]
        public void Damage_of_an_ordinary_lot_is_not_capped()
        {
            Assert.Equal(0.95, KeptLots.Cap(false, 0.95), 6);
        }

        [Fact]
        public void The_option_is_shown_only_when_an_offer_exists()
        {
            Assert.False(KeptLots.HasOffers(key => null));
            Assert.False(KeptLots.HasOffers(Key("text")));
            Assert.False(KeptLots.HasOffers(Key(new Dictionary<string, Func<int, bool>>())));
            Assert.True(KeptLots.HasOffers(Offers(("m", i => true))));
        }
    }
}
