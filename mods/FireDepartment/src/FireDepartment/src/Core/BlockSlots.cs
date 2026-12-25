namespace FireDepartment.Core
{
    /// <summary>
    /// The blocks of our station building. As in the game, a block has a row (what it is for) and a shape (which of its sides are walls).
    /// In the space of a block +X is the wall that each shape has. The game turns the block, so for rotation 2 this wall is at the street.
    /// </summary>
    public static class BlockSlots
    {
        // Rows. The game uses the first four for a service, the garages are ours.
        public const int Ground = 0, Upper = 1, Entrance = 2, Roof = 3, Garage = 4, SideGarage = 5;
        public const int Rows = 6;

        // Shapes, with the numbers of the game: U = 3 walls, L = 2 at a corner, H = 2 opposite, I = 1, O = none.
        public const int U = 0, L = 1, H = 2, I = 3, O = 4;
        public const int Shapes = 5;

        /// <summary>Metres from the middle of a block to its sides.</summary>
        public const float Half = 3f;

        /// <summary>Metres between two floors of blocks.</summary>
        public const float Height = 6f;

        private const string ShapeNames = "ULHIO";

        /// <summary>File name of a block without its ending: s0_U, and s0_U_LOD1 for the far version. The names are those of the game.</summary>
        public static string Name(int row, int shape, bool far) => "s" + row + "_" + ShapeNames[shape] + (far ? "_LOD1" : "");

        /// <summary>True when the building cannot do without this block. A garage always has a wall, and only L and U have a second garage side.</summary>
        public static bool IsNeeded(int row, int shape)
        {
            if (row == SideGarage) return shape == L || shape == U;
            return row != Garage || shape != O;
        }

        /// <summary>The row with the block for a place that has none of its own.</summary>
        public static int RowFor(int row, int shape)
        {
            if (IsNeeded(row, shape)) return row;
            return shape == O ? Ground : Garage;
        }
    }
}
