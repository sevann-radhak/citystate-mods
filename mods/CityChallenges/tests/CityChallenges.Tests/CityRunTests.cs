using System;
using System.Collections.Generic;
using System.IO;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The month flow of one city, with the real engine.</summary>
    public class CityRunTests
    {
        // Level, goals 75, 80, 85 with hold 12 each. Tests feed value 90, which meets every tier.
        private const string Hold12Json =
            "{\"id\":\"h12\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"value\",\"op\":\">=\"," +
            "\"bronze\":{\"goal\":75,\"hold\":12},\"silver\":{\"goal\":80,\"hold\":12},\"gold\":{\"goal\":85,\"hold\":12}}";

        private static List<CitySample> HistoryMonths(int first, int last, double value, int pop = 10000)
        {
            var list = new List<CitySample>();
            for (int m = first; m <= last; m++) list.Add(Fixtures.History(m, value, pop));
            return list;
        }

        private static Func<HistoryBuild> History(List<CitySample> samples)
        {
            return () => new HistoryBuild(samples, samples.Count == 0 ? -1 : samples[0].TotalMonths,
                samples.Count == 0 ? -1 : samples[samples.Count - 1].TotalMonths);
        }

        private static ChallengeCatalog BasePack()
        {
            string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "base.json"));
            return ChallengeCatalog.Parse(json, Metric.Known);
        }

        [Fact]
        public void FirstMonth_HistoryThenLive_NoGap()
        {
            var state = new CityState();
            var run = new CityRun(Fixtures.Catalog(Hold12Json), state, null);

            // History months 0 to 9 count 10 of 12. Live month 10 makes 11: no medal yet, and no reset.
            MonthOutcome first = run.Month(Fixtures.Live(10, 90), History(HistoryMonths(0, 9, 90)));
            Assert.True(first.Ran);
            Assert.True(first.FirstCheck);
            Assert.Empty(first.Awards);
            Assert.Equal(11, state.CountersFor("h12")[2]);
            Assert.Equal(10, state.LastMonth);

            // Live month 11 completes the hold: gold, and it is a live medal.
            MonthOutcome second = run.Month(Fixtures.Live(11, 90), null);
            Assert.True(second.Ran);
            Assert.False(second.FirstCheck);
            Assert.Single(second.Awards);
            Assert.Equal(MedalLevel.Gold, second.Awards[0].Level);
            Assert.Equal(11, second.Awards[0].Month);
            Assert.False(second.Awards[0].FromHistory);
        }

        [Fact]
        public void History_CompletesHoldBeforeLiveMonth()
        {
            var state = new CityState();
            var run = new CityRun(Fixtures.Catalog(Hold12Json), state, null);

            // History months 0 to 11 complete the hold: the medal is from history, and the live month adds nothing.
            MonthOutcome first = run.Month(Fixtures.Live(12, 90), History(HistoryMonths(0, 11, 90)));
            Assert.True(first.FirstCheck);
            Assert.Single(first.Awards);
            Assert.True(first.Awards[0].FromHistory);
            Assert.Equal(11, first.Awards[0].Month);
            Assert.Equal(MedalLevel.Gold, state.LevelOf("h12"));
        }

        [Fact]
        public void SmallLife_GetsNothingFromHistory()
        {
            var state = new CityState();
            var run = new CityRun(BasePack(), state, null);

            // Quality of life 90 and 10,000 residents for 14 history months: the engine would give smalllife a bronze medal.
            var values = new Dictionary<string, double>
            {
                { Metric.QualityOfLife, 90 },
                { Metric.Population, 10000 },
                { Metric.Stars, 0 }
            };
            var history = new List<CitySample>();
            for (int m = 0; m <= 13; m++) history.Add(new CitySample(m, 10000, values, false, true));

            MonthOutcome first = run.Month(new CitySample(14, 10000, values, false, false), History(history));
            Assert.True(first.FirstCheck);
            Assert.DoesNotContain(first.Awards, a => a.ChallengeId == "smalllife");
            Assert.Equal(MedalLevel.None, state.LevelOf("smalllife"));
            Assert.False(state.Medals.ContainsKey("smalllife"));
            // Only live month 14 is counted: the 14 history months did not add to the count.
            Assert.All(state.CountersFor("smalllife"), c => Assert.Equal(1, c));

            // The next live month is counted on top of month 14.
            var liveValues = new Dictionary<string, double>(values);
            MonthOutcome live = run.Month(new CitySample(15, 10000, liveValues, false, false), null);
            Assert.True(live.Ran);
            Assert.Equal(2, state.CountersFor("smalllife")[0]);
            Assert.DoesNotContain(live.Awards, a => a.ChallengeId == "smalllife");
        }

        [Fact]
        public void FailedHistoryRead_CallsNothing()
        {
            var state = new CityState();
            var run = new CityRun(Fixtures.Catalog(Hold12Json), state, null);

            int calls = 0;
            MonthOutcome failed = run.Month(Fixtures.Live(10, 90), () => { calls++; return null; });

            Assert.False(failed.Ran);
            Assert.False(failed.FirstCheck);
            Assert.Empty(failed.Awards);
            Assert.NotNull(failed.Note);
            Assert.Equal(1, calls);
            Assert.False(state.HistoryChecked);
            Assert.Equal(-1, state.LastMonth);
            Assert.Empty(state.Counters);
            Assert.Empty(state.Medals);
            Assert.Null(run.LastSample);

            // The next month tries again and runs the whole check.
            MonthOutcome next = run.Month(Fixtures.Live(11, 90), History(HistoryMonths(0, 10, 90)));
            Assert.True(next.Ran);
            Assert.True(next.FirstCheck);
            Assert.True(state.HistoryChecked);
            Assert.Equal(11, state.LastMonth);
            Assert.Equal(12, state.CountersFor("h12")[2]);
            Assert.Equal(MedalLevel.Gold, next.Awards.Count == 1 ? next.Awards[0].Level : MedalLevel.None);
        }

        [Fact]
        public void HistoryNotCheckedAgain_AfterFirstCheck()
        {
            var state = new CityState();
            var run = new CityRun(Fixtures.Catalog(Hold12Json), state, null);

            run.Month(Fixtures.Live(10, 90), History(HistoryMonths(0, 9, 90)));

            bool called = false;
            MonthOutcome later = run.Month(Fixtures.Live(11, 90), () => { called = true; return null; });
            Assert.False(called);
            Assert.True(later.Ran);
            Assert.False(later.FirstCheck);
        }

        [Fact]
        public void UnreadableSave_CountsNothing()
        {
            string text = "{\"format\":\"city-challenges\",\"version\":99}";
            LoadResult loaded = CityLoad.Read(text, null);
            Assert.True(loaded.CanCount);
            Assert.NotNull(loaded.Problem);

            var run = new CityRun(Fixtures.Catalog(Hold12Json), loaded.State, null);
            bool called = false;
            MonthOutcome outcome = run.Month(Fixtures.Live(10, 90), () => { called = true; return null; });

            Assert.False(outcome.Ran);
            Assert.False(called);
            Assert.Equal(text, loaded.State.Unreadable);
        }

        [Fact]
        public void LowriseHasGold_FollowsTheState()
        {
            var state = new CityState();
            var run = new CityRun(BasePack(), state, null);
            Assert.False(run.LowriseHasGold);

            state.Medals["lowrise"] = new MedalRecord { ChallengeId = "lowrise", Level = MedalLevel.Gold, Month = 5 };
            Assert.True(run.LowriseHasGold);
        }

        [Fact]
        public void SecondCity_StartsEmpty()
        {
            var catalog = Fixtures.Catalog(Hold12Json);

            var first = new CityState();
            var firstRun = new CityRun(catalog, first, null);
            firstRun.Month(Fixtures.Live(10, 90), History(HistoryMonths(0, 9, 90)));
            firstRun.Month(Fixtures.Live(11, 90), null);
            Assert.Equal(MedalLevel.Gold, first.LevelOf("h12"));

            // A new city has no file: it starts from a new state.
            CityState second = CityLoad.Read(null, null).State;
            Assert.Empty(second.Medals);
            Assert.Empty(second.Counters);
            Assert.False(second.HistoryChecked);
            Assert.Equal(-1, second.LastMonth);

            var secondRun = new CityRun(catalog, second, null);
            MonthOutcome outcome = secondRun.Month(Fixtures.Live(12, 90), History(new List<CitySample>()));
            Assert.True(outcome.Ran);
            Assert.True(outcome.FirstCheck);
            Assert.Empty(outcome.Awards);
            Assert.Equal(1, second.CountersFor("h12")[2]);
            Assert.Equal(MedalLevel.None, second.LevelOf("h12"));
        }

        [Fact]
        public void NullLive_Throws()
        {
            var run = new CityRun(Fixtures.Catalog(Hold12Json), new CityState(), null);
            Assert.Throws<ArgumentNullException>(() => run.Month(null, null));
        }

        [Fact]
        public void HistorySample_InLive_Throws()
        {
            var run = new CityRun(Fixtures.Catalog(Hold12Json), new CityState(), null);
            Assert.Throws<ArgumentException>(() => run.Month(Fixtures.History(5, 90), null));
        }
    }
}
