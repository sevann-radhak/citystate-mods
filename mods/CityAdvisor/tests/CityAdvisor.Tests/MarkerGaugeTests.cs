using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.0.0: the map markers. The arc of a building, the width of its label and the cut of a long name.</summary>
    public class MarkerGaugeTests
    {
        private static BuildingReport Report(BuildingSnapshot snapshot, float usage)
        {
            return new BuildingReport(snapshot, 1, new Diagnosis(Severity.Ok, default(ProblemId)), usage);
        }

        private static BuildingSnapshot Depot(int inUse, int size)
        {
            return new BuildingSnapshot
            {
                Category = Category.Transport,
                IsBuilt = true,
                IsOpen = true,
                IsFleet = true,
                FleetInUse = inUse,
                FleetSize = size,
            };
        }

        [Fact]
        public void ADepotShowsItsBusesInUseOutOfItsBuses()
        {
            Assert.Equal(3f / 7f, MarkerGauge.ShareOf(Report(Depot(3, 7), 0.9f)), 5);
        }

        [Fact]
        public void ADepotWithNoBusesHasNoArc()
        {
            Assert.Equal(0f, MarkerGauge.ShareOf(Report(Depot(0, 0), 0f)));
        }

        [Fact]
        public void ADepotWithAllItsBusesOutIsFull()
        {
            Assert.Equal(1f, MarkerGauge.ShareOf(Report(Depot(7, 7), 1f)));
        }

        [Fact]
        public void AnotherBuildingShowsItsUsage()
        {
            var snapshot = TestData.Open(Category.Education, 50f, 100f);
            Assert.Equal(0.5f, MarkerGauge.ShareOf(Report(snapshot, 0.5f)), 5);
        }

        [Theory]
        [InlineData(1.4f, 1f)]    // Over capacity is a full arc
        [InlineData(-0.2f, 0f)]
        [InlineData(float.NaN, 0f)]
        public void TheShareStaysBetweenZeroAndOne(float usage, float expected)
        {
            var snapshot = TestData.Open();
            Assert.Equal(expected, MarkerGauge.ShareOf(Report(snapshot, usage)));
        }

        [Fact]
        public void NoReportHasNoArc()
        {
            Assert.Equal(0f, MarkerGauge.ShareOf(null));
        }

        [Theory]
        [InlineData(0f, 160f)]          // Narrower than the minimum: the minimum
        [InlineData(100f, 160f)]        // 148 is still under the minimum
        [InlineData(400f, 448f)]        // Text plus 48
        [InlineData(600f, 540f)]        // Wider than the maximum: the maximum
        [InlineData(float.NaN, 160f)]
        public void TheLabelIsItsTextPlusThePadding(float textWidth, float expected)
        {
            Assert.Equal(expected, MarkerGauge.LabelWidth(textWidth));
        }

        // A fake font: every character is 10 wide.
        private static float Ten(string text) => text.Length * 10f;

        [Fact]
        public void AShortNameIsNotCut()
        {
            Assert.Equal("Hospital #3", MarkerGauge.FitName("Hospital #3", Ten, 492f));
        }

        [Fact]
        public void ALongNameIsCutWithAnEllipsisAndFits()
        {
            string fitted = MarkerGauge.FitName("Universidad Politecnica de la Costa", Ten, 200f);

            Assert.EndsWith("\u2026", fitted);
            Assert.True(Ten(fitted) <= 200f);
            Assert.StartsWith("Universidad", fitted);
        }

        [Fact]
        public void TheLongestCutThatFitsIsKept()
        {
            // At 10 per character, 200 holds 20 characters: 19 of name and the ellipsis. One more letter would not fit.
            string fitted = MarkerGauge.FitName("Universidad Politecnica de la Costa", Ten, 200f);

            Assert.Equal("Universidad Politec\u2026", fitted);
        }

        [Fact]
        public void AnEmptyNameStaysEmpty()
        {
            Assert.Equal(string.Empty, MarkerGauge.FitName(string.Empty, Ten, 100f));
        }
    }
}
