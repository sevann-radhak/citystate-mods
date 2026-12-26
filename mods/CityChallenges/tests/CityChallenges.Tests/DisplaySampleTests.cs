using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The display copy of a month: the metrics that do not exist yet are left out, the rest is kept.</summary>
    public class DisplaySampleTests
    {
        private static CitySample Sample()
        {
            var values = new Dictionary<string, double>
            {
                { Metric.Unemployment, 100 },   // fail value of "no residents"
                { Metric.GdpRank, 999 },        // fail value of "not ranked"
                { Metric.Stars, 3 }
            };
            return new CitySample(37, 1200, values, withHelp: true, isHistory: false);
        }

        [Fact]
        public void Without_leaves_out_the_given_metrics_and_keeps_the_rest()
        {
            CitySample copy = DisplaySample.Without(Sample(), new[] { Metric.Unemployment, Metric.GdpRank });

            Assert.False(copy.Values.ContainsKey(Metric.Unemployment));
            Assert.False(copy.Values.ContainsKey(Metric.GdpRank));
            Assert.Equal(3, copy.Values[Metric.Stars]);
        }

        [Fact]
        public void Without_keeps_the_month_population_and_help_mark()
        {
            CitySample copy = DisplaySample.Without(Sample(), new[] { Metric.Stars });

            Assert.Equal(37, copy.TotalMonths);
            Assert.Equal(3, copy.Year);
            Assert.Equal(1200, copy.Population);
            Assert.True(copy.WithHelp);
            Assert.False(copy.IsHistory);
        }

        [Fact]
        public void Without_does_not_change_the_full_sample()
        {
            CitySample full = Sample();

            DisplaySample.Without(full, new[] { Metric.Unemployment });

            Assert.Equal(100, full.Values[Metric.Unemployment]);
        }

        [Fact]
        public void Reading_for_display_has_no_value_for_a_metric_that_does_not_exist_yet()
        {
            var reading = new MonthReading(Sample(), new[] { Metric.Unemployment, Metric.GdpRank });

            CitySample shown = reading.ForDisplay();

            Assert.False(shown.Values.ContainsKey(Metric.Unemployment));
            Assert.False(shown.Values.ContainsKey(Metric.GdpRank));
            Assert.Equal(3, shown.Values[Metric.Stars]);
        }

        [Fact]
        public void Reading_keeps_the_full_sample_for_the_engine_with_its_fail_values()
        {
            var reading = new MonthReading(Sample(), new[] { Metric.Unemployment });

            Assert.Equal(100, reading.Sample.Values[Metric.Unemployment]);
            Assert.Contains(Metric.Unemployment, reading.NothingYet);
            Assert.DoesNotContain(Metric.Stars, reading.NothingYet);
        }

        [Fact]
        public void Placeholder_has_no_values_and_the_given_month()
        {
            CitySample placeholder = DisplaySample.Placeholder(25);

            Assert.Empty(placeholder.Values);
            Assert.Equal(25, placeholder.TotalMonths);
            Assert.Equal(2, placeholder.Year);
        }
    }
}
