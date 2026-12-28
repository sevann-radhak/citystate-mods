using CityAdvisor.src.Core.Yearly;
using Xunit;

namespace CityAdvisor.Tests
{
    public class PaperPlaceTests
    {
        [Theory]
        [InlineData(3840f, 2380f, 3780f, 1190f)]   // The panel at its place: the middle of the free side
        [InlineData(3072f, 1612f, 3012f, 806f)]    // UI scale 125 %
        [InlineData(2560f, 1100f, 2500f, 724f)]    // UI scale 150 %: no room, so at the edge
        [InlineData(3840f, 60f, 1460f, 2650f)]     // The player moved the panel to the left
        [InlineData(5120f, 3660f, 5060f, 2560f)]   // Wide screen: they do not touch
        public void The_paper_goes_beside_the_panel(float screen, float left, float right, float centre) =>
            Assert.Equal(centre, PaperPlace.CentreX(screen, 1400f, left, right), 1);

        [Fact]
        public void With_no_panel_the_paper_is_in_the_middle() => Assert.Equal(1920f, PaperPlace.CentreX(3840f, 1400f, null, null), 1);
    }
}
