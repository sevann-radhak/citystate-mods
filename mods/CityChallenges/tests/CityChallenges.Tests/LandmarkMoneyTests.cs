using System;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The landmarks in the money and in the notices: one landmark counts, the closed notice comes once.</summary>
    public class LandmarkMoneyTests
    {
        private static WonderCatalog Catalog()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json")));
        }

        private static WonderPresence Present(string id) { return WonderPresence.Present; }
        private static LandmarkOpen Open(string id) { return LandmarkOpen.Open; }

        private static RewardsState State(string path, params string[] ids)
        {
            var state = new RewardsState { Path = path, HighestLevel = 6 };
            foreach (string id in ids) state.Wonders.Add(new WonderRecord { Id = id, StartMonth = -1 });
            return state;
        }

        [Fact]
        public void Two_landmarks_count_once_and_an_old_monument_adds_its_share()
        {
            WonderCatalog catalog = Catalog();
            Assert.Equal(0.40, MonumentIncome.Percent(State("commerce", "market", "offices"), catalog, 6, Present, Open), 9);
            Assert.Equal(0.45, MonumentIncome.Percent(State("commerce", "obelisk", "market", "offices"), catalog, 6, Present, Open), 9);
        }

        [Fact]
        public void A_landmark_in_the_works_or_absent_or_closed_or_unknown_gives_nothing()
        {
            WonderCatalog catalog = Catalog();
            RewardsState works = State("industry");
            works.Wonders.Add(new WonderRecord { Id = "factory", StartMonth = 0 });
            Assert.Equal(0, MonumentIncome.Percent(works, catalog, 5, Present, Open), 9);
            Assert.Equal(0, MonumentIncome.Percent(State("industry", "factory"), catalog, 6, (string id) => WonderPresence.Absent, Open), 9);
            Assert.Equal(0, MonumentIncome.Percent(State("industry", "factory"), catalog, 6, Present, (string id) => LandmarkOpen.Closed), 9);
            Assert.Equal(0, MonumentIncome.Percent(State("industry", "factory"), catalog, 6, Present, (string id) => LandmarkOpen.Unknown), 9);
        }

        [Fact]
        public void The_closed_notice_comes_once_and_not_when_the_path_sleeps()
        {
            WonderCatalog catalog = Catalog();
            RewardsState state = State("industry");
            state.Wonders.Add(new WonderRecord { Id = "factory", StartMonth = 0, Lot = new LandmarkLot { Index = 1, Kind = "industry", MinFloors = 1, MaxFloors = 4 } });
            Func<string, LandmarkOpen> closed = id => LandmarkOpen.Closed;

            WonderStep first = WonderMonth.Run(state, catalog, 6, 7, Present, true, closed);
            Assert.Single(first.Notices.Where(n => n.Kind == NoticeKind.LandmarkClosed));
            Assert.True(state.Wonders[0].Lot.Closed);

            WonderStep again = WonderMonth.Run(state, catalog, 6, 8, Present, true, closed);
            Assert.Empty(again.Notices.Where(n => n.Kind == NoticeKind.LandmarkClosed));

            // Open again: no notice, the flag goes back.
            WonderMonth.Run(state, catalog, 6, 9, Present, true, (string id) => LandmarkOpen.Open);
            Assert.False(state.Wonders[0].Lot.Closed);

            RewardsState asleep = State("commerce");
            asleep.Wonders.Add(new WonderRecord { Id = "factory", StartMonth = 0, Lot = new LandmarkLot { Index = 1, Kind = "industry" } });
            WonderStep quiet = WonderMonth.Run(asleep, catalog, 6, 7, Present, true, closed);
            Assert.Empty(quiet.Notices.Where(n => n.Kind == NoticeKind.LandmarkClosed));
            Assert.True(asleep.Wonders[0].Lot.Closed);
        }

        [Fact]
        public void Unknown_presence_never_removes_a_landmark_record()
        {
            WonderCatalog catalog = Catalog();
            RewardsState state = State("industry");
            state.Wonders.Add(new WonderRecord { Id = "factory", StartMonth = 0, Lot = new LandmarkLot { Index = 1, Kind = "industry" } });
            for (int month = 6; month < 36; month++)
            {
                WonderMonth.Run(state, catalog, 6, month, (string id) => WonderPresence.Unknown, true, (string id) => LandmarkOpen.Unknown);
            }
            Assert.Single(state.Wonders);
        }
        [Fact]
        public void A_building_closed_in_its_done_month_gives_only_the_done_notice_and_the_closed_one_the_month_after()
        {
            WonderCatalog catalog = Catalog();
            RewardsState state = State("industry");
            state.Wonders.Add(new WonderRecord { Id = "factory", StartMonth = 0, Lot = new LandmarkLot { Index = 1, Kind = "industry" } });
            Func<string, LandmarkOpen> closed = id => LandmarkOpen.Closed;

            WonderStep done = WonderMonth.Run(state, catalog, 6, 6, Present, true, closed);
            Assert.Single(done.Notices.Where(n => n.Kind == NoticeKind.WonderDone));
            Assert.Empty(done.Notices.Where(n => n.Kind == NoticeKind.LandmarkClosed));
            Assert.False(state.Wonders[0].Lot.Closed);

            WonderStep after = WonderMonth.Run(state, catalog, 6, 7, Present, true, closed);
            Assert.Single(after.Notices.Where(n => n.Kind == NoticeKind.LandmarkClosed));
            Assert.True(state.Wonders[0].Lot.Closed);
        }
    }
}
