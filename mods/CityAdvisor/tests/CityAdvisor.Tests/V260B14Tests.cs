using System.Collections.Generic;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Robustness;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>CD3m: the panel refresh after a scan and the zone class rule, without the game.</summary>
    public class V260B14Tests
    {
        [Fact]
        public void AChangeWaitsForItsTimeAndThenIsDue()
        {
            Assert.False(PanelRefresh.IsDue(true, 100f, 105f, 12f, 30f));   // 5 s after the last draw: not yet
            Assert.Equal(112f, PanelRefresh.DueAt(true, 100f, 12f, 30f));
            Assert.True(PanelRefresh.IsDue(true, 100f, 112f, 12f, 30f));   // Due when its time is up, with no new scan
        }

        [Fact]
        public void AnUnchangedPanelKeepsItsLongerPause()
        {
            Assert.False(PanelRefresh.IsDue(false, 100f, 112f, 12f, 30f));
            Assert.True(PanelRefresh.IsDue(false, 100f, 130f, 12f, 30f));
        }

        private static DemandLine Line(TaxClass c, float demand) => new DemandLine(c, demand, 0f, 0f, 0f, 0, 0f, 0f);

        [Fact]
        public void AClassBelowOneLosesItsPlaces()
        {
            var lines = new[] { Line(TaxClass.LowIncome, 0.4f) };
            Assert.False(ZoneDemandRule.Keeps(lines, TaxClass.LowIncome));
        }

        [Fact]
        public void AClassAtOneKeepsItsPlaces()
        {
            var lines = new[] { Line(TaxClass.LowIncome, 1.0f), Line(TaxClass.MiddleIncome, 0.6f) };
            Assert.True(ZoneDemandRule.Keeps(lines, TaxClass.LowIncome));
            Assert.True(ZoneDemandRule.Keeps(lines, TaxClass.MiddleIncome));   // 0.6 rounds to 1
        }

        [Fact]
        public void NoReadOrNoLineChangesNothing()
        {
            Assert.True(ZoneDemandRule.Keeps(null, TaxClass.LowIncome));
            Assert.True(ZoneDemandRule.Keeps(new[] { Line(TaxClass.LowIncome, 0f) }, TaxClass.HighIncome));
        }
    }
}
