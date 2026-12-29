using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>Runs the real ChallengeEngine with the real base.json pack.</summary>
    public class EngineIntegrationTests
    {
        private static ChallengeCatalog LoadBase()
        {
            string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "base.json"));
            ChallengeCatalog catalog = ChallengeCatalog.Parse(json, Metric.Known);
            Assert.Empty(catalog.Problems);
            return catalog;
        }

        private static CitySample Live(int month, int population, params KeyValuePair<string, double>[] values)
        {
            var dict = new Dictionary<string, double>();
            foreach (KeyValuePair<string, double> pair in values) dict[pair.Key] = pair.Value;
            return new CitySample(month, population, dict, false, false);
        }

        private static KeyValuePair<string, double> V(string metric, double value)
        {
            return new KeyValuePair<string, double>(metric, value);
        }

        [Fact]
        public void History_medal_of_smalllife_is_removed_and_a_live_month_does_not_give_one()
        {
            ChallengeCatalog catalog = LoadBase();
            var state = new CityState();
            var engine = new ChallengeEngine(catalog, state, null);

            // 24 months: months 1 to 23 are history, 24 is the current month. 2 stars = population 10,000.
            var stats = new FakeStats()
                .Set(HistoryBuilder.StarsIndex, Enumerable.Repeat(40f, 25).ToArray())
                .Set(HistoryBuilder.QualityOfLifeIndex, Enumerable.Repeat(90f, 24).ToArray());
            HistoryBuild history = HistoryBuilder.Build(stats.Get, 24, 24, false, null);
            Assert.Equal(1, history.FirstMonth);
            Assert.Equal(23, history.LastMonth);

            List<MedalAward> awards = engine.CheckHistoryOnce(history.Samples);

            // Sanity: the engine does give smalllife from history before the filter.
            Assert.Contains(awards, a => a.ChallengeId == "smalllife" && a.FromHistory);

            HistoryFilter.Apply(state, awards);

            Assert.DoesNotContain(awards, a => a.ChallengeId == "smalllife");
            Assert.False(state.Medals.ContainsKey("smalllife"));
            Assert.Equal(new[] { 0, 0, 0 }, state.CountersFor("smalllife"));

            // The live month 24 with population 12,000 (in range) and quality of life 90.
            List<MedalAward> live = engine.ProcessMonth(Live(24, 12000, V(Metric.QualityOfLife, 90), V(Metric.Population, 12000), V(Metric.Stars, 2)));

            Assert.DoesNotContain(live, a => a.ChallengeId == "smalllife");
            Assert.False(state.Medals.ContainsKey("smalllife"));
            // The count starts again at 1 (not 13): the history count was removed.
            Assert.Equal(1, state.CountersFor("smalllife")[0]);
        }

        [Fact]
        public void History_then_the_current_month_keeps_the_hold_counters()
        {
            ChallengeCatalog catalog = LoadBase();
            var state = new CityState();
            var engine = new ChallengeEngine(catalog, state, null);

            // n = 6 at month 6: months 1 to 5 are history. Health 90 (goal 75, hold 12 in base.json).
            var stats = new FakeStats()
                .Set(HistoryBuilder.StarsIndex, Enumerable.Repeat(40f, 7).ToArray())
                .Set(HistoryBuilder.HealthIndex, Enumerable.Repeat(90f, 6).ToArray());
            HistoryBuild history = HistoryBuilder.Build(stats.Get, 6, 6, false, null);
            Assert.Equal(5, history.Samples.Count);

            engine.CheckHistoryOnce(history.Samples);
            Assert.Equal(5, state.CountersFor("health")[0]);

            engine.ProcessMonth(Live(6, 10000, V(Metric.Health, 90), V(Metric.Population, 10000), V(Metric.Stars, 2)));

            // No gap: the counter goes on from 5 to 6.
            Assert.Equal(6, state.CountersFor("health")[0]);
            Assert.Equal(6, state.LastMonth);
        }

        [Fact]
        public void Control_a_gap_after_the_history_resets_the_counter()
        {
            ChallengeCatalog catalog = LoadBase();
            var state = new CityState();
            var engine = new ChallengeEngine(catalog, state, null);

            var stats = new FakeStats()
                .Set(HistoryBuilder.StarsIndex, Enumerable.Repeat(40f, 7).ToArray())
                .Set(HistoryBuilder.HealthIndex, Enumerable.Repeat(90f, 6).ToArray());
            HistoryBuild history = HistoryBuilder.Build(stats.Get, 6, 6, false, null);
            engine.CheckHistoryOnce(history.Samples);

            // Month 8 skips month 7: the count breaks.
            engine.ProcessMonth(Live(8, 10000, V(Metric.Health, 90), V(Metric.Population, 10000), V(Metric.Stars, 2)));
            Assert.Equal(1, state.CountersFor("health")[0]);
        }

        [Fact]
        public void Brand_new_city_through_ValueRules_hides_no_challenge()
        {
            ChallengeCatalog catalog = LoadBase();
            var state = new CityState();
            var engine = new ChallengeEngine(catalog, state, null);

            // Population 0, no ranking, no trips, no park, no building, no residents.
            int population = ValueRules.Population(0, 0);
            Assert.Equal(0, population);

            var readings = new Dictionary<string, Reading>();
            foreach (string metric in Metric.All) readings[metric] = Reading.Number(0);
            readings[Metric.Population] = Reading.Number(population);
            readings[Metric.ResidentialTaxMax] = Reading.Number(18);
            readings[Metric.Unemployment] = Reading.NothingYet();
            readings[Metric.CarShare] = Reading.NothingYet();
            readings[Metric.GdpRank] = Reading.NothingYet();
            readings[Metric.HdiRank] = Reading.NothingYet();
            readings[Metric.BestParkScore] = Reading.NothingYet();
            readings[Metric.MaxFloors] = Reading.NothingYet();
            readings[Metric.MiddleUpperShare] = Reading.NothingYet();
            readings[Metric.GdpPerCapita] = Reading.NothingYet();

            var values = new Dictionary<string, double>();
            foreach (string metric in Metric.All)
            {
                LiveValue live = ValueRules.Apply(metric, readings[metric], population);
                if (live.HasValue) values[metric] = live.Value;
            }

            // Every metric has a value, so none is missing.
            Assert.Equal(Metric.All.Length, values.Count);
            Assert.Equal(100, values[Metric.CarShare]);
            Assert.Equal(999, values[Metric.GdpRank]);
            Assert.Equal(999, values[Metric.HdiRank]);
            Assert.Equal(0, values[Metric.BestParkScore]);
            Assert.Equal(0, values[Metric.MaxFloors]);
            Assert.Equal(0, values[Metric.MiddleUpperShare]);
            Assert.Equal(0, values[Metric.GdpPerCapita]);
            Assert.Equal(100, values[Metric.Unemployment]);

            for (int month = 0; month < 3; month++)
            {
                engine.ProcessMonth(new CitySample(month, population, values, false, false));
            }

            Assert.Empty(engine.HiddenIds);
        }

        [Fact]
        public void Control_a_broken_reading_does_hide_its_challenge()
        {
            ChallengeCatalog catalog = LoadBase();
            var state = new CityState();
            var engine = new ChallengeEngine(catalog, state, null);

            // Health is broken: no value is sent for it, so the engine hides "health".
            LiveValue live = ValueRules.Apply(Metric.Health, Reading.Broken(), 10000);
            Assert.False(live.HasValue);

            engine.ProcessMonth(Live(0, 10000, V(Metric.Population, 10000), V(Metric.Stars, 2)));

            Assert.True(engine.IsHidden("health"));
        }
    }
}
