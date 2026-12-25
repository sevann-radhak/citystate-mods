using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    /// <summary>The files of the brick station and the garages of the mod must agree.</summary>
    public class StationArtTests
    {
        private static readonly string Folder = Path.Combine(PublishedFilesTests.ModFolder(), "Station", "brick");
        private static readonly Dictionary<string, object> Station = Read(Path.Combine(Folder, "station.json"));
        private static readonly Dictionary<string, object> Garage = (Dictionary<string, object>)Station["garage"];

        // Sides of a block in the order of PlainBlocks.
        private static readonly string[] Sides = { "+X", "+Z", "-Z", "-X" };
        private const string Shapes = "ULHIO";

        // The game turns the block, then the lot. In the space of the lot +X goes from the street to the back, so the street is at -X.
        private const string Street = "-X";

        private static Dictionary<string, object> Read(string file) => (Dictionary<string, object>)Json.Parse(File.ReadAllText(file));

        /// <summary>A quarter turn of Unity around Y: +Z goes to +X, +X to -Z.</summary>
        private static string Turn(string side, int quarters)
        {
            string[] circle = { "+Z", "+X", "-Z", "-X" };
            return circle[(Array.IndexOf(circle, side) + quarters) % 4];
        }

        public static IEnumerable<object[]> Blocks() =>
            from shape in Enumerable.Range(0, 5) from rotation in Enumerable.Range(0, 4) select new object[] { shape, rotation };

        [Theory]
        [MemberData(nameof(Blocks))]
        public void The_garage_of_the_files_looks_at_the_street(int shape, int rotation)
        {
            var lot = new BayTile[1, 1];
            lot[0, 0] = new BayTile(TileUse.Building, shape, rotation);
            List<Bay> bays = BayPlan.Make(lot, BayPlan.NoRamp);

            var sides = (Dictionary<string, object>)Garage["side"];
            // Every row whose garage would be at the street with this rotation.
            int[] rows = new[] { BlockSlots.Garage, BlockSlots.SideGarage }
                .Where(row => sides.TryGetValue("s" + row + "_" + Shapes[shape], out object side) && Turn((string)side, rotation) == Street).ToArray();

            // H is the same after half a turn, and the game gives it only the rotations 0 and 1.
            Assert.Equal(rows, bays.Select(bay => bay.Row));
        }

        [Fact]
        public void The_end_of_a_building_without_a_garage_version_has_none()
        {
            var lot = new BayTile[1, 1];
            lot[0, 0] = new BayTile(TileUse.Building, BlockSlots.U, 1);
            Assert.Empty(BayPlan.Make(lot, BayPlan.NoRamp));
        }

        [Fact]
        public void Plain_blocks_have_the_walls_and_garages_of_the_files()
        {
            var open = (Dictionary<string, object>)Station["openSides"];
            for (int shape = 0; shape < 5; shape++)
            {
                Assert.Equal(((List<object>)open[Shapes.Substring(shape, 1)]).Cast<string>().OrderBy(s => s, StringComparer.Ordinal),
                    Enumerable.Range(0, 4).Where(side => PlainBlocks.HasWall(shape, side)).Select(side => Sides[side]).OrderBy(s => s, StringComparer.Ordinal));
            }
            foreach (KeyValuePair<string, object> entry in (Dictionary<string, object>)Garage["side"])
            {
                int row = entry.Key[1] - '0', shape = Shapes.IndexOf(entry.Key[3]);
                Assert.True(BlockSlots.IsNeeded(row, shape), entry.Key);
                Assert.Equal((string)entry.Value, Sides[PlainBlocks.GarageSide(row, shape)]);
            }
        }

        [Fact]
        public void Every_block_of_the_files_is_good()
        {
            for (int row = 0; row < BlockSlots.Rows; row++)
            {
                for (int shape = 0; shape < BlockSlots.Shapes; shape++)
                {
                    if (!BlockSlots.IsNeeded(row, shape)) continue;
                    Assert.Null(BlockCheck.ErrorOf(Mesh(BlockSlots.Name(row, shape, false))));
                    Assert.Null(BlockCheck.ErrorOf(Mesh(BlockSlots.Name(row, shape, true))));
                }
            }
        }

        /// <summary>The meshes themselves: from the street a line through the garage meets nothing for 5 m.</summary>
        [Fact]
        public void The_meshes_are_open_at_the_side_of_the_garage()
        {
            foreach (KeyValuePair<string, object> entry in (Dictionary<string, object>)Garage["side"])
            {
                foreach (string side in Sides)
                {
                    double free = FreeWay(Mesh(entry.Key), side);
                    if (side == (string)entry.Value) Assert.InRange(free, 5.0, 6.0);
                    else if (IsWall(entry.Key, side)) Assert.InRange(free, 0.0, 1.0);
                }
            }
        }

        [Theory]
        [InlineData("engine")]
        [InlineData("ladder")]
        public void A_parked_truck_fits_in_the_garage(string vehicle)
        {
            Dictionary<string, object> truck = Read(Path.Combine(PublishedFilesTests.ModFolder(), "Vehicles", vehicle, "vehicle.json"));
            double length = (double)truck["maxZ"] - (double)truck["minZ"];
            Assert.True(length - BayPlan.NoseOutside <= (double)Garage["freeDepth"], "length " + length);

            float[] body = ObjReader.Read(File.ReadAllText(Path.Combine(PublishedFilesTests.ModFolder(), "Vehicles", vehicle, "body.txt"))).Positions;
            Assert.True(Enumerable.Range(0, body.Length / 3).Max(i => body[3 * i + 1]) < (double)Garage["freeHeight"]);
            Assert.True(Enumerable.Range(0, body.Length / 3).Max(i => Math.Abs(body[3 * i])) < (double)Garage["width"] / 2);
        }

        private static ObjMesh Mesh(string name) => ObjReader.Read(File.ReadAllText(Path.Combine(Folder, name + ".txt")));

        private static bool IsWall(string name, string side) =>
            ((List<object>)((Dictionary<string, object>)Station["openSides"])[name.Substring(3, 1)]).Contains(side);

        // Metres from the edge of the block inward to the first triangle that shows its front, 2 m high and a little beside the middle.
        private static double FreeWay(ObjMesh mesh, string side)
        {
            int axis = side[1] == 'X' ? 0 : 2, other = 2 - axis;
            double sign = side[0] == '+' ? 1 : -1, across = 0.13, high = 2.03, nearest = 99;
            for (int t = 0; t < mesh.Triangles.Length; t += 3)
            {
                double P(int corner, int a) => mesh.Positions[3 * mesh.Triangles[t + corner] + a];
                if (mesh.Normals[3 * mesh.Triangles[t] + axis] * sign < 0.1) continue;
                double x0 = P(0, other), y0 = P(0, 1), x1 = P(1, other) - x0, y1 = P(1, 1) - y0, x2 = P(2, other) - x0, y2 = P(2, 1) - y0;
                double area = x1 * y2 - x2 * y1;
                if (Math.Abs(area) < 1e-9) continue;
                double u = ((across - x0) * y2 - x2 * (high - y0)) / area, v = (x1 * (high - y0) - (across - x0) * y1) / area;
                if (u < 0 || v < 0 || u + v > 1) continue;
                double at = P(0, axis) + u * (P(1, axis) - P(0, axis)) + v * (P(2, axis) - P(0, axis));
                nearest = Math.Min(nearest, 3.0 - at * sign);
            }
            return nearest;
        }
    }
}
