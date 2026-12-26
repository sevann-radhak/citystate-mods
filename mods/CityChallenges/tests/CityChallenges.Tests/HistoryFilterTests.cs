using System;
using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    public class HistoryFilterTests
    {
        [Fact]
        public void NotFromHistory_is_smalllife_only()
        {
            Assert.Equal(new[] { "smalllife" }, HistoryFilter.NotFromHistory);
        }

        [Fact]
        public void Removes_medal_counters_and_awards_of_smalllife_and_keeps_the_rest()
        {
            var state = new CityState();
            state.Medals["smalllife"] = new MedalRecord { ChallengeId = "smalllife", Level = MedalLevel.Gold, Month = 20, FromHistory = true };
            state.Medals["health"] = new MedalRecord { ChallengeId = "health", Level = MedalLevel.Bronze, Month = 20, FromHistory = true };
            int[] counters = state.CountersFor("smalllife");
            counters[0] = 5; counters[1] = 6; counters[2] = 7;
            state.CountersFor("health")[0] = 4;

            var awards = new List<MedalAward>
            {
                new MedalAward("smalllife", MedalLevel.Gold, 20, false, true),
                new MedalAward("health", MedalLevel.Bronze, 20, false, true)
            };

            List<MedalAward> result = HistoryFilter.Apply(state, awards);

            Assert.Same(awards, result);
            Assert.Single(result);
            Assert.Equal("health", result[0].ChallengeId);
            Assert.False(state.Medals.ContainsKey("smalllife"));
            Assert.True(state.Medals.ContainsKey("health"));
            Assert.Equal(new[] { 0, 0, 0 }, state.CountersFor("smalllife"));
            Assert.Equal(4, state.CountersFor("health")[0]);
        }

        [Fact]
        public void Works_when_smalllife_is_not_there()
        {
            var state = new CityState();
            var awards = new List<MedalAward> { new MedalAward("health", MedalLevel.Bronze, 3, false, true) };

            HistoryFilter.Apply(state, awards);

            Assert.Single(awards);
            Assert.Equal(new[] { 0, 0, 0 }, state.CountersFor("smalllife"));
        }

        [Fact]
        public void Null_arguments_are_rejected()
        {
            Assert.Throws<ArgumentNullException>(() => HistoryFilter.Apply(null, new List<MedalAward>()));
            Assert.Throws<ArgumentNullException>(() => HistoryFilter.Apply(new CityState(), null));
        }
    }
}
