using System;
using System.Collections.Generic;

namespace CityChallenges.Logic
{
    /// <summary>The centre of one 4 m cell of the world, where the trees are cleared.</summary>
    public struct TreeCell
    {
        public readonly double X;
        public readonly double Z;

        public TreeCell(double x, double z)
        {
            X = x;
            Z = z;
        }
    }

    /// <summary>
    /// The cells whose centre lies in a monument's slab, turned by its angle, plus a margin. The world's cells are 4 m, and their
    /// centres are at n * 4 - halfWorld + 2, as the game's own tree clearing does. No Unity types.
    /// </summary>
    public static class TreeCells
    {
        /// <summary>The size of a cell of the world, in metres.</summary>
        public const double CellMetres = 4.0;

        /// <summary>
        /// The cell centres inside the slab. The slab's local box is from (minX, minZ) to (maxX, maxZ) around the pivot at
        /// (pivotX, pivotZ), turned by <paramref name="turnDegrees"/> as the game turns it (around the Y axis).
        /// </summary>
        public static List<TreeCell> Inside(double pivotX, double pivotZ, double turnDegrees,
            double minX, double maxX, double minZ, double maxZ, double margin, double halfWorld)
        {
            var cells = new List<TreeCell>();
            double radians = turnDegrees * Math.PI / 180.0;
            double cos = Math.Cos(radians), sin = Math.Sin(radians);

            // Every cell that could be inside is within this reach of the pivot.
            double reach = Math.Sqrt(Math.Max(minX * minX, maxX * maxX) + Math.Max(minZ * minZ, maxZ * maxZ)) + margin;
            int fromX = (int)Math.Floor((pivotX - reach + halfWorld - 2.0) / CellMetres);
            int toX = (int)Math.Ceiling((pivotX + reach + halfWorld - 2.0) / CellMetres);
            int fromZ = (int)Math.Floor((pivotZ - reach + halfWorld - 2.0) / CellMetres);
            int toZ = (int)Math.Ceiling((pivotZ + reach + halfWorld - 2.0) / CellMetres);

            for (int nx = fromX; nx <= toX; nx++)
            {
                double x = nx * CellMetres - halfWorld + 2.0;
                for (int nz = fromZ; nz <= toZ; nz++)
                {
                    double z = nz * CellMetres - halfWorld + 2.0;

                    // The centre in the slab's own axes: the inverse of the turn.
                    double dx = x - pivotX, dz = z - pivotZ;
                    double localX = dx * cos - dz * sin;
                    double localZ = dx * sin + dz * cos;
                    if (localX < minX - margin || localX > maxX + margin) continue;
                    if (localZ < minZ - margin || localZ > maxZ + margin) continue;
                    cells.Add(new TreeCell(x, z));
                }
            }
            return cells;
        }
    }
}
