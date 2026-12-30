using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    public class ViewModelTests
    {
        // Small English table for the tests. Missing keys would show as [key].
        private static TextTable Texts()
        {
            return new TextTable(new Dictionary<string, string>
            {
                { TextKeys.ProgressMonths, "{0} of {1} months" },
                { TextKeys.StatusNoData, "no data" },
                { TextKeys.StatusGold, "all done" },
                { TextKeys.StatusYearPassed, "out of reach" },
                { TextKeys.StatusInProgress, "in progress" },
                { TextKeys.StatusMedalYearPassed, "{0} medal. Higher medals are out of reach by year." },
                { TextKeys.StatusNeedsPopulation, "Needs {0} residents or more" },
                { TextKeys.MedalGold, "Gold" },
                { TextKeys.MedalSilver, "Silver" },
                { TextKeys.MedalBronze, "Bronze" },
                { TextKeys.MedalWonIn, "won in year {0}" },
                { TextKeys.MedalWithHelp, "with help" },
                { TextKeys.WindowHeader, "Year {0}" },
                { TextKeys.WindowMedals, "Gold {0}   Silver {1}   Bronze {2}" },
                { TextKeys.ChapterCount, "{0}/{1}" },
                { TextKeys.ChapterName("c"), "Chapter C" },
                { TextKeys.ChallengeName("once"), "Once" },
                { TextKeys.ChallengeDescription("once"), "Once." },
                { TextKeys.ChallengeName("race"), "Race" },
                { TextKeys.ChallengeDescription("race"), "Race." },
                { TextKeys.ChallengeName("qol"), "Quality" },
                { TextKeys.ChallengeDescription("qol"), "Quality." }
            });
        }

        private static ChallengeCatalog Catalog()
        {
            return Fixtures.Catalog(Fixtures.OnceJson, Fixtures.RaceJson, Fixtures.LevelJson);
        }

        private static ChallengeRow Row(WindowView view, string id)
        {
            return view.Challenges.Single(r => r.Id == id);
        }

        [Fact]
        public void Won_gold_shows_year_note_and_all_done()
        {
            var catalog = Catalog();
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            engine.ProcessMonth(Fixtures.Live(5, 80));

            WindowView view = ViewBuilder.Build(catalog, engine, state, Fixtures.Live(5, 80), Texts());
            ChallengeRow once = Row(view, "once");

            Assert.Equal(MedalLevel.Gold, once.Medal);
            Assert.Equal("Gold", once.MedalName);
            Assert.Equal("won in year 0", once.MedalNote);
            Assert.Equal("all done", once.StatusText);
            Assert.Null(once.NextLevel);
            Assert.True(once.Tiers.All(t => t.Status == TierStatus.Won));
        }

        [Fact]
        public void Gold_out_of_reach_by_year_shows_year_passed_and_next_tier_is_bronze()
        {
            var catalog = Catalog();
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            var sample = Fixtures.Live(72, 0);

            WindowView view = ViewBuilder.Build(catalog, engine, state, sample, Texts());
            ChallengeRow once = Row(view, "once");

            // Gold: before year 6 = month 72, so out of reach at 72. Silver: before year 12, still open.
            Assert.Equal(TierStatus.YearPassed, once.Tiers[2].Status);
            Assert.Equal(TierStatus.InProgress, once.Tiers[1].Status);
            Assert.Equal(MedalLevel.Bronze, once.NextLevel);
            Assert.Equal("in progress", once.StatusText);
            Assert.Equal("", once.ProgressText); // one-month hold: no progress text
        }

        // a bronze medal with both year limits passed
        [Fact]
        public void Held_medal_with_higher_tiers_out_of_reach_shows_medal_text()
        {
            var catalog = Catalog();
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            // Race: silver before year 12 (144), gold before year 5 (60). Bronze at month 155.
            for (int m = 144; m <= 155; m++) engine.ProcessMonth(Fixtures.Live(m, 80));

            WindowView view = ViewBuilder.Build(catalog, engine, state, Fixtures.Live(156, 80), Texts());
            ChallengeRow race = Row(view, "race");

            Assert.Equal(MedalLevel.Bronze, race.Medal);
            Assert.Null(race.NextLevel);
            Assert.Equal("Bronze medal. Higher medals are out of reach by year.", race.StatusText);
        }

        [Fact]
        public void Progress_text_shows_months_of_the_next_tier()
        {
            var catalog = Catalog();
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            for (int m = 0; m < 7; m++) engine.ProcessMonth(Fixtures.Live(m, 80));

            WindowView view = ViewBuilder.Build(catalog, engine, state, Fixtures.Live(6, 80), Texts());
            ChallengeRow race = Row(view, "race");

            Assert.Equal(MedalLevel.Bronze, race.NextLevel);
            Assert.Equal("7 of 12 months", race.ProgressText);
            Assert.Equal(5, race.Tiers[0].MonthsLeft);
            Assert.Equal("in progress", race.StatusText);
        }

        private static string NeedsResidents(int residents)
        {
            return "Needs " + residents.ToString("N0", CultureInfo.CurrentCulture) + " residents or more";
        }

        [Fact]
        public void Hold_complete_in_a_too_small_city_shows_the_residents_needed_instead_of_the_months()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson.Replace("\"metric\":\"value\",", "\"metric\":\"value\",\"minPop\":20000,"));
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            for (int m = 0; m < 20; m++) engine.ProcessMonth(Fixtures.Live(m, 80));

            ChallengeRow race = Row(ViewBuilder.Build(catalog, engine, state, Fixtures.Live(19, 80), Texts()), "race");

            Assert.Equal(MedalLevel.None, race.Medal);
            Assert.Equal(MedalLevel.Bronze, race.NextLevel);
            Assert.Equal("", race.ProgressText);
            Assert.Equal(NeedsResidents(20000), race.StatusText);
        }

        [Fact]
        public void One_month_hold_met_in_a_too_small_city_shows_the_residents_needed()
        {
            var catalog = Fixtures.Catalog(Fixtures.OnceJson.Replace("\"metric\":\"value\",", "\"metric\":\"value\",\"minPop\":20000,"));
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            engine.ProcessMonth(Fixtures.Live(0, 80));

            ChallengeRow once = Row(ViewBuilder.Build(catalog, engine, state, Fixtures.Live(0, 80), Texts()), "once");

            Assert.Equal(MedalLevel.None, once.Medal);
            Assert.Equal("", once.ProgressText);
            Assert.Equal(NeedsResidents(20000), once.StatusText);
        }

        [Fact]
        public void Hold_not_yet_complete_in_a_too_small_city_still_shows_the_months()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson.Replace("\"metric\":\"value\",", "\"metric\":\"value\",\"minPop\":20000,"));
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            for (int m = 0; m < 5; m++) engine.ProcessMonth(Fixtures.Live(m, 80));

            ChallengeRow race = Row(ViewBuilder.Build(catalog, engine, state, Fixtures.Live(4, 80), Texts()), "race");

            Assert.Equal("5 of 12 months", race.ProgressText);
            Assert.Equal("in progress", race.StatusText);
        }

        [Fact]
        public void Hold_complete_in_a_city_with_enough_residents_is_not_blocked()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson.Replace("\"metric\":\"value\",", "\"metric\":\"value\",\"minPop\":20000,"));
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            for (int m = 0; m < 20; m++) engine.ProcessMonth(Fixtures.Live(m, 80, pop: 25000));

            ChallengeRow race = Row(ViewBuilder.Build(catalog, engine, state, Fixtures.Live(19, 80, pop: 25000), Texts()), "race");

            Assert.Equal(MedalLevel.Gold, race.Medal); // all three tiers complete in the same month
            Assert.Equal("all done", race.StatusText);
            Assert.DoesNotContain("Needs", race.StatusText);
        }

        [Fact]
        public void Hold_complete_without_a_current_sample_is_not_blocked()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson.Replace("\"metric\":\"value\",", "\"metric\":\"value\",\"minPop\":20000,"));
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            for (int m = 0; m < 20; m++) engine.ProcessMonth(Fixtures.Live(m, 80));

            ChallengeRow race = Row(ViewBuilder.Build(catalog, engine, state, null, Texts()), "race");

            Assert.Equal("12 of 12 months", race.ProgressText);
            Assert.Equal("in progress", race.StatusText);
        }

        [Fact]
        public void Live_value_is_shown_when_the_metric_has_one()
        {
            var catalog = Catalog();
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);

            WindowView view = ViewBuilder.Build(catalog, engine, state, Fixtures.Live(3, 83), Texts());

            Assert.Equal(83, Row(view, "qol").Value);
        }

        [Fact]
        public void Hidden_challenge_shows_no_data()
        {
            var catalog = Catalog();
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            var noValue = new CitySample(3, 10000, new Dictionary<string, double> { { "population", 10000 } });
            engine.ProcessMonth(noValue);

            WindowView view = ViewBuilder.Build(catalog, engine, state, noValue, Texts());
            ChallengeRow race = Row(view, "race");

            Assert.True(race.Hidden);
            Assert.Null(race.Value);
            Assert.Equal("no data", race.StatusText);
        }

        [Fact]
        public void Chapter_and_header_counts_match_the_medals()
        {
            var catalog = Catalog();
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            engine.ProcessMonth(Fixtures.Live(5, 80));

            WindowView view = ViewBuilder.Build(catalog, engine, state, Fixtures.Live(5, 80), Texts());

            Assert.Equal("Year 0", view.Header);
            Assert.Equal("Gold 1   Silver 0   Bronze 0", view.MedalCounts);
            Assert.Single(view.Chapters);
            Assert.Equal("1/3", view.Chapters[0].CountText);
            Assert.Equal("Chapter C", view.Chapters[0].Title);
        }

        [Fact]
        public void Works_with_the_real_pack_and_english_texts()
        {
            string packJson = File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "base.json"));
            var catalog = ChallengeCatalog.Parse(packJson, Metric.Known);
            var texts = TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);

            WindowView view = ViewBuilder.Build(catalog, engine, state, null, texts);

            Assert.Equal(36, view.Challenges.Count);
            Assert.Equal(9, view.Chapters.Count);
            Assert.All(view.Challenges, r => Assert.DoesNotContain("[", r.Title));
            Assert.All(view.Challenges, r => Assert.DoesNotContain("[", r.Description));
            // Month 0, nothing held: every tier is still open.
            Assert.All(view.Challenges, r => Assert.All(r.Tiers, t => Assert.Equal(TierStatus.InProgress, t.Status)));
        }
    }
}
