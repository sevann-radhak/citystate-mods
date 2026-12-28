using System;
using System.Collections.Generic;
using System.IO;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The rules of the landmarks of 1.5: cards, the one path point, the size of the lots and the fit.</summary>
    public class LandmarkRulesTests
    {
        private static WonderCatalog RealCatalog()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json")));
        }

        private static RewardsState State(string path, params string[] built)
        {
            var state = new RewardsState { Path = path };
            foreach (string id in built) state.Wonders.Add(new WonderRecord { Id = id, StartMonth = 0 });
            return state;
        }

        private static WonderPresence Present(string id) { return WonderPresence.Present; }
        private static LandmarkOpen Open(string id) { return LandmarkOpen.Open; }

        [Fact]
        public void A_card_shows_for_a_non_landmark_always_and_for_a_landmark_only_on_its_path_or_with_a_record()
        {
            WonderCatalog catalog = RealCatalog();
            WonderDefinition obelisk = catalog.Find("obelisk");
            WonderDefinition market = catalog.Find("market");
            WonderDefinition palm = catalog.Find("palmhouse");

            Assert.True(LandmarkRules.Shown(obelisk, State(null)));
            Assert.True(LandmarkRules.Shown(market, State("commerce")));
            Assert.False(LandmarkRules.Shown(market, State("industry")));
            Assert.False(LandmarkRules.Shown(market, State(null)));
            Assert.True(LandmarkRules.Shown(market, State("industry", "market")));
            Assert.True(LandmarkRules.Shown(palm, State("middle")));
            Assert.False(LandmarkRules.Shown(palm, State("traffic")));
        }

        [Fact]
        public void Two_commerce_landmarks_give_one_point_and_the_second_takes_over_when_the_first_closes()
        {
            WonderCatalog catalog = RealCatalog();
            RewardsState state = State("commerce", "market", "offices");
            Assert.Equal(1, LandmarkRules.Point(state, catalog, 6, Present, Open));

            LandmarkOpen OnlyOffices(string id) { return id == "market" ? LandmarkOpen.Closed : LandmarkOpen.Open; }
            Assert.Equal(1, LandmarkRules.Point(state, catalog, 6, Present, OnlyOffices));
            Assert.Equal("offices", LandmarkRules.Provider(state, catalog, 6, Present, OnlyOffices, "commerce"));
        }

        [Fact]
        public void The_point_is_zero_during_the_works_closed_or_absent_or_asleep_and_one_from_month_6()
        {
            WonderCatalog catalog = RealCatalog();
            RewardsState state = State("industry", "factory");
            Assert.Equal(0, LandmarkRules.Point(state, catalog, 5, Present, Open));
            Assert.Equal(1, LandmarkRules.Point(state, catalog, 6, Present, Open));
            Assert.Equal(0, LandmarkRules.Point(state, catalog, 6, Present, (string id) => LandmarkOpen.Closed));
            Assert.Equal(0, LandmarkRules.Point(state, catalog, 6, Present, (string id) => LandmarkOpen.Unknown));
            Assert.Equal(0, LandmarkRules.Point(state, catalog, 6, (string id) => WonderPresence.Absent, Open));
            state.Path = "commerce";
            Assert.Equal(0, LandmarkRules.Point(state, catalog, 6, Present, Open));
            Assert.Equal(0, LandmarkRules.Point(State(null, "factory"), catalog, 6, Present, Open));
        }

        [Fact]
        public void An_old_monument_of_another_path_gives_no_point_but_the_highest_share_counts_for_income()
        {
            WonderCatalog catalog = RealCatalog();
            RewardsState state = State("commerce", "factory", "market");
            Assert.Equal(1, LandmarkRules.Point(state, catalog, 6, Present, Open));
            Assert.Equal("factory", LandmarkRules.Provider(state, catalog, 6, Present, Open, null));
        }

        [Fact]
        public void Needed_gives_the_smallest_ground_in_whole_tiles()
        {
            int x, z;
            LandmarkRules.Needed(48, 36, out x, out z);
            Assert.Equal(36, x);
            Assert.Equal(30, z);
            LandmarkRules.Needed(36, 36, out x, out z);
            Assert.Equal(30, x);
            Assert.Equal(30, z);
        }

        private static bool[,] Block(int width, int depth)
        {
            var full = new bool[width, depth];
            for (int x = 0; x < width; x++)
                for (int z = 0; z < depth; z++) full[x, z] = true;
            return full;
        }

        [Fact]
        public void A_model_of_exact_size_fits_with_scale_one()
        {
            LandmarkSpot spot = LandmarkRules.Fit(Block(6, 6), 36, 36);
            Assert.Equal(1f, spot.Scale, 3);
            Assert.Equal(6, spot.Width);
            Assert.Equal(6, spot.Depth);
        }

        [Fact]
        public void The_market_fits_in_36_by_30_metres_and_not_in_one_row_less()
        {
            LandmarkSpot fits = LandmarkRules.Fit(Block(6, 5), 48, 36);
            Assert.True(fits.Scale >= LandmarkRules.SmallestScale);
            LandmarkSpot tooSmall = LandmarkRules.Fit(Block(6, 4), 48, 36);
            Assert.Equal(0f, tooSmall.Scale);
        }

        [Fact]
        public void The_offices_fit_in_30_by_30_metres_and_not_in_one_row_less()
        {
            Assert.True(LandmarkRules.Fit(Block(5, 5), 36, 36).Scale >= LandmarkRules.SmallestScale);
            Assert.Equal(0f, LandmarkRules.Fit(Block(4, 5), 36, 36).Scale);
            Assert.Equal(0f, LandmarkRules.Fit(Block(5, 4), 36, 36).Scale);
        }

        [Fact]
        public void A_lot_turned_the_wrong_way_is_too_small()
        {
            // The market needs 6 tiles of width. Five wide and six deep is too small, however deep it is.
            Assert.Equal(0f, LandmarkRules.Fit(Block(5, 6), 48, 36).Scale);
        }

        [Fact]
        public void An_L_shaped_lot_uses_only_the_full_rectangle_inside_it()
        {
            var full = Block(7, 6);
            full[6, 0] = false;
            full[6, 1] = false;
            LandmarkSpot spot = LandmarkRules.Fit(full, 48, 36);
            Assert.True(spot.Scale >= LandmarkRules.SmallestScale);
            for (int x = spot.X; x < spot.X + spot.Width; x++)
                for (int z = spot.Z; z < spot.Z + spot.Depth; z++)
                    Assert.True(full[x, z]);
        }

        [Fact]
        public void Release_takes_the_record_out_and_keeps_the_asked_id()
        {
            var state = State("commerce", "market");
            state.Wonders[0].Lot = new LandmarkLot { Index = 4, Kind = "shops" };
            state.AskedWonders.Add("market");

            LandmarkLot lot = LandmarkRules.Release(state, "market");
            Assert.NotNull(lot);
            Assert.Equal(4, lot.Index);
            Assert.Empty(state.Wonders);
            Assert.Contains("market", state.AskedWonders);
            Assert.Null(LandmarkRules.Release(state, "market"));
        }
    }
}
