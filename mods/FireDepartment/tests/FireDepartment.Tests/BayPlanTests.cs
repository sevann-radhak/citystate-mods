using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class BayPlanTests
    {
        // The rule of the game: 1 = open to the back, 2 = to the right, 4 = to the street, 8 = to the left gives shape and rotation.
        private static readonly (int shape, int rotation)[] Shapes =
        {
            (4, 0), (3, 0), (3, 3), (1, 0), (3, 2), (2, 0), (1, 3), (0, 3), (3, 1), (1, 1), (2, 1), (0, 0), (1, 2), (0, 1), (0, 2), (5, 0),
        };

        /// <summary>
        /// A lot as a drawing, the street under the last line. B building, E entrance, w walk, . free, T tree, P prop, S car park, R ramp
        /// or aisle, space: no tile.
        /// </summary>
        private static BayTile[,] Lot(params string[] lines)
        {
            int width = lines[0].Length, depth = lines.Length;
            char At(int x, int z) => x < 0 || z < 0 || x >= width || z >= depth ? ' ' : lines[depth - 1 - z][x];
            bool Built(int x, int z) => At(x, z) == 'B' || At(x, z) == 'E';
            var lot = new BayTile[width, depth];
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    char c = At(x, z);
                    if (c == ' ') continue;
                    byte type = (byte)(Built(x, z) ? 0 : c == 'S' ? 1 : c == 'R' ? 2 : c == 'w' ? 3 : c == 'P' ? 4 : c == 'T' ? 5 : 6);
                    int open = (Built(x, z + 1) ? 0 : 1) + (Built(x + 1, z) ? 0 : 2) + (Built(x, z - 1) ? 0 : 4) + (Built(x - 1, z) ? 0 : 8);
                    (int shape, int rotation) = Built(x, z) ? Shapes[open] : (0, 0);
                    lot[x, z] = new BayTile(BayPlan.UseOf(type), shape, rotation, c == 'E');
                }
            }
            return lot;
        }

        private static string Plan(BayTile[,] lot, int ramp = BayPlan.NoRamp) =>
            string.Join(" ", BayPlan.Make(lot, ramp).Select(b => b.X + "," + b.Z + ":" + b.Row));

        [Fact]
        public void Straight_front_has_garages_beside_the_entrance()
        {
            // The right corner is the L with rotation 3: its garage is at its second wall.
            Assert.Equal("0,1:4 2,1:4 3,1:5", Plan(Lot("BBBB", "BEBB", "wwww")));
        }

        [Fact]
        public void Entrance_at_the_corner_gives_the_nearest_blocks_first()
        {
            Assert.Equal("1,1:4 2,1:4 3,1:5", Plan(Lot("BBBB", "EBBB", "wwww")));
            Assert.Equal("2,1:4 1,1:4 0,1:4", Plan(Lot("BBBB", "BBBE", "wwww")));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(2, 2)]
        [InlineData(3, 3)]
        [InlineData(4, 4)]
        [InlineData(5, 4)]
        [InlineData(6, 4)]
        public void A_front_of_0_to_6_blocks_beside_the_entrance(int blocks, int garages)
        {
            string front = "E" + new string('B', blocks);
            BayTile[,] lot = Lot(new string('B', blocks + 1), front, new string('w', blocks + 1));
            List<Bay> bays = BayPlan.Make(lot, BayPlan.NoRamp);
            Assert.Equal(garages, bays.Count);
            Assert.DoesNotContain(bays, bay => bay.X == 0);
            Assert.Equal(bays.OrderBy(bay => bay.X).Select(bay => bay.X), bays.Select(bay => bay.X)); // nearest first
        }

        [Fact]
        public void Garages_with_a_way_before_them_come_before_those_at_the_street()
        {
            // (0,0) is the nearest garage of all, but the two with a walk before them, (2,1) and (3,1), come first.
            Assert.Equal("2,1:4 3,1:4 0,0:4 4,0:4", Plan(Lot("BBBBB", "BEwwB")));
        }

        [Fact]
        public void No_column_has_two_garages()
        {
            List<Bay> bays = BayPlan.Make(Lot("BBBBBB", "BEwwwB", "BBBBBB", "wwwwww"), BayPlan.NoRamp);
            Assert.Equal(bays.Count, bays.Select(bay => bay.X).Distinct().Count());
        }

        [Fact]
        public void No_building_or_an_empty_lot_has_no_garage()
        {
            Assert.Empty(BayPlan.Make(Lot("....", "wwww"), BayPlan.NoRamp));
            Assert.Empty(BayPlan.Make(new BayTile[0, 0], BayPlan.NoRamp));
        }

        [Fact]
        public void The_column_of_the_ramp_has_no_garage_and_the_other_entrance_counts()
        {
            // The game marks the block above the ramp (column 1) as an entrance too.
            Assert.Equal("2,1:4 4,1:4 5,1:5 0,1:4", Plan(Lot("BBBBBB", "BEBEBB", "wRwwww"), 1));
        }

        [Fact]
        public void The_ramp_is_the_only_entrance()
        {
            Assert.Equal("0,1:4 2,1:4 3,1:5", Plan(Lot("BBBB", "BEBB", "wRww"), 1));
        }

        [Theory]
        [InlineData('T')]
        [InlineData('P')]
        [InlineData('S')]
        [InlineData('R')]
        [InlineData(' ')]
        public void A_tile_that_is_not_free_blocks_only_its_column(char tile)
        {
            Assert.Equal("0,1:4 3,1:5", Plan(Lot("BBBB", "BEBB", "ww" + tile + "w")));
        }

        [Fact]
        public void The_whole_way_to_the_street_must_be_free()
        {
            Assert.Equal("0,2:4 3,2:5", Plan(Lot("BBBB", "BEBB", "wwTw", ".w.w")));
            Assert.Equal("0,2:4 2,2:4", Plan(Lot("BBBB", "BEBB", "wwww", "ww.T")));
        }

        [Fact]
        public void A_building_at_the_edge_of_the_lot_has_garages()
        {
            Assert.Equal("0,0:4 2,0:5", Plan(Lot("BBB", "BEB")));
        }

        [Fact]
        public void Wings_have_garages_only_where_nothing_stands_before_them()
        {
            // The blocks of the court are behind walk tiles, the ones behind the wings have the wings before them.
            Assert.Equal("1,3:4 3,3:4 0,1:4 4,1:4", Plan(Lot("BBBBB", "BBEBB", "BwwwB", "BwwwB", "wwwww")));
            Assert.Equal("0,1:4 4,1:4", Plan(Lot("BBBBB", "BBEBB", "BTwPB", "BTwPB", "wwwww")));
        }

        [Fact]
        public void A_building_of_one_tile_depth_has_no_garage_at_its_left_end()
        {
            Assert.Equal("1,1:4 3,1:4 4,1:5", Plan(Lot(".....", "BBEBB", "wwwww")));
        }

        [Fact]
        public void A_tower_of_one_tile_width_has_one()
        {
            Assert.Equal("0,1:4", Plan(Lot("B", "B", "w")));
        }

        [Fact]
        public void No_garage_looks_to_the_side_or_the_back()
        {
            BayTile[,] lot = Lot("..BB..", ".BBBB.", "BBEBBB", "BBwwBB", "wwwwww");
            foreach (Bay bay in BayPlan.Make(lot, BayPlan.NoRamp))
            {
                BayTile tile = lot[bay.X, bay.Z];
                Assert.False(tile.Entrance);
                Assert.True(bay.Z == 0 || lot[bay.X, bay.Z - 1].Use == TileUse.Way);
                // The wall of the garage after the turn of the block: sides are 0 back, 1 right, 2 left, 3 street for rotation 0.
                Assert.Equal(3, Turned(PlainBlocks.GarageSide(bay.Row, tile.Shape), tile.Rotation));
            }
        }

        [Fact]
        public void The_plan_is_the_same_each_time()
        {
            BayTile[,] lot = Lot("BBBBBBB", "BBBEBBB", "wwwwwww");
            Assert.Equal("2,1:4 4,1:4 1,1:4 5,1:4", Plan(lot));
            Assert.Equal(Plan(lot), Plan(lot));
        }

        // One quarter turn: right -> back -> left -> street -> right.
        private static int Turned(int side, int quarters)
        {
            int[] next = { 2, 0, 3, 1 };
            for (int i = 0; i < quarters; i++) side = next[side];
            return side;
        }
    }
}
