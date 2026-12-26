using System;
using CityAdvisor.src.Core.Drawing;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.0.0: the gauges. The arcs are drawn one time in a texture, one each 2 %.</summary>
    public class ShapesTests
    {
        [Theory]
        [InlineData(-1f, 0)]
        [InlineData(0f, 0)]
        [InlineData(float.NaN, 0)]
        [InlineData(0.001f, 1)]    // A small use is not drawn as none
        [InlineData(0.02f, 1)]
        [InlineData(0.5f, 25)]
        [InlineData(0.985f, 49)]
        [InlineData(0.999f, 49)]   // Almost full is not drawn as full
        [InlineData(1f, 50)]
        [InlineData(1.4f, 50)]
        public void TheCellOfAUse(float share, int step)
        {
            Assert.Equal(Shapes.FirstArcCell + step, Shapes.ArcCell(share));
        }

        [Fact]
        public void TheMarkerCellIsAfterTheLastArcAndInTheAtlas()
        {
            Assert.Equal(Shapes.FirstArcCell + Shapes.ArcSteps + 1, Shapes.MarkerCell);
            Assert.True(Shapes.MarkerCell < Shapes.Columns * Shapes.Columns);
        }

        [Theory]
        [InlineData(0.02)]
        [InlineData(0.5)]
        [InlineData(1.0)]
        public void TheArcIsSolidOnItsLineAndClearOutside(double share)
        {
            double sweep = Shapes.SweepDegrees * share;
            foreach (double turn in new[] { 0.0, sweep / 2.0, sweep })
            {
                (double x, double y) = Shapes.End(turn);
                Assert.Equal(1.0, Shapes.Arc(x, y, share), 6);
            }

            (double ox, double oy) = Shapes.End(sweep + 20.0);   // 20 degrees after the end: past the round end
            Assert.Equal(0.0, Shapes.Arc(ox, oy, share), 6);
            Assert.Equal(0.0, Shapes.Arc(0.0, 0.0, share), 6);
            Assert.Equal(0.0, Shapes.Arc(0.0, -Shapes.ArcRadius, share), 6);   // The open part at the bottom
        }

        [Fact]
        public void TheArcTurnsClockwiseFromTheBottomLeft()
        {
            (double x, double y) = Shapes.End(0.0);
            Assert.True(x < 0.0 && y < 0.0);
            (x, y) = Shapes.End(Shapes.SweepDegrees / 2.0);
            Assert.Equal(0.0, x, 6);
            Assert.True(y > 0.0);
        }

        [Fact]
        public void TheMarkerHasTheEmptyLineInItsDisc()
        {
            int left = (Shapes.MarkerCell % Shapes.Columns) * Shapes.Cell, bottom = (Shapes.MarkerCell / Shapes.Columns) * Shapes.Cell;
            int middle = Shapes.Cell / 2;
            Assert.Equal(1.0, Shapes.Atlas(left + middle, bottom + middle), 6);
            Assert.Equal(0.0, Shapes.MarkerTrackShare(left + middle, bottom + middle), 6);   // The centre has the colour of the disc

            int top = middle + (int)Shapes.ArcRadius;
            Assert.Equal(1.0, Shapes.Atlas(left + middle, bottom + top), 6);
            Assert.Equal(1.0, Shapes.MarkerTrackShare(left + middle, bottom + top), 6);      // The line has its own

            Assert.Equal(0.0, Shapes.Atlas(left, bottom), 6);
            Assert.True(Shapes.MarkerTrackShare(0, 0) < 0.0);   // The other cells are white
        }

        [Fact]
        public void NoShapeTouchesTheEdgeOfItsCell()
        {
            // A shape at the edge would show in the next cell when the picture is made smaller.
            for (int cell = 0; cell <= Shapes.MarkerCell; cell++)
            {
                int left = (cell % Shapes.Columns) * Shapes.Cell, bottom = (cell / Shapes.Columns) * Shapes.Cell, last = Shapes.Cell - 1;
                for (int i = 0; i < Shapes.Cell; i++)
                {
                    double edge = Math.Max(Math.Max(Shapes.Atlas(left + i, bottom), Shapes.Atlas(left + i, bottom + last)),
                        Math.Max(Shapes.Atlas(left, bottom + i), Shapes.Atlas(left + last, bottom + i)));
                    Assert.True(edge == 0.0, "cell " + cell);
                }
            }
        }

        [Fact]
        public void TheFriezeRepeatsWithoutACut()
        {
            // The last column goes on in the first one of the next tile.
            for (int y = 0; y < 26; y++)
            {
                Assert.Equal(Shapes.Frieze(0, y), Shapes.Frieze(56, y), 6);
            }
        }

        [Fact]
        public void ARoundedBoxIsSolidInsideAndClearInTheCorner()
        {
            Assert.Equal(1.0, Shapes.RoundedBox(0.0, 0.0, 36.0, 36.0, 32.0), 6);
            Assert.Equal(1.0, Shapes.RoundedBox(35.5, 0.0, 36.0, 36.0, 32.0), 6);
            Assert.Equal(0.0, Shapes.RoundedBox(35.5, 35.5, 36.0, 36.0, 32.0), 6);
        }
    }
}
