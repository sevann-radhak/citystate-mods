using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.History;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.1.0: the 12-month charts. The month of each sample, the 13 points and the scale.</summary>
    public class V210ChartTests
    {
        private static CitySample Sample(int population, int? month = null) => new(population, 0, 0, 0, 0) { Month = month };

        private static List<CitySample> Run(int count, int firstMonth) =>
            Enumerable.Range(0, count).Select(i => Sample(1000 + i, firstMonth + i)).ToList();

        [Fact]
        public void ThirteenMonthsInARowFillAllThirteenPoints()
        {
            double?[] series = CityCharts.Series(Run(13, 0), null, s => s.Population);
            Assert.Equal(13, series.Length);
            Assert.All(series, v => Assert.NotNull(v));
            Assert.Equal(1000.0, series[0]);
            Assert.Equal(1012.0, series[12]);
        }

        [Fact]
        public void ThreeSamplesLeaveTheOldMonthsEmpty()
        {
            double?[] series = CityCharts.Series(Run(3, 10), null, s => s.Population);
            Assert.Null(series[0]);
            Assert.Equal(1000.0, series[10]);
            Assert.Equal(1002.0, series[12]);
            Assert.Equal(3, series.Count(v => v.HasValue));
        }

        [Fact]
        public void ASkippedMonthLeavesANull()
        {
            var samples = new List<CitySample> { Sample(1, 0), Sample(2, 1), Sample(3, 3) };
            double?[] series = CityCharts.Series(samples, null, s => s.Population);
            // Months 0..3 end at point 12: month 2 has no sample
            Assert.Equal(1.0, series[9]);
            Assert.Equal(2.0, series[10]);
            Assert.Null(series[11]);
            Assert.Equal(3.0, series[12]);
        }

        [Fact]
        public void OldSamplesWithoutAMonthGetOneFromTheNextOne()
        {
            var samples = new List<CitySample> { Sample(1), Sample(2), Sample(3, 5) };
            double?[] series = CityCharts.Series(samples, null, s => s.Population);
            Assert.Equal(1.0, series[10]);   // month 3
            Assert.Equal(2.0, series[11]);   // month 4
            Assert.Equal(3.0, series[12]);   // month 5
        }

        [Fact]
        public void TheLastSampleWithoutAMonthUsesTheLastMonth()
        {
            var samples = new List<CitySample> { Sample(1, 7), Sample(2) };
            double?[] series = CityCharts.Series(samples, 9, s => s.Population);
            Assert.Equal(1.0, series[10]);   // month 7 = 9 - 2
            Assert.Equal(2.0, series[12]);   // month 9
        }

        [Fact]
        public void MoreThanThirteenSamplesKeepTheNewest()
        {
            double?[] series = CityCharts.Series(Run(20, 0), null, s => s.Population);
            Assert.Equal(1007.0, series[0]);   // month 7
            Assert.Equal(1019.0, series[12]);
        }

        [Fact]
        public void EmptySamplesGiveNoPoints()
        {
            Assert.All(CityCharts.Series(new List<CitySample>(), null, s => s.Population), v => Assert.Null(v));
        }

        [Fact]
        public void TheRangeAddsAnEightPercentMargin()
        {
            var (min, max) = CityCharts.Range(new double?[] { 100.0, null, 200.0 });
            Assert.Equal(92.0, min, 6);
            Assert.Equal(208.0, max, 6);
        }

        [Fact]
        public void EqualValuesOpenByOneOnEachSide()
        {
            var (min, max) = CityCharts.Range(new double?[] { 50.0, 50.0 });
            Assert.Equal(48.84, min, 6);
            Assert.Equal(51.16, max, 6);
        }

        [Fact]
        public void NegativeValuesAreInTheRange()
        {
            var (min, max) = CityCharts.Range(new double?[] { -300.0, 100.0 }, new double?[] { 0.0 });
            Assert.True(min < -300.0);
            Assert.True(max > 100.0);
        }

        [Fact]
        public void TheLabelsAreRealValuesNotTheMargin()
        {
            var residents = new double?[] { 0.0, null, 1000.0 };
            Assert.True(CityCharts.Range(residents).Min < 0.0);
            Assert.Equal((0.0, 1000.0), CityCharts.Extremes(residents));
            Assert.Null(CityCharts.Extremes(new double?[] { null }));
        }

        [Fact]
        public void NoValuesGiveZeroToOne()
        {
            Assert.Equal((0.0, 1.0), CityCharts.Range(new double?[] { null, null }));
        }

        [Fact]
        public void TheMonthSurvivesAFileRoundTrip()
        {
            var file = new HistoryFile { lastMonth = 9 };
            file.city.Add(new CityHistorySample { population = 10, tax = 1, costs = 1, flow = 1, balance = 1, month = 9 });
            file.city.Add(new CityHistorySample { population = 11, tax = 1, costs = 1, flow = 1, balance = 1 });

            HistoryFile loaded = HistoryJson.Read(HistoryJson.Write(file));
            Assert.Equal(9, loaded.city[0].month);
            Assert.Null(loaded.city[1].month);
        }

        [Fact]
        public void AFileFromBeforeTheMonthStillLoads()
        {
            const string old = "{\"version\":5,\"lastMonth\":4,\"city\":[{\"population\":10,\"tax\":1,\"costs\":1,\"flow\":1,\"balance\":1}]}";
            HistoryFile loaded = HistoryJson.Read(old);
            Assert.Single(loaded.city);
            Assert.Null(loaded.city[0].month);
        }
    }
}
