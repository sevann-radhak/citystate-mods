using System.Collections.Generic;
using System.Linq;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The 4 m cells of the world that a monument's footprint clears: the cells of the game's grid, turned with the slab.</summary>
    public class TreeCellsTests
    {
        // A world half size with the same grid as the game's: centres at n * 4 - half + 2.
        private const double HalfWorld = 1024;

        // The obelisk's footprint: a 12 m square, with the 1 m margin. Its cells are at -6, -2, 2 and 6 on each axis.
        private static List<TreeCell> Square(double pivotX, double pivotZ, double turn)
        {
            return TreeCells.Inside(pivotX, pivotZ, turn, -6, 6, -6, 6, 1.0, HalfWorld);
        }

        private static HashSet<(double, double)> Offsets(List<TreeCell> cells, double pivotX, double pivotZ)
        {
            return new HashSet<(double, double)>(cells.Select(c => (c.X - pivotX, c.Z - pivotZ)));
        }

        [Fact]
        public void At_the_origin_with_no_turn_the_square_has_16_cells_at_the_grid_centres()
        {
            List<TreeCell> cells = Square(0, 0, 0);
            Assert.Equal(16, cells.Count);
            Assert.Equal(new HashSet<(double, double)>
            {
                (-6, -6), (-6, -2), (-6, 2), (-6, 6),
                (-2, -6), (-2, -2), (-2, 2), (-2, 6),
                (2, -6), (2, -2), (2, 2), (2, 6),
                (6, -6), (6, -2), (6, 2), (6, 6)
            }, Offsets(cells, 0, 0));
        }

        [Fact]
        public void A_quarter_turn_of_the_square_keeps_the_same_cells()
        {
            Assert.Equal(Offsets(Square(0, 0, 0), 0, 0), Offsets(Square(0, 0, 90), 0, 0));
            Assert.Equal(Offsets(Square(0, 0, 0), 0, 0), Offsets(Square(0, 0, -90), 0, 0));
        }

        [Fact]
        public void A_forty_five_degree_turn_keeps_the_inside_cells_and_drops_the_corners()
        {
            List<TreeCell> cells = Square(0, 0, 45);
            var offsets = Offsets(cells, 0, 0);

            // (2, 2) is 2.8 m from the centre along the slab's axis: inside. (6, 6) is 8.5 m along it: outside the 7 m reach.
            Assert.Contains((2.0, 2.0), offsets);
            Assert.DoesNotContain((6.0, 6.0), offsets);
            Assert.DoesNotContain((6.0, -6.0), offsets);
        }

        [Fact]
        public void A_monument_far_from_the_origin_gives_the_same_pattern_around_its_pivot()
        {
            var expected = new HashSet<(double, double)>
            {
                (-6, -6), (-6, -2), (-6, 2), (-6, 6),
                (-2, -6), (-2, -2), (-2, 2), (-2, 6),
                (2, -6), (2, -2), (2, 2), (2, 6),
                (6, -6), (6, -2), (6, 2), (6, 6)
            };
            Assert.Equal(expected, Offsets(Square(500, -300, 0), 500, -300));
            Assert.Equal(expected, Offsets(Square(500, -300, 90), 500, -300));
        }

        [Fact]
        public void A_zero_margin_gives_only_the_cells_inside_the_slab()
        {
            // The slab is 12 m: the cells at -6 and 6 are on its edge (inside), and no cell is outside it at 0 margin.
            List<TreeCell> cells = TreeCells.Inside(0, 0, 0, -6, 6, -6, 6, 0.0, HalfWorld);
            Assert.Equal(16, cells.Count);
        }

        [Fact]
        public void Nothing_is_cleared_for_a_slab_far_from_any_centre_with_a_zero_size()
        {
            // A point slab at (1, 1) lies between the centres: no centre is within 0.0 m of it.
            List<TreeCell> cells = TreeCells.Inside(1, 1, 0, 0, 0, 0, 0, 0.0, HalfWorld);
            Assert.Empty(cells);
        }
    }
}
