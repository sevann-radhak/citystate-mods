using System.IO;
using System;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The states of the landmarks: locked, money, works, complete, asleep and closed.</summary>
    public class LandmarkStatusTests
    {
        private static WonderDefinition Factory()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json"))).Find("factory");
        }

        private static RewardsState State(int level, string path, int start = 0)
        {
            var state = new RewardsState { HighestLevel = level, Path = path };
            if (start >= -1) state.Wonders.Add(new WonderRecord { Id = "factory", StartMonth = start });
            return state;
        }

        private static WonderFacts Facts(int month, double balance, WonderPresence presence = WonderPresence.Present,
            LandmarkOpen open = LandmarkOpen.Open)
        {
            return new WonderFacts { Month = month, TaxIncome = 3200, Balance = balance, Presence = presence, Open = open };
        }

        [Fact]
        public void Locked_at_level_5_and_money_decides_at_150000()
        {
            WonderDefinition def = Factory();
            Assert.Equal(WonderStatus.Locked, WonderRules.StatusOf(def, State(5, "industry", -2), -1, Facts(0, 500000, WonderPresence.Absent)));
            Assert.Equal(WonderStatus.NoMoney, WonderRules.StatusOf(def, State(6, "industry", -2), -1, Facts(0, 149999, WonderPresence.Absent)));
            Assert.Equal(WonderStatus.Ready, WonderRules.StatusOf(def, State(6, "industry", -2), -1, Facts(0, 150000, WonderPresence.Absent)));
        }

        [Fact]
        public void A_building_site_shows_building_in_months_0_to_5_and_complete_from_6()
        {
            WonderDefinition def = Factory();
            for (int month = 0; month <= 5; month++)
            {
                Assert.Equal(WonderStatus.Building, WonderRules.StatusOf(def, State(6, "industry"), -1, Facts(month, 0)));
            }
            Assert.Equal(WonderStatus.Complete, WonderRules.StatusOf(def, State(6, "industry"), -1, Facts(6, 0)));
        }

        [Fact]
        public void A_complete_landmark_of_another_path_is_asleep_and_asleep_beats_closed()
        {
            WonderDefinition def = Factory();
            Assert.Equal(WonderStatus.Asleep, WonderRules.StatusOf(def, State(6, "commerce"), -1, Facts(6, 0)));
            Assert.Equal(WonderStatus.Asleep, WonderRules.StatusOf(def, State(6, "commerce"), -1, Facts(6, 0, open: LandmarkOpen.Closed)));
        }

        [Fact]
        public void A_complete_real_landmark_that_is_closed_shows_closed()
        {
            WonderDefinition def = Factory();
            Assert.Equal(WonderStatus.Closed, WonderRules.StatusOf(def, State(6, "industry"), -1, Facts(6, 0, open: LandmarkOpen.Closed)));
            Assert.Equal(WonderStatus.Complete, WonderRules.StatusOf(def, State(6, "industry"), -1, Facts(6, 0, open: LandmarkOpen.Unknown)));
        }

        [Fact]
        public void A_landmark_of_another_path_without_a_record_needs_its_path_and_shows_nothing()
        {
            WonderDefinition def = Factory();
            Assert.Equal(WonderStatus.NeedsPath, WonderRules.StatusOf(def, State(6, "commerce", -2), -1, Facts(0, 500000, WonderPresence.Unknown)));
        }
    }
}
