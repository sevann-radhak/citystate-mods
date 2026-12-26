using System;
using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>Edge cases of the rules, the save text and the pack.</summary>
    public class EdgeCaseTests
    {
        private static CitySample Sample(int month, Dictionary<string, double> values, int pop = 10000, bool history = false)
        {
            return new CitySample(month, pop, values, false, history);
        }

        private static Dictionary<string, double> Only(string metric, double value)
        {
            return new Dictionary<string, double> { { metric, value } };
        }

        // the month counter
        [Fact]
        public void Same_month_twice_counts_once()
        {
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.RaceJson), new CityState());

            var awards = new List<MedalAward>();
            for (int i = 0; i < 12; i++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(5, 80)));

            Assert.Empty(awards);
        }

        [Fact]
        public void Gap_of_months_breaks_the_count()
        {
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.RaceJson), new CityState());

            var awards = new List<MedalAward>();
            for (int m = 0; m <= 10; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 80)));
            awards.AddRange(engine.ProcessMonth(Fixtures.Live(500, 80)));

            Assert.Empty(awards);
        }

        [Fact]
        public void History_then_the_same_live_month_counts_once()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson);
            var engine = Fixtures.Engine(catalog, new CityState());
            var history = Enumerable.Range(0, 11).Select(m => Fixtures.History(m, 80)).ToList();

            Assert.Empty(engine.CheckHistoryOnce(history));
            Assert.Empty(engine.ProcessMonth(Fixtures.Live(10, 80)));
        }

        [Fact]
        public void History_to_month_10_then_live_month_11_with_low_then_high_population()
        {
            string json = Fixtures.RaceJson.Replace("\"op\":\">=\",", "\"op\":\">=\",\"minPop\":5000,");
            var engine = Fixtures.Engine(Fixtures.Catalog(json), new CityState());
            var history = Enumerable.Range(0, 11).Select(m => Fixtures.History(m, 80, pop: 2000)).ToList();

            Assert.Empty(engine.CheckHistoryOnce(history));
            var awards = engine.ProcessMonth(Fixtures.Live(11, 80, pop: 6000));

            Assert.Single(awards);
            Assert.Equal(11, awards[0].Month);
            Assert.Equal(MedalLevel.Gold, awards[0].Level);
            Assert.False(awards[0].FromHistory);
        }

        [Fact]
        public void Month_already_counted_is_ignored_and_logged()
        {
            var log = new List<string>();
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.OnceJson), new CityState(), log);
            engine.ProcessMonth(Fixtures.Live(3, 0));
            engine.ProcessMonth(Fixtures.Live(3, 80));

            Assert.Single(log);
            Assert.Empty(engine.ProcessMonth(Fixtures.Live(4, 0)));
        }

        // a missing value breaks the count
        [Fact]
        public void History_with_a_hole_of_missing_values_does_not_join_two_runs()
        {
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.RaceJson), new CityState());
            var history = new List<CitySample>();
            for (int m = 0; m <= 5; m++) history.Add(Sample(m, Only("value", 80), history: true));
            for (int m = 6; m <= 29; m++) history.Add(Sample(m, Only("population", 10000), history: true));
            for (int m = 30; m <= 35; m++) history.Add(Sample(m, Only("value", 80), history: true));

            Assert.Empty(engine.CheckHistoryOnce(history));
            Assert.False(engine.IsHidden("race"));
        }

        [Fact]
        public void Live_hidden_month_then_new_session_does_not_join_runs()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson);
            var state = new CityState();
            var first = Fixtures.Engine(catalog, state);
            for (int m = 0; m <= 10; m++) first.ProcessMonth(Fixtures.Live(m, 80));
            first.ProcessMonth(Sample(11, Only("population", 10000)));
            Assert.True(first.IsHidden("race"));

            // New session: the mod loads again with the same saved state.
            var second = Fixtures.Engine(catalog, state);
            var awards = new List<MedalAward>();
            awards.AddRange(second.ProcessMonth(Fixtures.Live(40, 80)));

            Assert.Empty(awards);
        }

        // a rank of 0 is not a rank
        [Fact]
        public void Rank_below_one_is_no_value_and_rank_one_is_a_value()
        {
            string json = "{\"id\":\"rank\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"gdpRank\",\"op\":\"<=\"," +
                          "\"bronze\":{\"goal\":75,\"hold\":1},\"silver\":{\"goal\":40,\"hold\":1},\"gold\":{\"goal\":10,\"hold\":1}}";
            var catalog = Fixtures.Catalog(json);

            var zero = Fixtures.Engine(catalog, new CityState());
            Assert.Empty(zero.ProcessMonth(Sample(0, Only("gdpRank", 0))));
            Assert.True(zero.IsHidden("rank"));

            var one = Fixtures.Engine(catalog, new CityState());
            var awards = one.ProcessMonth(Sample(0, Only("gdpRank", 1)));
            Assert.Single(awards);
            Assert.Equal(MedalLevel.Gold, awards[0].Level);
        }

        // a minimum is checked only in the medal month.
        [Fact]
        public void Minimum_population_is_not_required_in_every_month()
        {
            string json = Fixtures.RaceJson.Replace("\"op\":\">=\",", "\"op\":\">=\",\"minPop\":5000,");
            var engine = Fixtures.Engine(Fixtures.Catalog(json), new CityState());

            var awards = new List<MedalAward>();
            for (int m = 0; m <= 11; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 80, pop: m < 6 ? 1000 : 6000)));

            Assert.Single(awards);
            Assert.Equal(11, awards[0].Month);
        }

        // Operators and their edges
        [Fact]
        public void Greater_than_zero_does_not_count_zero()
        {
            string json = "{\"id\":\"s\",\"chapter\":\"c\",\"kind\":\"race\",\"metric\":\"cash\",\"op\":\">\"," +
                          "\"bronze\":{\"goal\":0,\"hold\":1},\"silver\":{\"goal\":0,\"hold\":1,\"before\":12},\"gold\":{\"goal\":0,\"hold\":1,\"before\":6}}";
            var catalog = ChallengeCatalog.Parse("{\"challenges\":[" + json + "]}", new[] { "cash" });
            Assert.Empty(catalog.Problems);

            Assert.Empty(Fixtures.Engine(catalog, new CityState()).ProcessMonth(Sample(1, Only("cash", 0))));
            Assert.Single(Fixtures.Engine(catalog, new CityState()).ProcessMonth(Sample(1, Only("cash", 0.1))));
        }

        [Fact]
        public void Equal_to_goal_counts_for_at_least_and_at_most()
        {
            var ge = Fixtures.Engine(Fixtures.Catalog(Fixtures.OnceJson), new CityState());
            Assert.Single(ge.ProcessMonth(Sample(1, Only("value", 75))));

            string le = "{\"id\":\"l\",\"chapter\":\"c\",\"kind\":\"race\",\"metric\":\"value\",\"op\":\"<=\"," +
                        "\"bronze\":{\"goal\":5,\"hold\":1},\"silver\":{\"goal\":5,\"hold\":1,\"before\":12},\"gold\":{\"goal\":5,\"hold\":1,\"before\":6}}";
            var engine = Fixtures.Engine(Fixtures.Catalog(le), new CityState());
            Assert.Single(engine.ProcessMonth(Sample(1, Only("value", 5))));
        }

        // Missing values
        [Fact]
        public void Missing_also_metric_hides_live_and_is_skipped_in_history()
        {
            string json = Fixtures.LevelJson.Replace("\"op\":\">=\",", "\"op\":\">=\",\"also\":{\"metric\":\"cash\",\"op\":\">\",\"goal\":0},");
            var catalog = Fixtures.Catalog(json);

            var live = Fixtures.Engine(catalog, new CityState());
            live.ProcessMonth(Sample(1, Only("value", 80)));
            Assert.True(live.IsHidden("qol"));

            var history = Fixtures.Engine(catalog, new CityState());
            history.CheckHistoryOnce(new List<CitySample> { Sample(1, Only("value", 80), history: true) });
            Assert.False(history.IsHidden("qol"));
        }

        [Fact]
        public void NaN_is_treated_as_missing()
        {
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.OnceJson), new CityState());

            engine.ProcessMonth(Sample(1, Only("value", double.NaN)));

            Assert.True(engine.IsHidden("once"));
        }

        // History tiers
        [Fact]
        public void History_medal_gets_the_tier_of_its_real_month()
        {
            var inside = Fixtures.Engine(Fixtures.Catalog(Fixtures.OnceJson), new CityState());
            var a = inside.CheckHistoryOnce(new List<CitySample> { Fixtures.History(30, 80) });
            Assert.Equal(MedalLevel.Gold, a.Single().Level);

            var after = new CityState();
            var late = Fixtures.Engine(Fixtures.Catalog(Fixtures.OnceJson), after);
            var b = late.CheckHistoryOnce(new List<CitySample> { Fixtures.History(100, 80) });
            Assert.Equal(MedalLevel.Silver, b.Single().Level);

            Assert.Empty(late.ProcessMonth(Fixtures.Live(101, 80)));
            Assert.Equal(MedalLevel.Silver, after.LevelOf("once"));
        }

        [Fact]
        public void History_bronze_is_upgraded_by_a_live_gold_and_loses_from_history_flag()
        {
            var state = new CityState();
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.LevelJson), state);

            var historyAwards = engine.CheckHistoryOnce(Enumerable.Range(0, 12).Select(m => Fixtures.History(m, 76)).ToList());
            Assert.Equal(MedalLevel.Bronze, historyAwards.Single().Level);
            Assert.True(state.Medals["qol"].FromHistory);

            var live = new List<MedalAward>();
            for (int m = 12; m <= 23; m++) live.AddRange(engine.ProcessMonth(Fixtures.Live(m, 86)));

            Assert.Single(live);
            Assert.Equal(MedalLevel.Gold, live[0].Level);
            Assert.False(state.Medals["qol"].FromHistory);
        }

        // progress and out of reach
        [Fact]
        public void Progress_counts_the_months_left()
        {
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.RaceJson), new CityState());
            for (int m = 0; m < 5; m++) engine.ProcessMonth(Fixtures.Live(m, 80));

            ChallengeProgress p = engine.Progress("race", MedalLevel.Bronze);
            Assert.Equal(5, p.Counter);
            Assert.Equal(12, p.Hold);
            Assert.Equal(7, p.MonthsLeft);
        }

        [Theory]
        [InlineData(71, false)]
        [InlineData(72, true)]
        public void Out_of_reach_for_gold_before_year_6_at_month_72(int month, bool expected)
        {
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.OnceJson), new CityState());

            Assert.Equal(expected, engine.IsOutOfReach("once", MedalLevel.Gold, month));
        }

        [Theory]
        [InlineData(48, false)]
        [InlineData(49, true)]
        public void Out_of_reach_for_twelve_month_gold_before_year_5(int month, bool expected)
        {
            // Race gold before year 5 = month 60; hold 12, nothing held yet: earliest medal is month + 11.
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.RaceJson), new CityState());

            Assert.Equal(expected, engine.IsOutOfReach("race", MedalLevel.Gold, month));
        }

        [Fact]
        public void Tier_without_year_limit_is_never_out_of_reach()
        {
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.LevelJson), new CityState());

            Assert.False(engine.IsOutOfReach("qol", MedalLevel.Gold, 100000));
        }

        // Save
        [Fact]
        public void Save_keeps_last_month_and_reads_a_file_without_counters()
        {
            var state = new CityState { LastMonth = 77 };
            Assert.True(CitySave.TryRead(CitySave.Write(state), out CityState back, out _));
            Assert.Equal(77, back.LastMonth);

            string noCounters = "{\"format\":\"city-challenges\",\"version\":1,\"historyChecked\":true}";
            Assert.True(CitySave.TryRead(noCounters, out CityState plain, out string error), error);
            Assert.True(plain.HistoryChecked);
            Assert.Equal(-1, plain.LastMonth);
        }

        [Fact]
        public void Refused_save_comes_back_unchanged_from_write()
        {
            string damaged = "{\"format\":\"city-challenges\",\"version\":1,\"counters\":[]}";

            Assert.False(CitySave.TryRead(damaged, out CityState state, out string error));
            Assert.NotNull(error);
            Assert.Equal(damaged, CitySave.Write(state));
        }

        [Theory]
        [InlineData("{\"format\":\"city-challenges\",\"version\":1,\"medals\":{}}")]
        [InlineData("{\"format\":\"city-challenges\",\"version\":1,\"counters\":[]}")]
        [InlineData("{\"format\":\"city-challenges\",\"version\":1,\"followed\":5}")]
        [InlineData("{\"format\":\"city-challenges\",\"version\":1,\"medals\":[{\"id\":\"a\",\"level\":\"gold\",\"month\":1e300}]}")]
        [InlineData("{\"format\":\"city-challenges\",\"version\":1,\"medals\":[{\"id\":\"a\",\"level\":\"gold\",\"month\":3.7}]}")]
        [InlineData("{\"format\":\"city-challenges\",\"version\":1,\"counters\":{\"a\":[-5,0,0]}}")]
        [InlineData("{\"format\":\"city-challenges\",\"version\":1,\"counters\":{\"a\":[1e300,0,0]}}")]
        [InlineData("{\"format\":\"city-challenges\",\"version\":1,\"historyChecked\":\"yes\"}")]
        public void Wrong_types_and_bad_numbers_are_refused(string text)
        {
            Assert.False(CitySave.TryRead(text, out CityState state, out string error));
            Assert.NotNull(error);
            Assert.Equal(text, state.Unreadable);
        }

        [Fact]
        public void Repeated_medal_id_keeps_the_higher_level()
        {
            string text = "{\"format\":\"city-challenges\",\"version\":1,\"medals\":[" +
                          "{\"id\":\"a\",\"level\":\"gold\",\"month\":9},{\"id\":\"a\",\"level\":\"bronze\",\"month\":3}]}";

            Assert.True(CitySave.TryRead(text, out CityState state, out string error), error);
            Assert.Equal(MedalLevel.Gold, state.LevelOf("a"));
            Assert.Equal(9, state.Medals["a"].Month);
        }

        // Json
        [Fact]
        public void Json_refuses_numbers_that_overflow_to_infinity()
        {
            Assert.Throws<FormatException>(() => Json.Parse("1e999"));
        }

        [Fact]
        public void Json_skips_a_byte_order_mark()
        {
            Assert.Equal(1.0, Json.Parse("\uFEFF1"));
        }

        // Pack checks
        [Fact]
        public void Empty_chapter_is_refused()
        {
            string json = "{\"challenges\":[{\"id\":\"x\",\"chapter\":\"\",\"kind\":\"level\",\"metric\":\"cash\",\"op\":\">=\"," +
                          "\"bronze\":{\"goal\":1},\"silver\":{\"goal\":2},\"gold\":{\"goal\":3}}]}";

            var catalog = ChallengeCatalog.Parse(json, new[] { "cash" });

            Assert.Empty(catalog.Challenges);
            Assert.Contains(catalog.Problems, p => p.Contains("chapter"));
        }

        [Fact]
        public void Pack_of_a_later_version_is_refused()
        {
            var catalog = ChallengeCatalog.Parse("{\"version\":2,\"challenges\":[]}", new[] { "cash" });

            Assert.Empty(catalog.Challenges);
            Assert.Single(catalog.Problems);
        }

        [Fact]
        public void Also_that_repeats_the_main_metric_is_refused()
        {
            string json = "{\"challenges\":[{\"id\":\"x\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"cash\",\"op\":\">=\"," +
                          "\"also\":{\"metric\":\"cash\",\"op\":\">\",\"goal\":0}," +
                          "\"bronze\":{\"goal\":1},\"silver\":{\"goal\":2},\"gold\":{\"goal\":3}}]}";

            Assert.Empty(ChallengeCatalog.Parse(json, new[] { "cash" }).Challenges);
        }

        [Fact]
        public void History_with_bad_order_changes_nothing()
        {
            var state = new CityState();
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.OnceJson), state);
            var history = new List<CitySample> { Fixtures.History(3, 80), Fixtures.History(2, 80) };

            Assert.Throws<ArgumentException>(() => engine.CheckHistoryOnce(history));
            Assert.Empty(state.Medals);
            Assert.False(state.HistoryChecked);
            Assert.Equal(-1, state.LastMonth);
        }

        // an unreadable save is never counted, even if the game side forgets the contract
        [Fact]
        public void Unreadable_save_counts_nothing_and_writes_back_unchanged()
        {
            string damaged = "{\"format\":\"city-challenges\",\"version\":1,\"counters\":[]}";
            Assert.False(CitySave.TryRead(damaged, out CityState state, out _));
            var log = new List<string>();
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.OnceJson), state, log);

            Assert.Empty(engine.ProcessMonth(Fixtures.Live(5, 80)));
            Assert.Empty(engine.CheckHistoryOnce(new List<CitySample> { Fixtures.History(1, 80) }));
            Assert.Empty(state.Medals);
            Assert.False(state.HistoryChecked);
            Assert.Single(log);
            Assert.Equal(damaged, CitySave.Write(state));
        }

        // out of reach after this month is counted
        [Fact]
        public void Out_of_reach_is_read_after_the_month_is_counted()
        {
            // Gold before year 6 = month 72. Hold 1 (once).
            var state = new CityState();
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.OnceJson), state);

            Assert.False(engine.IsOutOfReach("once", MedalLevel.Gold, 70));
            Assert.False(engine.IsOutOfReach("once", MedalLevel.Gold, 71));
            Assert.True(engine.IsOutOfReach("once", MedalLevel.Gold, 72));

            engine.ProcessMonth(Fixtures.Live(70, 0));
            Assert.False(engine.IsOutOfReach("once", MedalLevel.Gold, 70));
            Assert.False(engine.IsOutOfReach("once", MedalLevel.Gold, 71));

            engine.ProcessMonth(Fixtures.Live(71, 0));
            Assert.True(engine.IsOutOfReach("once", MedalLevel.Gold, 71));
            Assert.True(engine.IsOutOfReach("once", MedalLevel.Gold, 72));
        }

        [Fact]
        public void History_with_a_null_month_changes_nothing()
        {
            var state = new CityState();
            var engine = Fixtures.Engine(Fixtures.Catalog(Fixtures.OnceJson), state);

            Assert.Throws<ArgumentException>(() => engine.CheckHistoryOnce(new List<CitySample> { Fixtures.History(1, 80), null }));
            Assert.Empty(state.Medals);
            Assert.False(state.HistoryChecked);
        }
    }
}
