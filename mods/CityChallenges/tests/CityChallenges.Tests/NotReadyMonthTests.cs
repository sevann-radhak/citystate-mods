using System.Collections.Generic;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>A month with a value that is not ready (just after a load) does not exist for that challenge.</summary>
    public class NotReadyMonthTests
    {
        private const string Pack =
            "{\"version\":1,\"challenges\":[{\"id\":\"jobs\",\"chapter\":\"good-life\",\"kind\":\"level\",\"metric\":\"unemployment\",\"op\":\"<=\",\"minPop\":0," +
            "\"bronze\":{\"goal\":5,\"hold\":3},\"silver\":{\"goal\":5,\"hold\":36},\"gold\":{\"goal\":5,\"hold\":60}}]}";

        private static CitySample Month(int month, double unemployment)
        {
            return new CitySample(month, 10000, new Dictionary<string, double> { { Metric.Unemployment, unemployment } });
        }

        private static CitySample NotReady(int month)
        {
            return new CitySample(month, 10000, new Dictionary<string, double>(), false, false, new HashSet<string> { Metric.Unemployment });
        }

        [Fact]
        public void ANotReadyMonthAddsNothingBreaksNothingAndHidesNothing()
        {
            var state = new CityState();
            var engine = new ChallengeEngine(ChallengeCatalog.Parse(Pack, Metric.Known), state, line => { });
            engine.ProcessMonth(Month(1, 4));
            engine.ProcessMonth(Month(2, 4));

            Assert.Empty(engine.ProcessMonth(NotReady(3)));
            Assert.False(engine.IsHidden("jobs"));
            Assert.Equal(2, engine.Progress("jobs", MedalLevel.Bronze).Counter);
            Assert.Single(engine.ProcessMonth(Month(4, 4)));
        }

        [Fact]
        public void ALoadInEveryMonthNeverWinsByItself()
        {
            var state = new CityState();
            var engine = new ChallengeEngine(ChallengeCatalog.Parse(Pack, Metric.Known), state, line => { });
            for (int month = 1; month <= 12; month++) Assert.Empty(engine.ProcessMonth(NotReady(month)));
            Assert.Equal(0, engine.Progress("jobs", MedalLevel.Bronze).Counter);
        }
    }
}
