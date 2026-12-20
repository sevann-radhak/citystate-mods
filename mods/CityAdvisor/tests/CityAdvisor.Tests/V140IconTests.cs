using CityAdvisor.src.Core.Analysis;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.4.0 I1: the floating icon keeps its place when the resolution changes.</summary>
    public class V140IconTests
    {
        private const float Size = 112f;
        private const float Margin = 12f;

        [Theory]
        [InlineData(1920f, 1080f)]
        [InlineData(2560f, 1080f)]   // ultrawide
        [InlineData(1728f, 1080f)]   // 16:10
        [InlineData(1920f, 1440f)]   // 4:3 with the canvas matched on width
        public void TheDefaultPlaceTouchesTheRightEdgeAtTheSameHeightAsBefore(float w, float h)
        {
            (float x, float y) = IconAnchor.Default(h).Place(w, h, Size, Margin);
            Assert.Equal(w - (Size / 2f) - Margin, x, 3);
            Assert.Equal(h * 0.45f, y, 3);
        }

        [Fact]
        public void AMovedIconKeepsItsDistanceToTheNearestCorner()
        {
            // Dropped 200 units from the right and 150 from the top of a 1920 x 1080 area.
            IconAnchor a = IconAnchor.From(1720f, 930f, 1920f, 1080f);
            Assert.True(a.Right);
            Assert.True(a.Top);
            (float x, float y) = a.Place(2560f, 1440f, Size, Margin);
            Assert.Equal(2360f, x, 3);
            Assert.Equal(1290f, y, 3);
        }

        [Fact]
        public void APlaceSavedBefore140IsConvertedForTheCurrentArea()
        {
            // 1.3.x saved fractions of the area: 10 % from the left, 80 % up, on a 1920 x 1080 area.
            IconAnchor a = IconAnchor.FromFractions(0.1f, 0.8f, 1920f, 1080f);
            Assert.False(a.Right);
            Assert.True(a.Top);
            Assert.Equal(192f, a.Dx, 3);
            Assert.Equal(216f, a.Dy, 3);
        }

        [Theory]
        [InlineData(800f, 400f)]
        [InlineData(100f, 100f)]
        public void TheIconStaysInsideASmallArea(float w, float h)
        {
            IconAnchor a = new(right: false, top: true, dx: 5000f, dy: 5000f);
            (float x, float y) = a.Place(w, h, Size, Margin);
            Assert.InRange(x, Size / 2f, System.Math.Max(Size / 2f, w - (Size / 2f)));
            Assert.InRange(y, Size / 2f, System.Math.Max(Size / 2f, h - (Size / 2f)));
        }
    }
}
