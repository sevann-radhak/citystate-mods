using System.Collections.Generic;
using CityAdvisor.src.Core.Layout;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.7.0 A4 step 2 and A6: the map is under the alerts and the windows; the home card does not cover the panel.</summary>
    public class V170LayoutTests
    {
        [Fact]
        public void TheMapGoesUnderTheWindowsInTheSameLayer()
        {
            // The game's values read in part 3: alerts order 1, windows order 1, both in Default (layer 0).
            Assert.Equal((0, 0), LayerOrder.MapOf(0, 1, 0, 1));
        }

        [Fact]
        public void TheMapKeepsTheAlertsOrderWhenItIsLower()
        {
            Assert.Equal((0, -2), LayerOrder.MapOf(0, -2, 0, 5));
        }

        [Fact]
        public void TheMapTakesTheWindowsLayerWhenTheAlertsAreInAnother()
        {
            Assert.Equal((3, 4), LayerOrder.MapOf(1, 9, 3, 5));
        }

        [Fact]
        public void ACardTakesTheFirstSpotThatDoesNotCoverThePanel()
        {
            var spots = new List<Box> { new Box(0f, 0f, 10f, 10f), new Box(20f, 0f, 30f, 10f) };
            var panel = new Box(5f, 0f, 15f, 10f);
            Assert.Equal(1, CardSlot.Choose(spots, panel));
        }

        [Fact]
        public void WithNoPanelTheFirstSpotIsKept()
        {
            var spots = new List<Box> { new Box(0f, 0f, 10f, 10f), new Box(20f, 0f, 30f, 10f) };
            Assert.Equal(0, CardSlot.Choose(spots, null));
        }

        [Fact]
        public void WhenEverySpotCoversThePanelTheOneWithLeastOverlapIsKept()
        {
            var spots = new List<Box> { new Box(0f, 0f, 10f, 10f), new Box(20f, 0f, 30f, 10f) };
            var panel = new Box(8f, 0f, 22f, 10f);   // covers 2 x 10 of the first, 2 x 10 of the second: tie keeps the first
            Assert.Equal(0, CardSlot.Choose(spots, panel));

            var panelMostlyFirst = new Box(-5f, 0f, 9f, 10f);   // 14 x 10 on the first, 0 on the second: the second is free
            Assert.Equal(1, CardSlot.Choose(spots, panelMostlyFirst));

            var panelTwoPart = new Box(-5f, 0f, 32f, 10f);   // covers both: 10 x 10 and 10 x 10, tie keeps the first
            Assert.Equal(0, CardSlot.Choose(spots, panelTwoPart));
        }

        [Fact]
        public void A1280x720ScreenKeepsTheCardInside()
        {
            // S6: the card is 720 wide (half 360) and 300 high; the screen is 1280 x 720 around the centre; margin 20.
            var screen = new Box(-640f, -360f, 640f, 360f);
            (float x, float y) = CardSlot.FitInside(600f, 100f, 360f, 300f, screen, 20f);
            Assert.Equal(260f, x);   // 640 - 360 - 20
            Assert.Equal(100f, y);
        }

        [Fact]
        public void APanelMovedRightSendsTheCardToTheLeft()
        {
            // S6: the right spot (fitted to x 260) and the left spot (fitted to x -260) on a 1280 x 720 screen.
            var screen = new Box(-640f, -360f, 640f, 360f);
            (float rx, float ry) = CardSlot.FitInside(600f, 100f, 360f, 300f, screen, 20f);
            (float lx, float ly) = CardSlot.FitInside(-600f, 100f, 360f, 300f, screen, 20f);
            var spots = new List<Box>
            {
                new Box(rx - 360f, ry - 300f, rx + 360f, ry),
                new Box(lx - 360f, ly - 300f, lx + 360f, ly),
            };
            var panelOnTheRight = new Box(200f, -360f, 640f, 360f);
            Assert.Equal(1, CardSlot.Choose(spots, panelOnTheRight));
        }

        [Fact]
        public void NoSpotGivesNoChoice()
        {
            Assert.Equal(-1, CardSlot.Choose(new List<Box>(), null));
        }
    }
}
