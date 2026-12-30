using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    public class LoadSettlingTests
    {
        [Theory]
        [InlineData(Metric.Unemployment, 0)]
        [InlineData(Metric.CarShare, 0)]
        [InlineData(Metric.AbandonedShare, 0)]
        [InlineData(Metric.CashFlow, 0)]
        [InlineData(Metric.GdpRank, 1)]
        [InlineData(Metric.Utilities, 0)]
        public void ADoubtfulValueIsNotReady(string metric, double value)
        {
            Assert.True(LoadSettling.NotReady(metric, Reading.Number(value), 30000));
        }

        [Theory]
        [InlineData(Metric.Unemployment, 15.3)]
        [InlineData(Metric.CashFlow, -5000)]
        [InlineData(Metric.GdpRank, 2)]
        [InlineData(Metric.Debt, 0)]
        [InlineData(Metric.Reserves, 0)]
        [InlineData(Metric.Stars, 0)]
        [InlineData(Metric.RebuiltLots, 0)]
        public void ARealValueCounts(string metric, double value)
        {
            Assert.False(LoadSettling.NotReady(metric, Reading.Number(value), 30000));
        }

        [Fact]
        public void NothingYetWaitsAndABrokenReadingDoesNot()
        {
            Assert.True(LoadSettling.NotReady(Metric.BusLines, Reading.NothingYet(), 30000));
            Assert.False(LoadSettling.NotReady(Metric.Unemployment, Reading.Broken(), 30000));
            Assert.False(LoadSettling.NotReady(Metric.Unemployment, Reading.Number(0), 0));
        }

        [Fact]
        public void OnlyTheFirstMonthsAfterALoadSettle()
        {
            Assert.True(LoadSettling.Settling(-1, 696));
            Assert.True(LoadSettling.Settling(696, 696));
            Assert.True(LoadSettling.Settling(696, 697));
            Assert.False(LoadSettling.Settling(696, 698));
        }
    }
}
