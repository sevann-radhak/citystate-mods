using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    public class RuleTests
    {
        [Fact]
        public void Race_gold_after_twelve_months_in_a_row()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson);
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);

            var awards = new List<MedalAward>();
            for (int m = 0; m <= 11; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 80)));

            Assert.Single(awards);
            Assert.Equal(MedalLevel.Gold, awards[0].Level);
            Assert.Equal(11, awards[0].Month);
        }

        [Fact]
        public void One_bad_month_restarts_the_count()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson);
            var engine = Fixtures.Engine(catalog, new CityState());

            var awards = new List<MedalAward>();
            for (int m = 0; m <= 23; m++)
            {
                double value = m == 11 ? 0 : 80;
                awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, value)));
            }

            Assert.Single(awards);
            Assert.Equal(23, awards[0].Month);
        }

        [Theory]
        [InlineData(71, MedalLevel.Gold)]
        [InlineData(72, MedalLevel.Silver)]
        [InlineData(73, MedalLevel.Silver)]
        public void Gold_year_limit_is_exact_at_months_71_72_73(int month, MedalLevel expected)
        {
            var catalog = Fixtures.Catalog(Fixtures.OnceJson);
            var engine = Fixtures.Engine(catalog, new CityState());

            var awards = engine.ProcessMonth(Fixtures.Live(month, 80));

            Assert.Single(awards);
            Assert.Equal(expected, awards[0].Level);
        }

        [Fact]
        public void Race_after_last_silver_year_gives_bronze_only()
        {
            var catalog = Fixtures.Catalog(Fixtures.OnceJson);
            var engine = Fixtures.Engine(catalog, new CityState());

            var awards = engine.ProcessMonth(Fixtures.Live(144, 80));

            Assert.Single(awards);
            Assert.Equal(MedalLevel.Bronze, awards[0].Level);
        }

        [Fact]
        public void Population_is_checked_only_in_the_medal_month()
        {
            string json = Fixtures.RaceJson.Replace("\"op\":\">=\",", "\"op\":\">=\",\"minPop\":5000,");
            var catalog = Fixtures.Catalog(json);
            var engine = Fixtures.Engine(catalog, new CityState());

            var awards = new List<MedalAward>();
            for (int m = 0; m <= 11; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 80, pop: 4000)));
            Assert.Empty(awards);

            awards.AddRange(engine.ProcessMonth(Fixtures.Live(12, 80, pop: 5000)));

            Assert.Single(awards);
            Assert.Equal(12, awards[0].Month);
            Assert.Equal(MedalLevel.Gold, awards[0].Level);
        }

        [Fact]
        public void Maximum_population_blocks_a_medal_above_it()
        {
            string json = Fixtures.LevelJson.Replace("\"op\":\">=\",", "\"op\":\">=\",\"minPop\":3000,\"maxPop\":15000,");
            var catalog = Fixtures.Catalog(json);
            var engine = Fixtures.Engine(catalog, new CityState());

            var awards = new List<MedalAward>();
            for (int m = 0; m <= 11; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 76, pop: 16000)));
            Assert.Empty(awards);

            // Population must be in range every month of the hold.
            for (int m = 12; m <= 23; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 76, pop: 15000)));
            Assert.Single(awards);
            Assert.Equal(MedalLevel.Bronze, awards[0].Level);
            Assert.Equal(23, awards[0].Month);
        }

        [Fact]
        public void Level_medals_go_up_and_never_down()
        {
            var catalog = Fixtures.Catalog(Fixtures.LevelJson);
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);

            var awards = new List<MedalAward>();
            for (int m = 0; m <= 11; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 76)));
            for (int m = 12; m <= 23; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 81)));
            for (int m = 24; m <= 35; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 76)));

            Assert.Equal(2, awards.Count);
            Assert.Equal(MedalLevel.Bronze, awards[0].Level);
            Assert.Equal(11, awards[0].Month);
            Assert.Equal(MedalLevel.Silver, awards[1].Level);
            Assert.Equal(23, awards[1].Month);
            Assert.Equal(MedalLevel.Silver, state.LevelOf("qol"));
        }

        [Fact]
        public void Hold_ladder_gives_bronze_silver_gold_at_12_36_60_months()
        {
            var catalog = Fixtures.Catalog(Fixtures.HoldLadderJson);
            var engine = Fixtures.Engine(catalog, new CityState());

            var awards = new List<MedalAward>();
            for (int m = 0; m <= 59; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 4)));

            Assert.Equal(new[] { 11, 35, 59 }, awards.Select(a => a.Month).ToArray());
            Assert.Equal(new[] { MedalLevel.Bronze, MedalLevel.Silver, MedalLevel.Gold }, awards.Select(a => a.Level).ToArray());
        }

        [Fact]
        public void Extra_condition_must_hold_in_every_month()
        {
            string json = Fixtures.LevelJson.Replace("\"op\":\">=\",", "\"op\":\">=\",\"also\":{\"metric\":\"cash\",\"op\":\">\",\"goal\":0},");
            var catalog = Fixtures.Catalog(json);
            var engine = Fixtures.Engine(catalog, new CityState());

            var awards = new List<MedalAward>();
            for (int m = 0; m <= 11; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 76, cash: -1)));
            Assert.Empty(awards);

            for (int m = 12; m <= 23; m++) awards.AddRange(engine.ProcessMonth(Fixtures.Live(m, 76, cash: 1)));
            Assert.Single(awards);
            Assert.Equal(23, awards[0].Month);
        }

        [Fact]
        public void Cheated_city_marks_new_medals_with_help()
        {
            var catalog = Fixtures.Catalog(Fixtures.OnceJson);
            var engine = Fixtures.Engine(catalog, new CityState());

            var awards = engine.ProcessMonth(Fixtures.Live(5, 80, withHelp: true));

            Assert.Single(awards);
            Assert.True(awards[0].WithHelp);
        }

        [Fact]
        public void A_medal_is_never_removed_when_the_value_falls()
        {
            var catalog = Fixtures.Catalog(Fixtures.OnceJson);
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);

            engine.ProcessMonth(Fixtures.Live(5, 80));
            engine.ProcessMonth(Fixtures.Live(6, 0));

            Assert.Equal(MedalLevel.Gold, state.LevelOf("once"));
        }

        [Fact]
        public void Process_month_refuses_history_samples()
        {
            var catalog = Fixtures.Catalog(Fixtures.OnceJson);
            var engine = Fixtures.Engine(catalog, new CityState());

            Assert.Throws<System.ArgumentException>(() => engine.ProcessMonth(Fixtures.History(1, 80)));
        }
    }
}
