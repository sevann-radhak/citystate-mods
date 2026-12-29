using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>P1 (unlock), P3 (one path, change after 60 months), P4 (steps and percents), P5 (interest), and the fit mark.</summary>
    public class PathRulesTests
    {
        [Theory]
        [InlineData(0, false)]
        [InlineData(2, false)]
        [InlineData(3, true)]
        [InlineData(8, true)]
        public void P1_A_path_can_be_chosen_from_level_3(int level, bool unlocked)
        {
            Assert.Equal(unlocked, PathsRules.Unlocked(level));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(2, 0)]
        [InlineData(3, 1)]
        [InlineData(4, 1)]
        [InlineData(5, 2)]
        [InlineData(6, 2)]
        [InlineData(7, 3)]
        [InlineData(8, 3)]
        public void P4_Steps_are_levels_3_and_4_then_5_and_6_then_7_and_8(int level, int step)
        {
            Assert.Equal(step, PathsRules.StepOf(level));
        }

        [Theory]
        [InlineData(PathIds.Industry, 1, 2)]
        [InlineData(PathIds.Industry, 2, 4)]
        [InlineData(PathIds.Industry, 3, 6)]
        [InlineData(PathIds.Commerce, 2, 4)]
        [InlineData(PathIds.Middle, 3, 6)]
        [InlineData(PathIds.Education, 1, 3)]
        [InlineData(PathIds.Education, 2, 6)]
        [InlineData(PathIds.Education, 3, 9)]
        [InlineData(PathIds.Traffic, 1, 3)]
        [InlineData(PathIds.Traffic, 3, 9)]
        public void P4_Percent_of_each_path_per_step(string path, int step, int percent)
        {
            Assert.Equal(percent, PathsRules.PathPercent(path, step));
        }

        [Fact]
        public void P4_No_percent_for_step_zero_or_an_unknown_path()
        {
            Assert.Equal(0, PathsRules.PathPercent(PathIds.Industry, 0));
            Assert.Equal(0, PathsRules.PathPercent(PathIds.Industry, 4));
            Assert.Equal(0, PathsRules.PathPercent("moon", 1));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 10)]
        [InlineData(2, 20)]
        [InlineData(3, 25)]
        public void P5_Interest_return_is_10_20_25_percent_by_step(int step, int percent)
        {
            Assert.Equal(percent, PathsRules.InterestPercent(step));
        }

        [Fact]
        public void P3_The_first_choice_is_free_at_any_month_from_level_3()
        {
            var state = new RewardsState();
            int left;
            Assert.Equal(ChoiceBlock.None, PathsRules.Check(state, 3, 5, PathIds.Industry, out left));
            Assert.Equal(0, left);
        }

        [Fact]
        public void P3_Below_level_3_no_path_can_be_chosen()
        {
            int left;
            Assert.Equal(ChoiceBlock.Locked, PathsRules.Check(new RewardsState(), 2, 5, PathIds.Industry, out left));
            Assert.Equal(ChoiceBlock.Locked, PathsRules.Check(new RewardsState(), 3, 5, "moon", out left));
        }

        [Fact]
        public void P3_The_current_path_is_not_a_choice()
        {
            var state = new RewardsState { Path = PathIds.Industry, PathMonth = 100 };
            int left;
            Assert.Equal(ChoiceBlock.Current, PathsRules.Check(state, 3, 500, PathIds.Industry, out left));
        }

        [Fact]
        public void P3_A_change_waits_60_city_months_after_the_last_choice()
        {
            var state = new RewardsState { Path = PathIds.Industry, PathMonth = 100 };
            int left;

            Assert.Equal(ChoiceBlock.Waiting, PathsRules.Check(state, 3, 100, PathIds.Commerce, out left));
            Assert.Equal(60, left);

            Assert.Equal(ChoiceBlock.Waiting, PathsRules.Check(state, 3, 159, PathIds.Commerce, out left));
            Assert.Equal(1, left);

            Assert.Equal(ChoiceBlock.None, PathsRules.Check(state, 3, 160, PathIds.Commerce, out left));
            Assert.Equal(0, left);
        }

        [Fact]
        public void P3_Other_paths_are_checked_against_the_same_wait()
        {
            var state = new RewardsState { Path = PathIds.Traffic, PathMonth = 0 };
            int left;
            Assert.Equal(ChoiceBlock.Waiting, PathsRules.Check(state, 4, 59, PathIds.Education, out left));
            Assert.Equal(1, left);
        }

        [Fact]
        public void P12_The_level_used_is_the_higher_of_the_file_and_the_medals()
        {
            Assert.Equal(6, PathsRules.EffectiveLevel(new RewardsState { HighestLevel = 6 }, 2));
            Assert.Equal(7, PathsRules.EffectiveLevel(new RewardsState { HighestLevel = 3 }, 7));
            Assert.Equal(4, PathsRules.EffectiveLevel(new RewardsState { HighestLevel = 4 }, -1));
        }

        [Fact]
        public void Fits_the_path_with_most_medal_points()
        {
            var points = new Dictionary<string, int> { { "jobs", 3 }, { "surplus", 1 }, { "income", 2 } };
            Assert.Equal(PathIds.Industry, PathsRules.BestFit(id => points.TryGetValue(id, out int p) ? p : 0));
        }

        [Fact]
        public void A_tie_for_the_most_points_gives_no_mark()
        {
            var points = new Dictionary<string, int> { { "jobs", 2 }, { "income", 2 } };
            Assert.Null(PathsRules.BestFit(id => points.TryGetValue(id, out int p) ? p : 0));
        }

        [Fact]
        public void No_points_gives_no_mark()
        {
            Assert.Null(PathsRules.BestFit(id => 0));
        }

        [Fact]
        public void Points_are_bronze_1_silver_2_gold_3_and_none_is_0()
        {
            var state = new CityState();
            state.Medals["jobs"] = new MedalRecord { ChallengeId = "jobs", Level = MedalLevel.Silver };
            state.Medals["qol"] = new MedalRecord { ChallengeId = "qol", Level = MedalLevel.Gold };
            Assert.Equal(2, PathsRules.PointsOf(state, "jobs"));
            Assert.Equal(3, PathsRules.PointsOf(state, "qol"));
            Assert.Equal(0, PathsRules.PointsOf(state, "air"));
        }

        [Fact]
        public void Each_path_has_challenges_that_exist_in_the_pack()
        {
            string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "base.json"));
            var catalog = ChallengeCatalog.Parse(json, Metric.Known);
            var ids = new HashSet<string>(catalog.Challenges.Select(c => c.Id));

            foreach (string path in PathIds.All)
            {
                string[] challenges = PathIds.ChallengesOf(path);
                Assert.Equal(path == PathIds.Education ? 2 : 3, challenges.Length);
                Assert.All(challenges, id => Assert.Contains(id, ids));
            }
        }

        [Fact]
        public void Path_ids_are_the_five_known_paths()
        {
            Assert.Equal(5, PathIds.All.Length);
            Assert.All(PathIds.All, p => Assert.True(PathIds.IsKnown(p)));
            Assert.False(PathIds.IsKnown("Industry"));
            Assert.False(PathIds.IsKnown(null));
        }
    }
}
