using System;
using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class BlockTests
    {
        public static IEnumerable<object[]> AllBlocks() =>
            from row in Enumerable.Range(0, BlockSlots.Rows)
            from shape in Enumerable.Range(0, BlockSlots.Shapes)
            where BlockSlots.IsNeeded(row, shape)
            from far in new[] { false, true }
            select new object[] { row, shape, far };

        [Fact]
        public void A_building_needs_26_blocks()
        {
            Assert.Equal(26 * 2, AllBlocks().Count());
        }

        [Fact]
        public void Each_place_without_a_block_takes_one_that_exists()
        {
            for (int row = 0; row < BlockSlots.Rows; row++)
            {
                for (int shape = 0; shape < BlockSlots.Shapes; shape++)
                {
                    Assert.True(BlockSlots.IsNeeded(BlockSlots.RowFor(row, shape), shape));
                }
            }
        }

        [Fact]
        public void Names_are_those_of_the_game()
        {
            Assert.Equal("s0_U", BlockSlots.Name(0, BlockSlots.U, false));
            Assert.Equal("s3_O_LOD1", BlockSlots.Name(3, BlockSlots.O, true));
        }

        [Theory]
        [MemberData(nameof(AllBlocks))]
        public void Every_plain_block_is_good(int row, int shape, bool far)
        {
            Assert.Null(BlockCheck.ErrorOf(PlainBlocks.Mesh(row, shape, far)));
        }

        [Theory]
        [MemberData(nameof(AllBlocks))]
        public void Texture_places_are_inside_the_picture(int row, int shape, bool far)
        {
            Assert.All(PlainBlocks.Mesh(row, shape, far).TexCoords, value => Assert.InRange(value, 0f, 1f));
        }

        [Fact]
        public void The_garage_is_open_at_its_side_and_deep_inside()
        {
            // Rays through the middle of the garage: nothing before 5.6 m.
            Assert.Equal(5.6, FirstWall(PlainBlocks.Mesh(BlockSlots.Garage, BlockSlots.I, false), 1, 0), 3);
            Assert.Equal(5.6, FirstWall(PlainBlocks.Mesh(BlockSlots.Garage, BlockSlots.H, false), -1, 0), 3);
            Assert.Equal(5.6, FirstWall(PlainBlocks.Mesh(BlockSlots.SideGarage, BlockSlots.L, false), 0, 1), 3);
            Assert.Equal(0.0, FirstWall(PlainBlocks.Mesh(BlockSlots.Ground, BlockSlots.I, false), 1, 0), 3);
        }

        [Fact]
        public void The_picture_has_letters_and_no_empty_cell_for_a_block()
        {
            byte[] picture = PlainBlocks.Picture();
            Assert.Equal(PlainBlocks.PictureSize * PlainBlocks.PictureSize * 4, picture.Length);
            for (int row = 0; row < BlockSlots.Rows; row++)
            {
                for (int shape = 0; shape < BlockSlots.Shapes; shape++) Assert.True(WhiteIn(picture, row, shape) > 100);
                Assert.True(WhiteIn(picture, 6, row) > 100);
            }
        }

        // ---------- the check of a block ----------

        [Fact]
        public void A_wrong_block_is_found()
        {
            Assert.Null(BlockCheck.ErrorOf(Triangle(3f, 1f, false)));
            Assert.Null(BlockCheck.ErrorOf(Triangle(3.28f, 1f, false))); // a cornice
            Assert.Contains("no triangles", BlockCheck.ErrorOf(new ObjMesh(new float[0], new float[0], new float[0], new int[0])));
            Assert.Contains("wider", BlockCheck.ErrorOf(Triangle(3.4f, 1f, false)));
            Assert.Contains("normal", BlockCheck.ErrorOf(Triangle(3f, 0f, false)));
            Assert.Contains("back", BlockCheck.ErrorOf(Triangle(3f, 1f, true)));
        }

        // A triangle that looks up.
        private static ObjMesh Triangle(float size, float normal, bool turned) => new ObjMesh(
            new[] { 0f, 0f, 0f, 0f, 0f, size, size, 0f, 0f }, new float[6],
            new[] { 0f, normal, 0f, 0f, normal, 0f, 0f, normal, 0f }, turned ? new[] { 0, 2, 1 } : new[] { 0, 1, 2 });

        // Metres from the edge of the block to the first wall that looks to this side and covers the middle of the garage (y = 2).
        private static double FirstWall(ObjMesh mesh, int x, int z)
        {
            double first = double.MaxValue;
            for (int i = 0; i < mesh.Positions.Length; i += 12) // rectangles
            {
                if (Math.Abs(mesh.Normals[i] - x) > 0.01 || Math.Abs(mesh.Normals[i + 2] - z) > 0.01) continue;
                double[] along = new double[4], high = new double[4];
                for (int corner = 0; corner < 4; corner++)
                {
                    along[corner] = mesh.Positions[i + 3 * corner] * z + mesh.Positions[i + 3 * corner + 2] * x;
                    high[corner] = mesh.Positions[i + 3 * corner + 1];
                }
                if (along.Min() > 0 || along.Max() < 0 || high.Min() > 2 || high.Max() < 2) continue;
                first = Math.Min(first, 3.0 - (mesh.Positions[i] * x + mesh.Positions[i + 2] * z));
            }
            return first;
        }

        private static int WhiteIn(byte[] picture, int line, int column)
        {
            const int cell = PlainBlocks.PictureSize / 8;
            int white = 0;
            for (int y = 0; y < cell; y++)
            {
                for (int x = 0; x < cell; x++)
                {
                    int at = 4 * ((line * cell + y) * PlainBlocks.PictureSize + column * cell + x);
                    if (picture[at] == 255 && picture[at + 1] == 255 && picture[at + 2] == 255) white++;
                }
            }
            return white;
        }
    }
}
