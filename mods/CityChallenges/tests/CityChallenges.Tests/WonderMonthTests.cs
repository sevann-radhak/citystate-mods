using System;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The monthly step of the world wonders: each row of its table, the monuments, and the notices off.</summary>
    public class WonderMonthTests
    {
        private static WonderCatalog Catalog()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json")));
        }

        private static RewardsState City(int highest = 4, bool path = true)
        {
            return new RewardsState { HighestLevel = highest, Path = path ? PathIds.Industry : null, AskedPath = true };
        }

        /// <summary>The presence of one wonder; every other wonder is Unknown, so only that one changes.</summary>
        private static Func<string, WonderPresence> Only(string id, WonderPresence value)
        {
            return wonder => wonder == id ? value : WonderPresence.Unknown;
        }

        /// <summary>The presence of every wonder the same.</summary>
        private static Func<string, WonderPresence> All(WonderPresence value)
        {
            return wonder => value;
        }

        private static WonderStep Run(RewardsState state, int month, Func<string, WonderPresence> presence,
            bool notices = true, int medal = 0)
        {
            return WonderMonth.Run(state, Catalog(), medal, month, presence, notices);
        }

        private static WonderStep Run(RewardsState state, int month, WonderPresence presence, bool notices = true, int medal = 0)
        {
            return Run(state, month, Only("lighthouse", presence), notices, medal);
        }

        [Fact]
        public void An_unknown_presence_never_removes_a_record()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 100 });
            WonderStep step = Run(state, 150, WonderPresence.Unknown);

            Assert.Single(state.Wonders);
            Assert.Empty(step.Notices);
            Assert.Empty(step.Log);
            Assert.Equal(0, step.FireworksStars);
        }

        [Fact]
        public void An_absent_object_removes_the_record_and_says_it_was_demolished()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 100 });
            WonderStep step = Run(state, 150, WonderPresence.Absent);

            Assert.Empty(state.Wonders);
            Assert.Single(step.Notices);
            Assert.Equal(NoticeKind.WonderGone, step.Notices[0].Kind);
            Assert.Equal("lighthouse", step.Notices[0].WonderId);
            Assert.Single(step.Log);
        }

        [Fact]
        public void A_present_object_without_a_record_gets_a_record_with_no_known_start()
        {
            var state = City();
            WonderStep step = Run(state, 150, WonderPresence.Present);

            Assert.Single(state.Wonders);
            Assert.Equal("lighthouse", state.Wonders[0].Id);
            Assert.Equal(-1, state.Wonders[0].StartMonth);
            Assert.Contains("lighthouse", state.AskedWonders);
            Assert.Empty(step.Notices);
            Assert.Single(step.Log);
        }

        [Fact]
        public void The_done_notice_comes_once_at_the_building_time_with_five_stars()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 100 });

            int notices = 0;
            int stars = 0;
            for (int month = 0; month <= 120; month++)
            {
                WonderStep step = Run(state, 100 + month, WonderPresence.Present);
                notices += step.Notices.Count(n => n.Kind == NoticeKind.WonderDone);
                if (step.FireworksStars > 0) stars = step.FireworksStars;
                if (month == 8) Assert.Equal(NoticePlanner.ChapterGoldStars, step.FireworksStars);
                else Assert.Equal(0, step.FireworksStars);
            }

            Assert.Equal(1, notices);
            Assert.Equal(NoticePlanner.ChapterGoldStars, stars);
        }

        [Fact]
        public void The_ready_notice_comes_once_and_counts_the_level()
        {
            var state = City();
            WonderStep first = Run(state, 150, WonderPresence.Absent);
            WonderStep second = Run(state, 151, WonderPresence.Absent);

            Assert.Single(first.Notices);
            Assert.Equal(NoticeKind.WonderReady, first.Notices[0].Kind);
            Assert.Equal(4, first.Notices[0].Count);
            Assert.Equal("lighthouse", first.Notices[0].WonderId);
            Assert.Empty(second.Notices);
            Assert.Single(state.AskedWonders);
        }

        [Fact]
        public void The_ready_notice_does_not_wait_for_money()
        {
            var state = City();
            WonderStep step = Run(state, 150, WonderPresence.Absent);
            Assert.Single(step.Notices);
        }

        [Fact]
        public void No_ready_notice_below_the_level_or_without_a_path()
        {
            Assert.Empty(Run(City(highest: 3), 150, WonderPresence.Absent).Notices);
            Assert.Empty(Run(City(path: false), 150, WonderPresence.Absent).Notices);
        }

        [Fact]
        public void With_notices_off_the_ready_notice_waits_and_the_records_still_change()
        {
            var state = City();
            WonderStep off = Run(state, 150, WonderPresence.Absent, notices: false);
            Assert.Empty(off.Notices);
            Assert.DoesNotContain("lighthouse", state.AskedWonders);

            WonderStep on = Run(state, 151, WonderPresence.Absent, notices: true);
            Assert.Single(on.Notices);
            Assert.Equal(NoticeKind.WonderReady, on.Notices[0].Kind);
        }

        [Fact]
        public void With_notices_off_the_gone_and_done_rows_still_change_the_records_and_the_fireworks()
        {
            var gone = City();
            gone.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 100 });
            WonderStep removed = Run(gone, 150, WonderPresence.Absent, notices: false);
            Assert.Empty(gone.Wonders);
            Assert.Empty(removed.Notices);

            var done = City();
            done.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 100 });
            WonderStep step = Run(done, 108, WonderPresence.Present, notices: false);
            Assert.Empty(step.Notices);
            Assert.Equal(NoticePlanner.ChapterGoldStars, step.FireworksStars);
        }

        [Fact]
        public void An_unusable_state_or_an_unknown_month_changes_nothing()
        {
            var broken = new RewardsState { Unreadable = "{}", HighestLevel = 4, Path = PathIds.Industry };
            WonderStep step = Run(broken, 150, WonderPresence.Absent);
            Assert.Empty(step.Notices);
            Assert.Empty(broken.AskedWonders);

            var state = City();
            WonderStep unknownMonth = Run(state, -1, WonderPresence.Absent);
            Assert.Empty(unknownMonth.Notices);
            Assert.Empty(state.AskedWonders);
            Assert.Empty(state.Wonders);
        }

        [Fact]
        public void A_null_catalog_gives_an_empty_step()
        {
            WonderStep step = WonderMonth.Run(City(), null, 4, 150, All(WonderPresence.Absent), true);
            Assert.Empty(step.Notices);
            Assert.Equal(0, step.FireworksStars);
        }

        [Fact]
        public void A_monument_has_no_done_notice_and_no_fireworks_in_24_months()
        {
            var state = City(highest: 0, path: false);
            state.Wonders.Add(new WonderRecord { Id = "obelisk", StartMonth = 100 });

            for (int month = 100; month <= 124; month++)
            {
                WonderStep step = Run(state, month, Only("obelisk", WonderPresence.Present));
                Assert.DoesNotContain(step.Notices, n => n.Kind == NoticeKind.WonderDone);
                Assert.Equal(0, step.FireworksStars);
            }
            Assert.Single(state.Wonders);
        }

        [Fact]
        public void A_city_of_level_5_with_a_path_gets_one_ready_notice_a_month_highest_level_first()
        {
            var state = City(highest: 5);

            WonderStep first = Run(state, 150, All(WonderPresence.Absent));
            WonderStep second = Run(state, 151, All(WonderPresence.Absent));
            WonderStep third = Run(state, 152, All(WonderPresence.Absent));
            WonderStep fourth = Run(state, 153, All(WonderPresence.Absent));
            WonderStep fifth = Run(state, 154, All(WonderPresence.Absent));
            WonderStep sixth = Run(state, 155, All(WonderPresence.Absent));

            Assert.Equal(new[] { "lighthouse" }, first.Notices.Select(n => n.WonderId).ToArray());
            Assert.Equal(new[] { "pisa" }, second.Notices.Select(n => n.WonderId).ToArray());
            Assert.Equal(new[] { "moai" }, third.Notices.Select(n => n.WonderId).ToArray());
            Assert.Equal(new[] { "stonehenge" }, fourth.Notices.Select(n => n.WonderId).ToArray());
            Assert.Equal(new[] { "obelisk" }, fifth.Notices.Select(n => n.WonderId).ToArray());
            Assert.Empty(sixth.Notices);
            Assert.All(new[] { first, second, third, fourth, fifth }, s => Assert.Equal(NoticeKind.WonderReady, s.Notices[0].Kind));
        }

        [Fact]
        public void A_monument_needs_no_path_for_its_ready_notice()
        {
            // Level 1 without a path: the Stonehenge is ready, the Lighthouse is locked, the Obelisk waits for its turn.
            WonderStep step = Run(City(highest: 1, path: false), 150, All(WonderPresence.Absent));

            Assert.Single(step.Notices);
            Assert.Equal("stonehenge", step.Notices[0].WonderId);
            Assert.Equal(NoticeKind.WonderReady, step.Notices[0].Kind);
        }

        [Fact]
        public void With_notices_off_no_monument_is_marked_as_asked()
        {
            var state = City(highest: 5);
            WonderStep step = Run(state, 150, All(WonderPresence.Absent), notices: false);

            Assert.Empty(step.Notices);
            Assert.Empty(state.AskedWonders);
        }
    }
}
