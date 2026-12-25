using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>What a tile of a lot is for the way of a truck.</summary>
    public enum TileUse { None, Building, Way, Blocked }

    /// <summary>One tile of a lot, with the shape and the rotation of its block on the ground.</summary>
    public readonly struct BayTile
    {
        public BayTile(TileUse use, int shape = 0, int rotation = 0, bool entrance = false)
        {
            Use = use;
            Shape = shape;
            Rotation = rotation;
            Entrance = entrance;
        }

        public TileUse Use { get; }
        public int Shape { get; }

        /// <summary>Quarter turns of the block, as in the game: 0 to 3.</summary>
        public int Rotation { get; }

        /// <summary>True for a block with a door of the building.</summary>
        public bool Entrance { get; }
    }

    /// <summary>One garage: its tile, and the row of its block.</summary>
    public readonly struct Bay
    {
        public Bay(int x, int z, int row)
        {
            X = x;
            Z = z;
            Row = row;
        }

        public int X { get; }
        public int Z { get; }
        public int Row { get; }
    }

    /// <summary>
    /// Chooses the garages of a station. The street is before the tiles with z = 0. The result depends only on the lot, so it is the
    /// same after each load and nothing of it is in the save.
    /// </summary>
    public static class BayPlan
    {
        /// <summary>A station has at most 3 engines and 1 ladder truck.</summary>
        public const int MostBays = 4;

        /// <summary>Metres of a parked truck that stand outside its garage, so that its nose is seen from above.</summary>
        public const float NoseOutside = 3f;

        /// <summary>No underground ramp on this lot.</summary>
        public const int NoRamp = -1;

        // Tile types of the game: 0 building, 1 and 2 car park, 3 walk, 4 prop, 5 tree, 6 free.
        public static TileUse UseOf(byte tileType)
        {
            switch (tileType)
            {
                case 0: return TileUse.Building;
                case 3:
                case 6: return TileUse.Way;
                default: return TileUse.Blocked;
            }
        }

        /// <summary>The garages: those with a way before them first, then nearest to the entrance. One in a column at most, at most <see cref="MostBays"/>.</summary>
        public static List<Bay> Make(BayTile[,] lot, int rampColumn)
        {
            var bays = new List<Bay>();
            for (int x = 0; x < lot.GetLength(0); x++)
            {
                if (x == rampColumn) continue;
                for (int z = 0; z < lot.GetLength(1); z++)
                {
                    int row = RowOf(lot[x, z]);
                    if (row != BlockSlots.Ground && WayIsFree(lot, x, z)) bays.Add(new Bay(x, z, row));
                }
            }

            (double atX, double atZ) = Door(lot, rampColumn);
            double Distance(Bay bay) => (bay.X - atX) * (bay.X - atX) + (bay.Z - atZ) * (bay.Z - atZ);
            bays.Sort((a, b) =>
            {
                // Garages with a way before them come first: a garage at the street has no room for the nose of a parked truck.
                int way = (a.Z > 0 ? 0 : 1).CompareTo(b.Z > 0 ? 0 : 1);
                if (way != 0) return way;
                int order = Distance(a).CompareTo(Distance(b));
                return order != 0 ? order : a.X.CompareTo(b.X);
            });

            // One garage in a column at most: the first of the column in the order above.
            var chosen = new List<Bay>();
            var columns = new HashSet<int>();
            foreach (Bay bay in bays)
            {
                if (chosen.Count == MostBays) break;
                if (columns.Add(bay.X)) chosen.Add(bay);
            }
            return chosen;
        }

        // The row that puts the garage of this block at the street, or the ground row when the block can have none.
        // The wall of a U with rotation 1 at the street has no garage version: this end of a building that is one tile deep has none.
        private static int RowOf(BayTile tile)
        {
            if (tile.Use != TileUse.Building || tile.Entrance) return BlockSlots.Ground;
            switch (tile.Shape)
            {
                case BlockSlots.I: return tile.Rotation == 2 ? BlockSlots.Garage : BlockSlots.Ground;
                case BlockSlots.U:
                case BlockSlots.L: return tile.Rotation == 2 ? BlockSlots.Garage : tile.Rotation == 3 ? BlockSlots.SideGarage : BlockSlots.Ground;
                case BlockSlots.H: return tile.Rotation == 0 ? BlockSlots.Garage : BlockSlots.Ground;
                default: return BlockSlots.Ground;
            }
        }

        private static bool WayIsFree(BayTile[,] lot, int x, int z)
        {
            for (int front = z - 1; front >= 0; front--)
            {
                if (lot[x, front].Use != TileUse.Way) return false;
            }
            return true;
        }

        // The game marks the block above the ramp as an entrance too: it counts only when there is no other one.
        private static (double x, double z) Door(BayTile[,] lot, int rampColumn)
        {
            (double, double)? ramp = null;
            for (int x = 0; x < lot.GetLength(0); x++)
            {
                for (int z = 0; z < lot.GetLength(1); z++)
                {
                    if (!lot[x, z].Entrance) continue;
                    if (x != rampColumn) return (x, z);
                    ramp ??= (x, z);
                }
            }
            return ramp ?? ((lot.GetLength(0) - 1) / 2.0, 0.0);
        }
    }
}
