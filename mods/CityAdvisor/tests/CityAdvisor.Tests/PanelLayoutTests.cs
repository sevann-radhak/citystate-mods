using CityAdvisor.src.Core.Analysis;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.0.0: the places of the parts of the panel (summary, gauges, service line, chips, list, detail, footer).</summary>
    public class PanelLayoutTests
    {
        private static float Content(float window) => PanelLayout.ContentHeight(window);

        [Fact]
        public void TheZonesOfATallWindow()
        {
            PanelZones z = PanelLayout.Zones(Content(PanelLayout.MaxWindowHeight), true, true);
            Assert.False(z.Compact);
            Assert.Equal(286f, z.GaugeStep);
            Assert.Equal(274f, z.CellHeight);
            Assert.Equal(148f, z.GaugeSize);
            Assert.Equal(620f, z.GaugesEnd);
            Assert.Equal(636f, z.FilterTop);
            Assert.Equal(700f, z.ChipTop);
            Assert.Equal(764f, z.ListTop);
        }

        [Fact]
        public void TheZonesOfALowWindow()
        {
            PanelZones z = PanelLayout.Zones(Content(PanelLayout.MinWindowHeight), true, true);
            Assert.True(z.Compact);
            Assert.Equal(216f, z.GaugeStep);
            Assert.Equal(204f, z.CellHeight);
            Assert.Equal(104f, z.GaugeSize);
            Assert.Equal(480f, z.GaugesEnd);
            Assert.Equal(496f, z.FilterTop);
            Assert.Equal(560f, z.ChipTop);
            Assert.Equal(624f, z.ListTop);
        }

        [Theory]
        [InlineData(1399.9f, true)]
        [InlineData(1400f, false)]
        public void CompactStartsBelow1400(float content, bool compact)
        {
            Assert.Equal(compact, PanelLayout.Zones(content, false, false).Compact);
        }

        [Fact]
        public void TheListTakesTheSpaceOfThePartsThatAreNotShown()
        {
            Assert.Equal(632f, PanelLayout.Zones(1732f, false, false).ListTop);   // All the services
            Assert.Equal(632f, PanelLayout.Zones(1732f, false, true).ListTop);    // No chips without a chosen service
            Assert.Equal(700f, PanelLayout.Zones(1732f, true, false).ListTop);
        }

        [Fact]
        public void TheListKeepsItsMinimumWithChipsAndTheDetailOpenInEveryWindow()
        {
            for (float canvas = 600f; canvas <= 2400f; canvas += 1f)
            {
                float content = Content(PanelLayout.WindowHeight(canvas));
                float top = PanelLayout.Zones(content, true, true).ListTop;
                float bottom = PanelLayout.ListBottom(content, PanelLayout.DetailHeight);
                Assert.True(bottom - top >= PanelLayout.MinListHeight, canvas + ": " + (bottom - top));
            }
        }

        [Fact]
        public void ThePartsDoNotOverlap()
        {
            foreach (float content in new[] { Content(PanelLayout.MinWindowHeight), 1399f, 1400f, Content(PanelLayout.MaxWindowHeight) })
            {
                PanelZones z = PanelLayout.Zones(content, true, true);
                Assert.True(PanelLayout.SummaryHeight <= PanelLayout.GaugesTop);
                Assert.True(z.CellHeight <= z.GaugeStep);
                Assert.True(z.GaugesEnd < z.FilterTop);
                Assert.True(z.FilterTop + PanelLayout.BarHeight <= z.ChipTop);
                Assert.True(z.ChipTop + PanelLayout.BarHeight <= z.ListTop);
                float detail = PanelLayout.DetailTop(content, PanelLayout.DetailHeight);
                Assert.True(PanelLayout.ListBottom(content, PanelLayout.DetailHeight) < detail);
                Assert.True(detail + PanelLayout.DetailHeight < PanelLayout.FooterTop(content));
                Assert.Equal(content, PanelLayout.FooterTop(content) + PanelLayout.FooterHeight);
                Assert.True(PanelLayout.ListBottom(content, 0f) < PanelLayout.FooterTop(content));   // No detail: the list goes down to the footer
            }
        }
    }
}
