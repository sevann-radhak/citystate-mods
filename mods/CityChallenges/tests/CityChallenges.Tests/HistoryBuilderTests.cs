using System;
using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    public class HistoryBuilderTests
    {
        private static readonly int[] MiddleUpper = { 44, 45, 46 };

        private static HistoryBuild Build(FakeStats stats, int totalMonths, int n, bool withHelp = false, int[] middle = null)
        {
            return HistoryBuilder.Build(stats.Get, totalMonths, n, withHelp, middle);
        }

        private static int[] Months(HistoryBuild build)
        {
            return build.Samples.Select(s => s.TotalMonths).ToArray();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public void No_entries_gives_an_empty_list(int n)
        {
            HistoryBuild build = Build(new FakeStats(), 10, n);
            Assert.Empty(build.Samples);
            Assert.Equal(-1, build.FirstMonth);
            Assert.Equal(-1, build.LastMonth);
        }

        [Fact]
        public void No_month_before_the_current_month_gives_an_empty_list()
        {
            HistoryBuild build = Build(new FakeStats(), 0, 5);
            Assert.Empty(build.Samples);
            Assert.Equal(-1, build.FirstMonth);
        }

        [Fact]
        public void Month_mapping_when_n_is_smaller_than_totalMonths_plus_one()
        {
            // totalMonths 10, n 2: entry 0 is month 9; entry 1 is the current month (10), not built.
            HistoryBuild build = Build(new FakeStats(), 10, 2);
            Assert.Equal(new[] { 9 }, Months(build));
            Assert.Equal(9, build.FirstMonth);
            Assert.Equal(9, build.LastMonth);
        }

        [Fact]
        public void Month_mapping_with_a_longer_run_ends_at_the_month_before_the_current()
        {
            // totalMonths 10, n 3: entries are months 8, 9, 10. Month 10 is the current month.
            HistoryBuild build = Build(new FakeStats(), 10, 3);
            Assert.Equal(new[] { 8, 9 }, Months(build));
            Assert.Equal(8, build.FirstMonth);
            Assert.Equal(9, build.LastMonth);
        }

        [Fact]
        public void Month_mapping_when_n_is_totalMonths_plus_one_starts_at_month_zero()
        {
            // totalMonths 4, n 5: entries are months 0, 1, 2, 3, 4. Month 4 is the current month.
            HistoryBuild build = Build(new FakeStats(), 4, 5);
            Assert.Equal(new[] { 0, 1, 2, 3 }, Months(build));
            Assert.Equal(0, build.FirstMonth);
            Assert.Equal(3, build.LastMonth);
        }

        [Fact]
        public void Month_mapping_when_n_is_larger_than_totalMonths_plus_one_skips_negative_months()
        {
            // totalMonths 3, n 10: entries 0 to 9 are months -6 to 3. Only 0, 1, 2 are built.
            HistoryBuild build = Build(new FakeStats(), 3, 10);
            Assert.Equal(new[] { 0, 1, 2 }, Months(build));
            Assert.Equal(0, build.FirstMonth);
            Assert.Equal(2, build.LastMonth);
        }

        [Fact]
        public void Current_month_is_never_history()
        {
            HistoryBuild build = Build(new FakeStats(), 12, 30);
            Assert.All(build.Samples, s => Assert.True(s.TotalMonths < 12));
            Assert.All(build.Samples, s => Assert.True(s.IsHistory));
        }

        [Fact]
        public void Samples_are_in_increasing_month_order()
        {
            HistoryBuild build = Build(new FakeStats(), 20, 15);
            int[] months = Months(build);
            Assert.Equal(months.OrderBy(m => m).ToArray(), months);
            Assert.Equal(months.Distinct().Count(), months.Length);
        }

        [Fact]
        public void Star_of_month_i_is_read_from_entry_i_plus_one()
        {
            // totalMonths 3, n 3: entries 0 and 1 are built (months 1 and 2).
            // Stars: entry 0 reads index 17 at 1 (stored 60 = 3 stars); entry 1 reads index 17 at 2 (stored 100 = 5 stars).
            var stats = new FakeStats().Set(HistoryBuilder.StarsIndex, 180f, 60f, 100f, 0f);
            HistoryBuild build = Build(stats, 3, 3);

            Assert.Equal(new[] { 1, 2 }, Months(build));
            Assert.Equal(3.0, build.Samples[0].Values[Metric.Stars]);
            Assert.Equal(50000, build.Samples[0].Population);
            Assert.Equal(5.0, build.Samples[1].Values[Metric.Stars]);
            Assert.Equal(200000, build.Samples[1].Population);
        }

        [Fact]
        public void Population_stand_in_for_each_star_count()
        {
            // totalMonths 7, n 7: months 1 to 6. Month m has stars m - 1 (stored as stars x 20), so stars 0 to 5.
            var stats = new FakeStats().Set(HistoryBuilder.StarsIndex, 180f, 0f, 20f, 40f, 60f, 80f, 100f);
            HistoryBuild build = Build(stats, 7, 7);

            int[] expectedPopulation = { 0, 2000, 10000, 50000, 100000, 200000 };
            Assert.Equal(6, build.Samples.Count);
            for (int stars = 0; stars <= 5; stars++)
            {
                CitySample sample = build.Samples[stars];
                Assert.Equal(stars + 1, sample.TotalMonths);
                Assert.Equal(expectedPopulation[stars], sample.Population);
                Assert.Equal(stars, sample.Values[Metric.Stars]);

                if (stars >= 1)
                    Assert.Equal(expectedPopulation[stars], sample.Values[Metric.Population]);
                else
                    Assert.False(sample.Values.ContainsKey(Metric.Population));
            }
        }

        [Fact]
        public void Mapping_of_values_to_their_indexes_and_no_other_metrics()
        {
            // totalMonths 2, n 2: one built month (1). Entry 0 holds the values.
            var stats = new FakeStats()
                .Set(HistoryBuilder.StarsIndex, 0f, 40f)
                .Set(HistoryBuilder.HealthIndex, 61f)
                .Set(HistoryBuilder.EducationIndex, 62f)
                .Set(HistoryBuilder.UnemploymentIndex, 4.5f)
                .Set(HistoryBuilder.QualityOfLifeIndex, 63f)
                .Set(HistoryBuilder.CleanAirIndex, 64f)
                .Set(HistoryBuilder.CarShareIndex, 7f)
                .Set(HistoryBuilder.TrafficFlowIndex, 65f)
                .Set(HistoryBuilder.DebtIndex, 0.5f)
                .Set(44, 10f).Set(45, 20f).Set(46, 30f);

            HistoryBuild build = Build(stats, 2, 2, withHelp: true, middle: MiddleUpper);
            Assert.Single(build.Samples);
            CitySample s = build.Samples[0];

            Assert.True(s.IsHistory);
            Assert.True(s.WithHelp);
            Assert.Equal(1, s.TotalMonths);
            Assert.Equal(10000, s.Population);

            var expectedKeys = new HashSet<string>
            {
                Metric.Stars, Metric.Population, Metric.Health, Metric.Education, Metric.Unemployment,
                Metric.QualityOfLife, Metric.CleanAir, Metric.CarShare, Metric.TrafficFlow,
                Metric.MiddleUpperShare, Metric.Debt
            };
            Assert.True(expectedKeys.SetEquals(s.Values.Keys), string.Join(",", s.Values.Keys));

            Assert.Equal(2.0, s.Values[Metric.Stars]);
            Assert.Equal(61.0, s.Values[Metric.Health]);
            Assert.Equal(62.0, s.Values[Metric.Education]);
            Assert.Equal(4.5, s.Values[Metric.Unemployment]);
            Assert.Equal(63.0, s.Values[Metric.QualityOfLife]);
            Assert.Equal(64.0, s.Values[Metric.CleanAir]);
            Assert.Equal(7.0, s.Values[Metric.CarShare]);
            Assert.Equal(65.0, s.Values[Metric.TrafficFlow]);
            Assert.Equal(60.0, s.Values[Metric.MiddleUpperShare]);
            Assert.Equal(0.5, s.Values[Metric.Debt]);
        }

        [Fact]
        public void Debt_is_kept_raw_without_rounding()
        {
            var stats = new FakeStats().Set(HistoryBuilder.StarsIndex, 0f, 40f).Set(HistoryBuilder.DebtIndex, 0.4f);
            HistoryBuild build = Build(stats, 2, 2);
            Assert.Equal(0.4f, (float)build.Samples[0].Values[Metric.Debt]);
        }

        [Fact]
        public void Unemployment_and_car_share_are_left_out_when_zero_or_below()
        {
            var stats = new FakeStats()
                .Set(HistoryBuilder.StarsIndex, 0f, 40f)
                .Set(HistoryBuilder.UnemploymentIndex, 0f)
                .Set(HistoryBuilder.CarShareIndex, -1f);
            HistoryBuild build = Build(stats, 2, 2);
            Assert.False(build.Samples[0].Values.ContainsKey(Metric.Unemployment));
            Assert.False(build.Samples[0].Values.ContainsKey(Metric.CarShare));
        }

        [Fact]
        public void Zero_is_kept_for_health_cleanAir_and_traffic()
        {
            var stats = new FakeStats()
                .Set(HistoryBuilder.StarsIndex, 0f, 40f)
                .Set(HistoryBuilder.HealthIndex, 0f)
                .Set(HistoryBuilder.CleanAirIndex, 0f)
                .Set(HistoryBuilder.TrafficFlowIndex, 0f);
            HistoryBuild build = Build(stats, 2, 2);
            Assert.Equal(0.0, build.Samples[0].Values[Metric.Health]);
            Assert.Equal(0.0, build.Samples[0].Values[Metric.CleanAir]);
            Assert.Equal(0.0, build.Samples[0].Values[Metric.TrafficFlow]);
        }

        [Fact]
        public void NaN_and_infinity_values_are_left_out()
        {
            var stats = new FakeStats()
                .Set(HistoryBuilder.StarsIndex, 0f, 40f)
                .Set(HistoryBuilder.HealthIndex, float.NaN)
                .Set(HistoryBuilder.EducationIndex, float.PositiveInfinity)
                .Set(HistoryBuilder.QualityOfLifeIndex, float.NegativeInfinity)
                .Set(HistoryBuilder.UnemploymentIndex, float.NaN)
                .Set(HistoryBuilder.CarShareIndex, float.PositiveInfinity)
                .Set(HistoryBuilder.DebtIndex, float.NaN);
            HistoryBuild build = Build(stats, 2, 2);
            CitySample s = build.Samples[0];

            Assert.False(s.Values.ContainsKey(Metric.Health));
            Assert.False(s.Values.ContainsKey(Metric.Education));
            Assert.False(s.Values.ContainsKey(Metric.QualityOfLife));
            Assert.False(s.Values.ContainsKey(Metric.Unemployment));
            Assert.False(s.Values.ContainsKey(Metric.CarShare));
            Assert.False(s.Values.ContainsKey(Metric.Debt));
            Assert.True(s.Values.Values.All(v => !double.IsNaN(v) && !double.IsInfinity(v)));
        }

        [Fact]
        public void Middle_upper_is_left_out_when_indexes_are_null_or_empty()
        {
            var stats = new FakeStats().Set(HistoryBuilder.StarsIndex, 0f, 40f).Set(44, 10f);
            Assert.False(Build(stats, 2, 2, middle: null).Samples[0].Values.ContainsKey(Metric.MiddleUpperShare));
            Assert.False(Build(stats, 2, 2, middle: new int[0]).Samples[0].Values.ContainsKey(Metric.MiddleUpperShare));
        }

        [Fact]
        public void Middle_upper_is_left_out_when_one_index_is_NaN()
        {
            var stats = new FakeStats().Set(HistoryBuilder.StarsIndex, 0f, 40f).Set(44, 10f).Set(45, float.NaN);
            HistoryBuild build = Build(stats, 2, 2, middle: MiddleUpper);
            Assert.False(build.Samples[0].Values.ContainsKey(Metric.MiddleUpperShare));
        }

        [Fact]
        public void Debt_is_left_out_in_every_month_when_all_entries_are_zero()
        {
            var stats = new FakeStats().Set(HistoryBuilder.StarsIndex, 180f, 40f, 40f, 40f).Set(HistoryBuilder.DebtIndex, 0f, 0f, 0f);
            HistoryBuild build = Build(stats, 3, 3);
            Assert.Equal(2, build.Samples.Count);
            Assert.All(build.Samples, s => Assert.False(s.Values.ContainsKey(Metric.Debt)));
        }

        [Fact]
        public void Debt_is_kept_in_every_month_when_only_the_current_month_entry_is_not_zero()
        {
            // The zero check covers all entries 0 to n-1. Entry 2 is the current month, but it is not zero,
            // so debt is recorded: every built month gets the debt value, also the zero ones.
            var stats = new FakeStats().Set(HistoryBuilder.StarsIndex, 180f, 40f, 40f, 40f).Set(HistoryBuilder.DebtIndex, 0f, 0f, 0.25f);
            HistoryBuild build = Build(stats, 3, 3);
            Assert.Equal(2, build.Samples.Count);
            Assert.All(build.Samples, s => Assert.True(s.Values.ContainsKey(Metric.Debt)));
            Assert.Equal(0.0, build.Samples[0].Values[Metric.Debt]);
        }

        [Theory]
        [InlineData(double.NaN, 0)]
        [InlineData(double.NegativeInfinity, 0)]
        [InlineData(-40, 0)]
        [InlineData(0, 0)]
        [InlineData(19.9, 0)]
        [InlineData(20, 1)]
        [InlineData(40, 2)]
        [InlineData(59.999, 3)]
        [InlineData(60, 3)]
        [InlineData(80, 4)]
        [InlineData(100, 5)]
        [InlineData(140, 5)]
        [InlineData(double.PositiveInfinity, 5)]
        public void Stars_are_the_stored_value_divided_by_20_clamped_to_0_to_5(double raw, int expected)
        {
            var stats = new FakeStats().Set(HistoryBuilder.StarsIndex, 0f, (float)raw);
            HistoryBuild build = Build(stats, 2, 2);
            Assert.Equal(expected, build.Samples[0].Values[Metric.Stars]);
        }

        [Fact]
        public void Raw_20_gives_1_star_and_population_2000()
        {
            // totalMonths 2, n 2: entry 0 is month 1. Its star is at entry 1 (stored value 20 = 1 star).
            var stats = new FakeStats().Set(HistoryBuilder.StarsIndex, 0f, 20f);
            HistoryBuild build = Build(stats, 2, 2);

            Assert.Single(build.Samples);
            CitySample s = build.Samples[0];
            Assert.Equal(1.0, s.Values[Metric.Stars]);
            Assert.Equal(2000, s.Population);
            Assert.Equal(2000.0, s.Values[Metric.Population]);
        }

        [Fact]
        public void Exceptions_from_get_propagate()
        {
            Func<int, int, float> get = (variable, i) =>
            {
                if (variable == HistoryBuilder.HealthIndex) throw new InvalidOperationException("broken read");
                return 0f;
            };
            Assert.Throws<InvalidOperationException>(() => HistoryBuilder.Build(get, 5, 3, false, null));
        }

        [Fact]
        public void A_star_array_that_is_too_short_throws()
        {
            // Entry 0 of month 1 reads index 17 at entry 1, which the array does not have.
            var stats = new FakeStats().Set(HistoryBuilder.StarsIndex, 40f);
            Assert.Throws<IndexOutOfRangeException>(() => Build(stats, 2, 2));
        }

        [Fact]
        public void First_and_last_month_are_reported()
        {
            HistoryBuild build = Build(new FakeStats(), 10, 4);
            Assert.Equal(7, build.FirstMonth);
            Assert.Equal(9, build.LastMonth);
        }
    }
}
