using System;
using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7, step B1: the comeback rules of the engine. No game types.</summary>
    public class ComebackTests
    {
        private const string Pack =
            "{\"version\":1,\"challenges\":[{\"id\":\"lifeback\",\"chapter\":\"comebacks\",\"kind\":\"comeback\",\"metric\":\"abandonedShare\",\"op\":\"<=\",\"minPop\":5000,\"history\":false," +
            "\"start\":{\"op\":\">=\",\"goal\":8,\"also\":{\"metric\":\"abandonedLots\",\"op\":\">=\",\"goal\":20}},\"end\":2,\"hold\":3," +
            "\"bronze\":{},\"silver\":{\"within\":24},\"gold\":{\"within\":12}}]}";

        private static ChallengeEngine Engine(string json, out CityState state)
        {
            state = new CityState();
            return new ChallengeEngine(ChallengeCatalog.Parse(json, Metric.Known), state, line => { });
        }

        /// <summary>One month. A NaN share means the metric has no value this month. Lots 25 and population 10,000 by default.</summary>
        private static CitySample Sample(int month, double share, bool history = false, int population = 10000, double lots = 25)
        {
            var values = new Dictionary<string, double> { { Metric.AbandonedLots, lots } };
            if (!double.IsNaN(share)) values[Metric.AbandonedShare] = share;
            return new CitySample(month, population, values, false, history);
        }

        /// <summary>Feeds the months from <paramref name="first"/> in order. Returns the medals given.</summary>
        private static List<MedalAward> Feed(ChallengeEngine engine, int first, params double[] shares)
        {
            var awards = new List<MedalAward>();
            for (int i = 0; i < shares.Length; i++)
            {
                awards.AddRange(engine.ProcessMonth(Sample(first + i, shares[i])));
            }
            return awards;
        }

        /// <summary>A crisis from months 1 to 3, then the end run of a crisis of <paramref name="length"/> months.</summary>
        private static double[] Crisis(int length)
        {
            var shares = new List<double> { 10, 10, 10 };
            for (int i = 0; i < length - 3; i++) shares.Add(5);
            shares.AddRange(new double[] { 1, 1, 1 });
            return shares.ToArray();
        }

        [Fact]
        public void A_crisis_starts_after_three_months_and_the_first_month_counts()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            Feed(engine, 1, 10, 10);
            Assert.Equal(2, state.ComebackFor("lifeback").Bad);
            Assert.Equal(-1, state.ComebackFor("lifeback").Since);

            Feed(engine, 3, 10);
            Assert.Equal(1, state.ComebackFor("lifeback").Since);
        }

        [Fact]
        public void A_low_population_stops_the_start_count()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            for (int month = 1; month <= 5; month++) engine.ProcessMonth(Sample(month, 10, population: 100));
            Assert.Equal(-1, state.ComebackFor("lifeback").Since);
        }

        [Theory]
        [InlineData(12, MedalLevel.Gold)]
        [InlineData(13, MedalLevel.Silver)]
        [InlineData(24, MedalLevel.Silver)]
        [InlineData(25, MedalLevel.Bronze)]
        public void The_medal_depends_on_the_months_of_the_crisis(int length, MedalLevel expected)
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            List<MedalAward> awards = Feed(engine, 1, Crisis(length));

            Assert.Single(awards);
            Assert.Equal(expected, awards[0].Level);
            Assert.Equal(length + 3, awards[0].Month);
            Assert.Equal(1, state.ComebackFor("lifeback").Done[0].From);
            Assert.Equal(length + 1, state.ComebackFor("lifeback").Done[0].To);
        }

        [Fact]
        public void A_lost_end_month_starts_the_end_run_again()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            // Months 4 is good, 5 is lost, 6 to 8 are good: the run starts at 6, so the crisis lasted 5 months: gold.
            List<MedalAward> awards = Feed(engine, 1, 10, 10, 10, 1, 5, 1, 1, 1);
            Assert.Single(awards);
            Assert.Equal(MedalLevel.Gold, awards[0].Level);
            Assert.Equal(6, state.ComebackFor("lifeback").Done[0].To);
        }

        [Fact]
        public void A_month_without_value_moves_nothing_and_hides_nothing()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            Feed(engine, 1, 10, 10, 10);
            engine.ProcessMonth(Sample(4, double.NaN));
            Assert.Equal(0, state.ComebackFor("lifeback").Good);
            Assert.Equal(1, state.ComebackFor("lifeback").Since);
            Assert.False(engine.IsHidden("lifeback"));

            List<MedalAward> awards = Feed(engine, 5, 1, 1, 1);
            Assert.Single(awards);
            Assert.Equal(MedalLevel.Gold, awards[0].Level);
        }

        [Fact]
        public void A_gap_in_the_months_breaks_the_end_run_and_the_crisis_stays()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            Feed(engine, 1, 10, 10, 10, 1);
            engine.ProcessMonth(Sample(6, 1));    // month 5 is missing
            Assert.Equal(1, state.ComebackFor("lifeback").Since);
            Assert.Equal(1, state.ComebackFor("lifeback").Good);

            List<MedalAward> awards = Feed(engine, 7, 1, 1);
            Assert.Single(awards);
            Assert.Equal(MedalLevel.Gold, awards[0].Level);
            Assert.Equal(6, state.ComebackFor("lifeback").Done[0].To);
        }

        [Fact]
        public void A_population_fall_in_the_crisis_does_not_stop_the_end_run()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            Feed(engine, 1, 10, 10, 10);
            for (int month = 4; month <= 5; month++) engine.ProcessMonth(Sample(month, 1, population: 100));
            List<MedalAward> awards = engine.ProcessMonth(Sample(6, 1, population: 100));
            Assert.Single(awards);
            Assert.Equal(MedalLevel.Gold, awards[0].Level);
        }

        [Fact]
        public void Bronze_first_and_gold_in_a_second_crisis_replaces_it()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            List<MedalAward> first = Feed(engine, 1, Crisis(25));
            Assert.Equal(MedalLevel.Bronze, first[0].Level);

            // Second crisis: starts at 29 (months 29 to 31 at 10), 12 months long: gold at 43.
            var second = new List<double> { 10, 10, 10 };
            for (int i = 0; i < 9; i++) second.Add(5);
            second.AddRange(new double[] { 1, 1, 1 });
            List<MedalAward> awards = Feed(engine, 29, second.ToArray());

            Assert.Single(awards);
            Assert.Equal(MedalLevel.Gold, awards[0].Level);
            Assert.Equal(43, awards[0].Month);
            Assert.Equal(2, state.ComebackFor("lifeback").Done.Count);
            Assert.Equal(MedalLevel.Gold, state.LevelOf("lifeback"));
        }

        [Fact]
        public void A_history_check_leaves_out_a_comeback_with_history_false()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            var history = new List<CitySample>();
            double[] shares = Crisis(12);
            for (int i = 0; i < shares.Length; i++) history.Add(Sample(i + 1, shares[i], history: true));

            Assert.Empty(engine.CheckHistoryOnce(history));
            Assert.Equal(MedalLevel.None, state.LevelOf("lifeback"));
        }

        [Fact]
        public void A_history_check_runs_a_comeback_with_history_true()
        {
            string json = Pack.Replace("\"history\":false", "\"history\":true");
            CityState state;
            ChallengeEngine engine = Engine(json, out state);
            var history = new List<CitySample>();
            double[] shares = Crisis(12);
            for (int i = 0; i < shares.Length; i++) history.Add(Sample(i + 1, shares[i], history: true));

            List<MedalAward> awards = engine.CheckHistoryOnce(history);
            Assert.Single(awards);
            Assert.Equal(MedalLevel.Gold, awards[0].Level);
        }

        [Fact]
        public void A_challenge_with_a_need_the_game_does_not_list_is_left_out_without_a_problem()
        {
            string json = Pack.Replace("\"history\":false", "\"history\":false,\"needs\":\"some-game-feature\"");
            ChallengeCatalog none = ChallengeCatalog.Parse(json, Metric.Known);
            Assert.Null(none.Find("lifeback"));
            Assert.Empty(none.Problems);

            ChallengeCatalog listed = ChallengeCatalog.Parse(json, Metric.Known, new[] { "some-game-feature" });
            Assert.NotNull(listed.Find("lifeback"));
        }

        [Fact]
        public void The_end_run_cannot_pass_the_silver_limit_once_it_is_out_of_reach()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            Feed(engine, 1, 10, 10, 10);
            Assert.False(engine.IsOutOfReach("lifeback", MedalLevel.Silver, 24));
            Assert.True(engine.IsOutOfReach("lifeback", MedalLevel.Silver, 26));
            Assert.False(engine.IsOutOfReach("lifeback", MedalLevel.Bronze, 26));
        }

        [Theory]
        [InlineData("\"end\":9")]
        [InlineData("\"silver\":{\"within\":12},\"gold\":{\"within\":12}")]
        [InlineData("\"hold\":0")]
        public void A_bad_comeback_is_skipped_with_a_problem(string change)
        {
            string json = Pack
                .Replace("\"end\":2", change.StartsWith("\"end\"") ? change : "\"end\":2")
                .Replace("\"hold\":3", change.StartsWith("\"hold\"") ? change : "\"hold\":3")
                .Replace("\"silver\":{\"within\":24},\"gold\":{\"within\":12}", change.StartsWith("\"silver\"") ? change : "\"silver\":{\"within\":24},\"gold\":{\"within\":12}");
            ChallengeCatalog catalog = ChallengeCatalog.Parse(json, Metric.Known);
            Assert.Null(catalog.Find("lifeback"));
            Assert.Single(catalog.Problems);
        }

        [Fact]
        public void Two_bad_months_a_gap_and_one_bad_month_give_no_crisis()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            Feed(engine, 1, 10, 10);
            engine.ProcessMonth(Sample(4, 10));   // month 3 is missing: the start run starts again

            Assert.Equal(-1, state.ComebackFor("lifeback").Since);
            Assert.Equal(1, state.ComebackFor("lifeback").Bad);
            Assert.Empty(Feed(engine, 5, 10));
        }

        [Fact]
        public void A_month_without_the_start_also_value_moves_nothing()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            var noLots = new Dictionary<string, double> { { Metric.AbandonedShare, 10 } };
            for (int month = 1; month <= 4; month++)
            {
                Assert.Empty(engine.ProcessMonth(new CitySample(month, 10000, noLots, false, false)));
            }

            Assert.Equal(0, state.ComebackFor("lifeback").Bad);
            Assert.Equal(-1, state.ComebackFor("lifeback").Since);
        }

        [Fact]
        public void Gold_first_and_a_slow_second_crisis_keeps_gold_and_has_two_runs()
        {
            CityState state;
            ChallengeEngine engine = Engine(Pack, out state);
            List<MedalAward> first = Feed(engine, 1, Crisis(12));
            Assert.Equal(MedalLevel.Gold, first[0].Level);

            List<MedalAward> second = Feed(engine, 16, Crisis(25));

            Assert.Empty(second);
            Assert.Equal(MedalLevel.Gold, state.LevelOf("lifeback"));
            Assert.Equal(2, state.ComebackFor("lifeback").Done.Count);
            Assert.Equal(16, state.ComebackFor("lifeback").Done[1].From);
        }
    }
}
