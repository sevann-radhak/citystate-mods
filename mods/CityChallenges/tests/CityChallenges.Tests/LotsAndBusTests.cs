using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7, step A: the new metric names and their value rules. No game types.</summary>
    public class LotsAndBusTests
    {
        [Fact]
        public void Known_has_the_new_names_and_All_does_not_have_the_skipped_ones()
        {
            foreach (string name in new[] { Metric.AbandonedLots, Metric.AbandonedShare, Metric.Utilities, Metric.DebtShare, Metric.BusLines })
            {
                Assert.Contains(name, Metric.All);
                Assert.Contains(name, Metric.Known);
            }
            Assert.Contains(Metric.LandWaterLines, Metric.Known);
            Assert.Contains(Metric.RebuiltLots, Metric.Known);
            Assert.DoesNotContain(Metric.LandWaterLines, Metric.All);
            Assert.DoesNotContain(Metric.RebuiltLots, Metric.All);
        }

        [Fact]
        public void SkipsMonth_is_true_for_the_skipped_metrics_only()
        {
            foreach (string name in new[] { Metric.FerryRiders, Metric.FerryLines, Metric.BusLines, Metric.LandWaterLines, Metric.RebuiltLots })
            {
                Assert.True(Metric.SkipsMonth(name), name);
            }
            foreach (string name in new[] { Metric.Population, Metric.AbandonedShare, Metric.AbandonedLots, Metric.Utilities, Metric.DebtShare })
            {
                Assert.False(Metric.SkipsMonth(name), name);
            }
        }

        [Fact]
        public void Abandoned_share_gives_the_number_it_is_given()
        {
            LiveValue live = ValueRules.Apply(Metric.AbandonedShare, Reading.Number(25), 1000);
            Assert.True(live.HasValue);
            Assert.Equal(25, live.Value);
        }

        [Fact]
        public void Bus_lines_where_no_line_has_users_give_no_value()
        {
            LiveValue live = ValueRules.Apply(Metric.BusLines, Reading.NothingYet(), 1000);
            Assert.False(live.HasValue);
        }

        [Fact]
        public void Debt_share_gives_the_ratio_it_is_given()
        {
            LiveValue live = ValueRules.Apply(Metric.DebtShare, Reading.Number(12.5), 1000);
            Assert.True(live.HasValue);
            Assert.Equal(12.5, live.Value, 6);
        }
    }
}
