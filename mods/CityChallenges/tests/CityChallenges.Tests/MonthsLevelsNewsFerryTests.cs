using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>
    /// City Challenges 1.6, parts B (months of the medal steps and the mayor levels), C (city news) and D (ferry medals).
    /// Pure rules only: the game side is not compiled here.
    /// </summary>
    public class MonthsLevelsNewsFerryTests
    {
        private static TextTable English()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "English.json")));
        }

        private static ChallengeCatalog BaseCatalog()
        {
            return ChallengeCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "base.json")), Metric.Known);
        }

        private static LevelTable LevelsPack()
        {
            return LevelTable.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "levels.json")));
        }

        private static WonderCatalog Wonders()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json")));
        }

        private static MedalRecord Medal(string id, MedalLevel level, int month, bool fromHistory = false)
        {
            var record = new MedalRecord { ChallengeId = id, Level = level, Month = month, FromHistory = fromHistory };
            record.Steps[level] = new MedalStep(month, fromHistory);
            return record;
        }

        private static CitySample Sample(int month, IDictionary<string, double> values)
        {
            return new CitySample(month, 5000, new Dictionary<string, double>(values), false, false);
        }

        // ---- B: months of the steps ----

        [Fact]
        public void Engine_keeps_the_month_of_each_level_when_a_higher_level_comes()
        {
            var catalog = Fixtures.Catalog(Fixtures.HoldLadderJson);
            var state = new CityState();
            ChallengeEngine engine = Fixtures.Engine(catalog, state);

            // Goal 5 (<=), holds 12 / 36 / 60: bronze at month 12 of the run, silver at 36 (history not used here).
            for (int month = 0; month < 36; month++)
                engine.ProcessMonth(Sample(month, new Dictionary<string, double> { { "value", 1 }, { "population", 5000 }, { "cash", 1 }, { "stars", 0 } }));

            MedalRecord record = state.Medals["jobs"];
            Assert.Equal(MedalLevel.Silver, record.Level);
            Assert.True(record.Steps.ContainsKey(MedalLevel.Bronze));
            Assert.Equal(record.Month, record.Steps[MedalLevel.Silver].Month);
            Assert.True(record.Steps[MedalLevel.Bronze].Month < record.Steps[MedalLevel.Silver].Month);
        }

        [Fact]
        public void Old_medal_without_months_knows_only_its_best_level()
        {
            string json = "{\"format\":\"city-challenges\",\"version\":1,\"historyChecked\":true,\"lastMonth\":40,"
                + "\"medals\":[{\"id\":\"jobs\",\"level\":\"silver\",\"month\":30,\"withHelp\":false,\"fromHistory\":true}],\"counters\":{}}";
            CityState state;
            string error;
            Assert.True(CitySave.TryRead(json, out state, out error), error);

            MedalRecord record = state.Medals["jobs"];
            Assert.Equal(1, record.Steps.Count);
            Assert.Equal(30, record.Steps[MedalLevel.Silver].Month);
            Assert.True(record.Steps[MedalLevel.Silver].FromHistory);
        }

        [Fact]
        public void Months_and_history_levels_round_trip_in_the_medal_file()
        {
            var state = new CityState();
            MedalRecord record = Medal("jobs", MedalLevel.Gold, 50);
            record.Steps[MedalLevel.Bronze] = new MedalStep(20, true);
            record.Steps[MedalLevel.Silver] = new MedalStep(35, false);
            state.Medals["jobs"] = record;

            string text = CitySave.Write(state);
            CityState back;
            string error;
            Assert.True(CitySave.TryRead(text, out back, out error), error);

            MedalRecord again = back.Medals["jobs"];
            Assert.Equal(3, again.Steps.Count);
            Assert.Equal(20, again.Steps[MedalLevel.Bronze].Month);
            Assert.True(again.Steps[MedalLevel.Bronze].FromHistory);
            Assert.Equal(35, again.Steps[MedalLevel.Silver].Month);
            Assert.False(again.Steps[MedalLevel.Silver].FromHistory);
            Assert.Equal(50, again.Steps[MedalLevel.Gold].Month);
        }

        [Fact]
        public void Bad_months_value_refuses_the_medal_file()
        {
            string json = "{\"format\":\"city-challenges\",\"version\":1,\"medals\":[{\"id\":\"jobs\",\"level\":\"gold\",\"month\":5,"
                + "\"withHelp\":false,\"fromHistory\":false,\"months\":{\"gold\":\"five\"}}],\"counters\":{}}";
            CityState state;
            string error;
            Assert.False(CitySave.TryRead(json, out state, out error));
            Assert.NotNull(state.Unreadable);
        }

        [Fact]
        public void Raise_level_dates_each_new_level_and_keeps_old_ones()
        {
            var state = new RewardsState();
            PathsRules.RaiseLevel(state, 2, 10);
            Assert.Equal(2, state.HighestLevel);
            Assert.Equal(10, state.LevelMonths[1]);
            Assert.Equal(10, state.LevelMonths[2]);

            PathsRules.RaiseLevel(state, 4, 30);
            Assert.Equal(4, state.HighestLevel);
            Assert.Equal(10, state.LevelMonths[2]);
            Assert.Equal(30, state.LevelMonths[3]);
            Assert.Equal(30, state.LevelMonths[4]);

            PathsRules.RaiseLevel(state, 3, 40);
            Assert.Equal(4, state.HighestLevel);
            Assert.Equal(30, state.LevelMonths[3]);
        }

        [Fact]
        public void Raise_level_without_a_month_gives_no_month()
        {
            var state = new RewardsState();
            PathsRules.RaiseLevel(state, 5, -1);
            Assert.Equal(5, state.HighestLevel);
            Assert.Empty(state.LevelMonths);
        }

        [Fact]
        public void Level_months_round_trip_and_an_old_file_reads_empty()
        {
            var state = new RewardsState();
            PathsRules.RaiseLevel(state, 3, 22);
            string text = RewardsSave.Write(state);

            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead(text, out back, out error), error);
            Assert.Equal(22, back.LevelMonths[3]);
            Assert.Equal(3, back.LevelMonths.Count);

            RewardsState old;
            Assert.True(RewardsSave.TryRead("{\"format\":\"city-rewards\",\"version\":1,\"highestLevel\":4}", out old, out error), error);
            Assert.Equal(4, old.HighestLevel);
            Assert.Empty(old.LevelMonths);
        }

        // ---- C: news ----

        [Fact]
        public void Level_line_is_the_highest_new_level_of_the_year_and_dated_one_month_later()
        {
            var paths = new RewardsState();
            paths.LevelMonths[2] = 13;
            paths.LevelMonths[3] = 20;
            var medals = new CityState();

            List<IDictionary<string, object>> news = NewsRules.Build(medals, paths, null, LevelsPack(), English(), 100, 0, 100);

            IDictionary<string, object> level = Assert.Single(news.Where(e => (string)e["kind"] == NewsRules.KindLevel));
            Assert.Equal(20, (int)level["month"]);
            Assert.Equal(3, (int)level["level"]);
            Assert.Equal(NewsRules.WeightLevel, (int)level["weight"]);
            Assert.StartsWith("New mayor level: ", (string)level["text"]);
        }

        [Fact]
        public void Medal_line_counts_the_highest_step_per_challenge_and_leaves_out_history_and_city_advisor_ones()
        {
            var medals = new CityState();
            medals.Medals["jobs"] = Medal("jobs", MedalLevel.Gold, 24);
            medals.Medals["income"] = Medal("income", MedalLevel.Bronze, 22);
            medals.Medals["settlers"] = Medal("settlers", MedalLevel.Gold, 24);
            medals.Medals["health"] = Medal("health", MedalLevel.Silver, 14, fromHistory: true);
            var paths = new RewardsState();

            List<IDictionary<string, object>> news = NewsRules.Build(medals, paths, null, null, English(), 100, 0, 100);

            IDictionary<string, object> line = Assert.Single(news.Where(e => (string)e["kind"] == NewsRules.KindMedal));
            Assert.Equal("New medals this year: 1 gold, 0 silver, 1 bronze.", (string)line["text"]);
            Assert.Equal(24, (int)line["month"]);
            Assert.Equal((int)MedalLevel.Gold, (int)line["level"]);
            Assert.Equal(NewsRules.WeightMedal, (int)line["weight"]);
        }

        [Fact]
        public void Medal_line_is_left_out_when_nothing_counts()
        {
            var medals = new CityState();
            medals.Medals["settlers"] = Medal("settlers", MedalLevel.Gold, 24);
            List<IDictionary<string, object>> news = NewsRules.Build(medals, new RewardsState(), null, null, English(), 100, 0, 100);
            Assert.Empty(news);
        }

        [Fact]
        public void A_fact_after_now_is_not_told_yet()
        {
            var medals = new CityState();
            medals.Medals["jobs"] = Medal("jobs", MedalLevel.Gold, 90);
            var paths = new RewardsState();
            paths.Path = PathIds.Industry;
            paths.PathMonth = 95;

            Assert.Empty(NewsRules.Build(medals, paths, null, null, English(), 80, 0, 200));
            Assert.Equal(2, NewsRules.Build(medals, paths, null, null, English(), 100, 0, 200).Count);
        }

        [Fact]
        public void Path_line_gives_the_month_of_the_choice_plus_one()
        {
            var paths = new RewardsState { Path = PathIds.Traffic, PathMonth = 30 };
            List<IDictionary<string, object>> news = NewsRules.Build(new CityState(), paths, null, null, English(), 100, 0, 100);

            IDictionary<string, object> line = Assert.Single(news);
            Assert.Equal(NewsRules.KindPath, (string)line["kind"]);
            Assert.Equal(31, (int)line["month"]);
            Assert.Equal("The city chose a new path: Traffic.", (string)line["text"]);
        }

        [Fact]
        public void Landmark_or_monument_line_uses_the_last_completed_one_and_the_money_sentence_only_when_it_gives_money()
        {
            WonderCatalog wonders = Wonders();
            WonderDefinition monument = wonders.Wonders.First(w => w.IsMonument && w.IncomeShare > 0);
            var paths = new RewardsState();
            paths.Wonders.Add(new WonderRecord { Id = monument.Id, StartMonth = 40 });

            List<IDictionary<string, object>> news = NewsRules.Build(new CityState(), paths, wonders, null, English(), 200, 0, 300);

            IDictionary<string, object> line = Assert.Single(news);
            Assert.Equal(NewsRules.KindMonument, (string)line["kind"]);
            Assert.Equal(monument.BuildMonths > 0 ? 40 + monument.BuildMonths : 41, (int)line["month"]);
            Assert.Equal(NewsRules.WeightLandmark, (int)line["weight"]);
            Assert.EndsWith(" The city earns more each month.", (string)line["text"]);
        }

        [Fact]
        public void A_medal_of_month_23_is_in_the_year_of_months_13_to_24()
        {
            var medals = new CityState();
            medals.Medals["jobs"] = Medal("jobs", MedalLevel.Gold, 23);
            var paths = new RewardsState();

            IDictionary<string, object> line = Assert.Single(NewsRules.Build(medals, paths, null, null, English(), 100, 13, 24));
            Assert.Equal(23, (int)line["month"]);
            Assert.Empty(NewsRules.Build(medals, paths, null, null, English(), 100, 25, 36));
        }

        [Fact]
        public void The_lighthouse_gives_a_monument_line_and_no_money_sentence_when_benefits_are_off()
        {
            WonderCatalog wonders = Wonders();
            WonderDefinition lighthouse = wonders.Find("lighthouse");
            Assert.NotNull(lighthouse);
            var paths = new RewardsState();
            paths.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 40 });

            IDictionary<string, object> on = Assert.Single(NewsRules.Build(new CityState(), paths, wonders, null, English(), 300, 0, 400));
            Assert.Equal(NewsRules.KindMonument, (string)on["kind"]);
            Assert.EndsWith(" The city earns more each month.", (string)on["text"]);

            IDictionary<string, object> off = Assert.Single(NewsRules.Build(new CityState(), paths, wonders, null, English(), 300, 0, 400, false));
            Assert.Equal("Lighthouse of Alexandria is complete.", (string)off["text"]);
        }

        [Fact]
        public void A_wonder_without_a_start_month_is_not_told()
        {
            WonderCatalog wonders = Wonders();
            WonderDefinition monument = wonders.Wonders.First(w => w.IsMonument);
            var paths = new RewardsState();
            paths.Wonders.Add(new WonderRecord { Id = monument.Id, StartMonth = -1 });
            Assert.Empty(NewsRules.Build(new CityState(), paths, wonders, null, English(), 200, 0, 300));
        }

        [Fact]
        public void Text_is_clipped_to_120_characters()
        {
            string longText = new string('a', 200);
            Assert.Equal(NewsRules.MaxTextLength, NewsRules.Clip(longText).Length);
            Assert.Equal("short", NewsRules.Clip("short"));
            Assert.Equal(string.Empty, NewsRules.Clip(null));
        }

        [Fact]
        public void No_city_or_no_texts_gives_no_lines()
        {
            Assert.Empty(NewsRules.Build(null, new RewardsState(), null, null, English(), 100, 0, 100));
            Assert.Empty(NewsRules.Build(new CityState(), null, null, null, English(), 100, 0, 100));
            Assert.Empty(NewsRules.Build(new CityState(), new RewardsState(), null, null, null, 100, 0, 100));
        }

        [Fact]
        public void Only_the_months_of_the_range_are_returned()
        {
            var paths = new RewardsState { Path = PathIds.Commerce, PathMonth = 30 };
            Assert.Empty(NewsRules.Build(new CityState(), paths, null, null, English(), 100, 0, 30));
            Assert.Single(NewsRules.Build(new CityState(), paths, null, null, English(), 100, 31, 31));
        }

        // ---- D: ferry medals ----

        [Fact]
        public void Transit_count_sums_ferry_riders_and_counts_lines_with_riders()
        {
            var lines = new List<IDictionary<string, object>>
            {
                new Dictionary<string, object> { { "mode", "ferry" }, { "riders", 120.0 } },
                new Dictionary<string, object> { { "mode", "ferry" }, { "riders", 0.0 } },
                new Dictionary<string, object> { { "mode", "bus" }, { "riders", 9999.0 } },
            };
            double riders, ferryLines;
            Assert.True(TransitRules.TryCount(lines, out riders, out ferryLines));
            Assert.Equal(120.0, riders);
            Assert.Equal(1.0, ferryLines);
        }

        [Fact]
        public void Transit_count_with_no_ferry_lines_is_zero_and_not_missing()
        {
            double riders, ferryLines;
            Assert.True(TransitRules.TryCount(new List<IDictionary<string, object>>(), out riders, out ferryLines));
            Assert.Equal(0.0, riders);
            Assert.Equal(0.0, ferryLines);
        }

        [Fact]
        public void Transit_count_is_no_data_when_a_ferry_line_has_no_riders_yet()
        {
            var lines = new List<IDictionary<string, object>>
            {
                new Dictionary<string, object> { { "mode", "ferry" } },
            };
            double riders, ferryLines;
            Assert.False(TransitRules.TryCount(lines, out riders, out ferryLines));
            Assert.False(TransitRules.TryCount(null, out riders, out ferryLines));
        }

        [Fact]
        public void Ferry_challenge_without_a_transit_value_does_not_count_nor_hide()
        {
            ChallengeCatalog catalog = BaseCatalog();
            var state = new CityState();
            ChallengeEngine engine = Fixtures.Engine(catalog, state);

            for (int month = 0; month < 5; month++)
                engine.ProcessMonth(Sample(month, new Dictionary<string, double> { { Metric.Population, 5000 } }));

            Assert.False(engine.IsHidden("ferryriders"));
            Assert.Equal(0, state.CountersFor("ferryriders")[0]);
            Assert.False(state.Medals.ContainsKey("ferryriders"));
        }

        [Fact]
        public void Ferry_bronze_comes_after_the_hold_and_is_stored_with_its_month()
        {
            ChallengeCatalog catalog = BaseCatalog();
            var state = new CityState();
            ChallengeEngine engine = Fixtures.Engine(catalog, state);

            // Bronze goal 100, hold 3 months.
            var values = new Dictionary<string, double> { { Metric.Population, 5000 }, { Metric.FerryRiders, 150 }, { Metric.FerryLines, 1 } };
            List<MedalAward> awards = new List<MedalAward>();
            for (int month = 10; month < 13; month++) awards.AddRange(engine.ProcessMonth(Sample(month, values)));

            MedalAward award = Assert.Single(awards.Where(a => a.ChallengeId == "ferryriders"));
            Assert.Equal(MedalLevel.Bronze, award.Level);
            Assert.Equal(12, state.Medals["ferryriders"].Steps[MedalLevel.Bronze].Month);
        }

        [Fact]
        public void Ferry_points_count_for_the_mayor_level_without_the_chapter_on_screen()
        {
            ChallengeCatalog catalog = BaseCatalog();
            var state = new CityState();
            state.Medals["ferryriders"] = Medal("ferryriders", MedalLevel.Gold, 50);

            LevelStatus status = Levels.StatusOf(LevelsPack(), catalog, state);
            Assert.Equal(3, status.Points);
        }

        [Fact]
        public void The_ferry_chapter_is_hidden_without_the_transit_slot()
        {
            ChallengeCatalog catalog = BaseCatalog();
            var state = new CityState();
            ChallengeEngine engine = Fixtures.Engine(catalog, state);

            CitySample now = Sample(0, new Dictionary<string, double> { { Metric.Population, 5000 } });
            WindowView shown = ViewBuilder.Build(catalog, engine, state, now, English(), true);
            WindowView hidden = ViewBuilder.Build(catalog, engine, state, now, English(), false);

            Assert.Contains(shown.Chapters, c => c.Id == TransitRules.Chapter);
            Assert.DoesNotContain(hidden.Chapters, c => c.Id == TransitRules.Chapter);
            Assert.DoesNotContain(hidden.Challenges, r => r.ChapterId == TransitRules.Chapter);
            Assert.Contains(shown.Challenges, r => r.ChapterId == TransitRules.Chapter);
        }
    }
}
