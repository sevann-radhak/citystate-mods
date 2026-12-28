using System;
using System.Collections.Generic;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    public class KeptRulesTests
    {
        private static LandmarkLot LotAt(int index)
        {
            return new LandmarkLot { Index = index, Kind = "industry" };
        }

        private static RewardsState StateWithLot(int index)
        {
            var state = new RewardsState();
            state.Wonders.Add(new WonderRecord { Id = "brick", StartMonth = 1, Lot = LotAt(index) });
            return state;
        }

        // The matching used in tests: the index of the lot is the index asked for.
        private static bool ByIndex(LandmarkLot lot, int index)
        {
            return lot.Index == index;
        }

        [Fact]
        public void KeyAndModIdAreFixed()
        {
            Assert.Equal("citystate.keep.v1", KeptRules.Key);
            Assert.Equal("6ba638cea7dc4cdfa67d78b2cd7eabe2", KeptRules.ModId);
        }

        [Fact]
        public void EmptySlotGivesNewDictionary()
        {
            bool created;
            var dictionary = KeptRules.DictionaryOf(null, out created);
            Assert.NotNull(dictionary);
            Assert.True(created);
            Assert.Empty(dictionary);
        }

        [Fact]
        public void ExistingDictionaryOfAnotherModIsReusedAndKept()
        {
            var other = new Dictionary<string, Func<int, bool>> { { "other.mod", i => true } };
            bool created;
            var dictionary = KeptRules.DictionaryOf(other, out created);
            Assert.Same(other, dictionary);
            Assert.False(created);
            Assert.True(dictionary.ContainsKey("other.mod"));
        }

        [Fact]
        public void WrongTypeGivesNull()
        {
            bool created;
            Assert.Null(KeptRules.DictionaryOf("not a dictionary", out created));
            Assert.False(created);
        }

        [Fact]
        public void RecordedLotIsKeptAndAnotherLotIsNot()
        {
            RewardsState state = StateWithLot(7);
            Assert.True(KeptRules.IsKept(state, 7, ByIndex));
            Assert.False(KeptRules.IsKept(state, 8, ByIndex));
        }

        [Fact]
        public void BackToNormalRemovesTheProtection()
        {
            RewardsState state = StateWithLot(7);
            state.Wonders.Clear();
            Assert.False(KeptRules.IsKept(state, 7, ByIndex));
        }

        [Fact]
        public void NoCityGivesFalse()
        {
            Assert.False(KeptRules.IsKept(null, 7, ByIndex));
        }

        [Fact]
        public void RecordWithoutLotDoesNotProtect()
        {
            var state = new RewardsState();
            state.Wonders.Add(new WonderRecord { Id = "obelisk", StartMonth = 1, Lot = null });
            Assert.False(KeptRules.IsKept(state, 0, ByIndex));
        }

        [Fact]
        public void NoMatcherGivesFalse()
        {
            Assert.False(KeptRules.IsKept(StateWithLot(7), 7, null));
        }
    }
}
