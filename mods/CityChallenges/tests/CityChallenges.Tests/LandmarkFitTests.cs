using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>Where a model fits on the usable tiles of a real building: an L of building tiles, and parking in a corner.</summary>
    public class LandmarkFitTests
    {
        private static bool[,] Grid(int sizeX, int sizeZ)
        {
            var grid = new bool[sizeX, sizeZ];
            for (int x = 0; x < sizeX; x++)
            {
                for (int z = 0; z < sizeZ; z++) grid[x, z] = true;
            }
            return grid;
        }

        private static void AssertRectUsable(bool[,] grid, LandmarkSpot spot)
        {
            for (int x = spot.X; x < spot.X + spot.Width; x++)
            {
                for (int z = spot.Z; z < spot.Z + spot.Depth; z++) Assert.True(grid[x, z], "tile " + x + "," + z + " is not usable");
            }
        }

        [Fact]
        public void An_L_of_building_tiles_fits_its_largest_full_rectangle()
        {
            // 6 x 6 tiles; the top-right 3 x 3 block is not usable: an L remains.
            bool[,] grid = Grid(6, 6);
            for (int x = 3; x < 6; x++)
            {
                for (int z = 0; z < 3; z++) grid[x, z] = false;
            }
            LandmarkSpot spot = LandmarkRules.Fit(grid, 18, 18);
            Assert.True(spot.Scale > 0f);
            AssertRectUsable(grid, spot);
        }

        [Fact]
        public void Parking_in_the_corner_is_never_used()
        {
            // Parking is not usable: the two tiles at the corner (0,0) and (0,1) are cut out.
            bool[,] grid = Grid(6, 6);
            grid[0, 0] = false;
            grid[0, 1] = false;
            LandmarkSpot spot = LandmarkRules.Fit(grid, 24, 24);
            Assert.True(spot.Scale > 0f);
            AssertRectUsable(grid, spot);
            Assert.False(spot.X == 0 && spot.Z <= 1 && spot.Z + spot.Depth > 0);
        }

        [Fact]
        public void After_a_load_a_smaller_scale_finds_a_spot_where_the_new_scale_finds_none()
        {
            // 4 x 4 tiles of 6 m: 24 m. The model is 36 m: at 0.75 it needs 5 tiles, at 0.60 it needs 4.
            bool[,] grid = Grid(4, 4);
            Assert.Equal(0f, LandmarkRules.Fit(grid, 36, 36, 0.75f).Scale);
            LandmarkSpot smaller = LandmarkRules.Fit(grid, 36, 36, 0.60f);
            Assert.True(smaller.Scale >= 0.60f && smaller.Scale < 0.75f);
            AssertRectUsable(grid, smaller);
        }
    }
}
