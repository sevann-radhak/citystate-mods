using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    public class HistoryAndHiddenTests
    {
        [Fact]
        public void History_runs_once_and_marks_medals_from_history()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson);
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            var history = Enumerable.Range(0, 12).Select(m => Fixtures.History(m, 80)).ToList();

            var awards = engine.CheckHistoryOnce(history);

            Assert.Single(awards);
            Assert.True(awards[0].FromHistory);
            Assert.Equal(11, awards[0].Month);
            Assert.True(state.HistoryChecked);
            Assert.True(state.Medals["race"].FromHistory);

            Assert.Empty(engine.CheckHistoryOnce(history));
        }

        [Fact]
        public void Hold_counters_from_history_carry_into_the_first_live_month()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson);
            var engine = Fixtures.Engine(catalog, new CityState());
            var history = Enumerable.Range(0, 11).Select(m => Fixtures.History(m, 80)).ToList();

            Assert.Empty(engine.CheckHistoryOnce(history));

            var awards = engine.ProcessMonth(Fixtures.Live(11, 80));

            Assert.Single(awards);
            Assert.False(awards[0].FromHistory);
            Assert.Equal(11, awards[0].Month);
        }

        [Fact]
        public void History_refuses_samples_not_marked_as_history()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson);
            var engine = Fixtures.Engine(catalog, new CityState());

            Assert.Throws<System.ArgumentException>(() => engine.CheckHistoryOnce(new List<CitySample> { Fixtures.Live(0, 80) }));
        }

        [Fact]
        public void History_refuses_months_out_of_order()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson);
            var engine = Fixtures.Engine(catalog, new CityState());
            var history = new List<CitySample> { Fixtures.History(5, 80), Fixtures.History(4, 80) };

            Assert.Throws<System.ArgumentException>(() => engine.CheckHistoryOnce(history));
        }

        [Fact]
        public void Missing_metric_in_history_skips_the_month_and_does_not_hide()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson);
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);
            var noValue = new CitySample(3, 10000, new Dictionary<string, double> { { "population", 10000 } }, false, true);

            engine.CheckHistoryOnce(new List<CitySample> { noValue });

            Assert.False(engine.IsHidden("race"));
        }

        [Fact]
        public void Missing_live_metric_hides_the_challenge_and_logs_once()
        {
            var catalog = Fixtures.Catalog(Fixtures.RaceJson, Fixtures.OnceJson);
            var log = new List<string>();
            var engine = Fixtures.Engine(catalog, new CityState(), log);
            var noValue = new CitySample(3, 10000, new Dictionary<string, double> { { "population", 10000 }, { "cash", 1 } });

            engine.ProcessMonth(noValue);
            engine.ProcessMonth(new CitySample(4, 10000, new Dictionary<string, double> { { "population", 10000 }, { "cash", 1 } }));

            Assert.True(engine.IsHidden("race"));
            Assert.True(engine.IsHidden("once"));
            Assert.Equal(2, log.Count);
        }

        [Fact]
        public void Other_challenges_keep_working_when_one_is_hidden()
        {
            string noCash = "{\"id\":\"nocash\",\"chapter\":\"c\",\"kind\":\"race\",\"metric\":\"cash\",\"op\":\">=\"," +
                            "\"bronze\":{\"goal\":0,\"hold\":1},\"silver\":{\"goal\":0,\"hold\":1,\"before\":12},\"gold\":{\"goal\":0,\"hold\":1,\"before\":6}}";
            var catalog = Fixtures.Catalog(Fixtures.OnceJson, noCash);
            var engine = Fixtures.Engine(catalog, new CityState());
            var sample = new CitySample(2, 10000, new Dictionary<string, double> { { "value", 80 }, { "population", 10000 } });

            var awards = engine.ProcessMonth(sample);

            Assert.Single(awards);
            Assert.Equal("once", awards[0].ChallengeId);
            Assert.True(engine.IsHidden("nocash"));
        }

        [Fact]
        public void Chapter_is_all_gold_only_when_every_challenge_is_gold()
        {
            var catalog = Fixtures.Catalog(Fixtures.OnceJson);
            var state = new CityState();
            var engine = Fixtures.Engine(catalog, state);

            Assert.False(engine.IsChapterAllGold("c"));
            engine.ProcessMonth(Fixtures.Live(5, 80));
            Assert.True(engine.IsChapterAllGold("c"));
            Assert.False(engine.IsChapterAllGold("missing"));
        }
    }
}
