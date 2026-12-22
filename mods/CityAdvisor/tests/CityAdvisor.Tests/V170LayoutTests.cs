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
        public void NoSpotGivesNoChoice()
        {
            Assert.Equal(-1, CardSlot.Choose(new List<Box>(), null));
        }
    }
}
