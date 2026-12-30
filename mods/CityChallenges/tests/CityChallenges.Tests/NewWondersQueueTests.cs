using System;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7, step H: the queue of the monuments and the newWonders list. No game types.</summary>
    public class NewWondersQueueTests
    {
        private static WonderCatalog Catalog()
        {
            return WonderCatalog.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "wonders.json")));
        }

        private static RewardsState City(int highest)
        {
            return new RewardsState { HighestLevel = highest, Path = PathIds.Industry, AskedPath = true };
        }

        private static Func<string, WonderPresence> All(WonderPresence value)
        {
            return wonder => value;
        }

        private static WonderStep Run(RewardsState state, int month, Func<string, WonderPresence> presence, bool notices = true, bool firstCheck = false)
        {
            return WonderMonth.Run(state, Catalog(), 0, month, presence, notices, null, firstCheck);
        }

        [Fact]
        public void A_city_without_the_list_gets_one_card_and_all_five_marks()
        {
            var state = City(highest: 5);
            WonderStep step = Run(state, 150, All(WonderPresence.Absent));

            Assert.Equal(new[] { "lighthouse" }, step.Notices.Select(n => n.WonderId).ToArray());
            Assert.Equal(5, state.NewWonders.Count);
            Assert.True(state.NewWondersKnown);
        }

        [Fact]
        public void A_city_with_an_empty_list_gets_every_due_card_lower_level_first()
        {
            var state = City(highest: 5);
            state.NewWondersKnown = true;
            WonderStep step = Run(state, 150, All(WonderPresence.Absent));

            Assert.Equal(new[] { "obelisk", "stonehenge", "moai", "pisa", "lighthouse" }, step.Notices.Select(n => n.WonderId).ToArray());
            Assert.Equal(5, state.NewWonders.Count);
        }

        [Fact]
        public void With_nothing_due_in_the_first_step_the_first_check_month_gives_one_card_and_five_marks()
        {
            var state = City(highest: 0);
            WonderStep first = Run(state, 150, All(WonderPresence.Unknown));
            Assert.Empty(first.Notices);
            Assert.True(state.NewWondersKnown);
            Assert.Empty(state.NewWonders);

            state.HighestLevel = 5;
            WonderStep check = Run(state, 151, All(WonderPresence.Absent), notices: true, firstCheck: true);
            Assert.Equal(new[] { "lighthouse" }, check.Notices.Select(n => n.WonderId).ToArray());
            Assert.Equal(5, state.NewWonders.Count);
        }

        [Fact]
        public void Notices_off_marks_the_list_and_gives_no_card()
        {
            var state = City(highest: 5);
            state.NewWondersKnown = true;
            WonderStep step = Run(state, 150, All(WonderPresence.Absent), notices: false);

            Assert.Empty(step.Notices);
            Assert.Equal(5, state.NewWonders.Count);
        }

        [Fact]
        public void The_list_is_written_once_known_and_read_back_even_when_empty()
        {
            var state = City(highest: 0);
            state.NewWondersKnown = true;
            string text = RewardsSave.Write(state);
            Assert.Contains("newWonders", text);

            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead(text, out back, out error), error);
            Assert.True(back.NewWondersKnown);
            Assert.Empty(back.NewWonders);
        }

        [Fact]
        public void A_file_without_the_list_is_not_known_and_is_written_without_it()
        {
            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead("{\"format\":\"city-rewards\",\"version\":1,\"highestLevel\":4}", out back, out error), error);
            Assert.False(back.NewWondersKnown);
            Assert.DoesNotContain("newWonders", RewardsSave.Write(back));
        }

        [Fact]
        public void A_wrong_list_is_ignored_alone_with_a_warning_and_the_rest_loads()
        {
            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead("{\"format\":\"city-rewards\",\"version\":1,\"highestLevel\":4,\"newWonders\":\"moai\"}", out back, out error), error);
            Assert.Equal(4, back.HighestLevel);
            Assert.False(back.NewWondersKnown);
            Assert.NotNull(back.ReadWarning);
        }
    }
}
