using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>
    /// A station of plain coloured boxes, for tests without the art. Each wall shows its row and shape ("4U"), each far block an F and its
    /// row ("F4"). So a picture shows which block the game took, and mirrored letters show a wrong side.
    /// </summary>
    public static class PlainBlocks
    {
        /// <summary>Width and height of the picture in pixels.</summary>
        public const int PictureSize = CellSize * Cells;

        // Garage in metres: width and height of the opening, depth of the inside.
        private const float GarageHalf = 2.2f, GarageHeight = 4.4f, GarageDepth = 5.6f;

        private const float RoofHeight = 0.6f;

        // The picture has 8 x 8 cells: a line for each row of blocks, a line for the far blocks, a line for the inside.
        private const int Cells = 8, CellSize = 64, FarLine = 6, InsideLine = 7;
        private const float CellMargin = 1f / 64f; // of a cell, so that small mip levels do not mix two cells

        // Sides of a block as directions: +X, +Z, -Z, -X.
        private static readonly int[] SideX = { 1, 0, 0, -1 }, SideZ = { 0, 1, -1, 0 };

        // Red, green, blue of each row.
        private static readonly byte[][] RowColours =
        {
            new byte[] { 70, 110, 190 }, new byte[] { 80, 160, 90 }, new byte[] { 225, 200, 60 },
            new byte[] { 130, 120, 110 }, new byte[] { 200, 50, 45 }, new byte[] { 235, 130, 40 },
        };

        private const string Glyphs = "012345ULHIOF";

        // 5 x 7 points for each glyph, top line first, 5 bits a line.
        private static readonly byte[][] Points =
        {
            new byte[] { 14, 17, 19, 21, 25, 17, 14 }, new byte[] { 4, 12, 4, 4, 4, 4, 14 }, new byte[] { 14, 17, 1, 6, 8, 16, 31 },
            new byte[] { 31, 2, 4, 2, 1, 17, 14 }, new byte[] { 2, 6, 10, 18, 31, 2, 2 }, new byte[] { 31, 16, 30, 1, 1, 17, 14 },
            new byte[] { 17, 17, 17, 17, 17, 17, 14 }, new byte[] { 16, 16, 16, 16, 16, 16, 31 }, new byte[] { 17, 17, 17, 31, 17, 17, 17 },
            new byte[] { 14, 4, 4, 4, 4, 4, 14 }, new byte[] { 14, 17, 17, 17, 17, 17, 14 }, new byte[] { 31, 16, 16, 30, 16, 16, 16 },
        };

        // ---------- meshes ----------

        /// <summary>The mesh of one block.</summary>
        public static ObjMesh Mesh(int row, int shape, bool far)
        {
            var shapes = new Builder();
            int line = far ? FarLine : row, column = far ? row : shape;
            bool roof = row == BlockSlots.Roof;
            int garage = far ? -1 : GarageSide(row, shape);
            for (int side = 0; side < 4; side++)
            {
                if (!HasWall(shape, side)) continue;
                if (side == garage) AddGarage(shapes, side, line, column);
                else shapes.Upright(side, 0f, -BlockSlots.Half, BlockSlots.Half, 0f, roof ? RoofHeight : BlockSlots.Height, line, column);
            }
            if (roof) shapes.Flat(0, RoofHeight, BlockSlots.Half, 0f, 2f * BlockSlots.Half, true, line, column);
            // Nobody sees the inner block, but the game wants a mesh for it.
            else if (shape == BlockSlots.O) shapes.Flat(0, BlockSlots.Height - 0.1f, BlockSlots.Half, 0f, 2f * BlockSlots.Half, true, line, column);
            return shapes.ToMesh();
        }

        /// <summary>True when this side of the shape is a wall. Sides: 0 = +X, 1 = +Z, 2 = -Z, 3 = -X.</summary>
        public static bool HasWall(int shape, int side)
        {
            switch (shape)
            {
                case BlockSlots.U: return side != 3;
                case BlockSlots.L: return side == 0 || side == 1;
                case BlockSlots.H: return side == 0 || side == 3;
                case BlockSlots.I: return side == 0;
                default: return false;
            }
        }

        /// <summary>The side with the garage, -1 for a block without one. The H is not turned at the street: its garage is at the other wall.</summary>
        public static int GarageSide(int row, int shape)
        {
            if (row == BlockSlots.SideGarage) return 1;
            if (row != BlockSlots.Garage) return -1;
            return shape == BlockSlots.H ? 3 : 0;
        }

        private static void AddGarage(Builder shapes, int side, int line, int column)
        {
            const float w = GarageHalf, half = BlockSlots.Half;
            shapes.Upright(side, 0f, -w, w, GarageHeight, BlockSlots.Height, line, column); // the sign above the opening
            shapes.Upright(side, 0f, -half, -w, 0f, BlockSlots.Height, InsideLine, line);
            shapes.Upright(side, 0f, w, half, 0f, BlockSlots.Height, InsideLine, line);
            shapes.Upright(side, GarageDepth, -w, w, 0f, GarageHeight, InsideLine, 0);
            shapes.Inner(side, -w, GarageDepth, GarageHeight, InsideLine, 1);
            shapes.Inner(side, w, GarageDepth, GarageHeight, InsideLine, 1);
            shapes.Flat(side, 0.02f, w, 0f, GarageDepth, true, InsideLine, 2);
            shapes.Flat(side, GarageHeight, w, 0f, GarageDepth, false, InsideLine, 0);
        }

        /// <summary>Collects rectangles. A place is (along, y, depth): along the wall to the right as seen from outside, and into the block.</summary>
        private sealed class Builder
        {
            private readonly List<float> positions = new List<float>(), normals = new List<float>(), texCoords = new List<float>();
            private readonly List<int> triangles = new List<int>();

            internal void Upright(int side, float depth, float from, float to, float low, float high, int line, int column) =>
                Add(side, new[] { from, low, depth }, new[] { from, high, depth }, new[] { to, high, depth }, new[] { to, low, depth },
                    SideX[side], 0f, SideZ[side], line, column);

            // A wall of the inside: it looks to the middle of the garage.
            internal void Inner(int side, float along, float depth, float high, int line, int column)
            {
                float look = along < 0f ? 1f : -1f;
                Add(side, new[] { along, 0f, 0f }, new[] { along, high, 0f }, new[] { along, high, depth }, new[] { along, 0f, depth },
                    -SideZ[side] * look, 0f, SideX[side] * look, line, column);
            }

            internal void Flat(int side, float y, float half, float near, float far, bool up, int line, int column) =>
                Add(side, new[] { -half, y, near }, new[] { -half, y, far }, new[] { half, y, far }, new[] { half, y, near },
                    0f, up ? 1f : -1f, 0f, line, column);

            private void Add(int side, float[] a, float[] b, float[] c, float[] d, float nx, float ny, float nz, int line, int column)
            {
                int first = positions.Count / 3;
                foreach (float[] corner in new[] { a, b, c, d })
                {
                    float outward = BlockSlots.Half - corner[2];
                    positions.Add(SideX[side] * outward - SideZ[side] * corner[0]);
                    positions.Add(corner[1]);
                    positions.Add(SideZ[side] * outward + SideX[side] * corner[0]);
                    normals.AddRange(new[] { nx, ny, nz });
                }
                float left = (column + CellMargin) / Cells, right = (column + 1 - CellMargin) / Cells;
                float bottom = (line + CellMargin) / Cells, top = (line + 1 - CellMargin) / Cells;
                texCoords.AddRange(new[] { left, bottom, left, top, right, top, right, bottom });

                bool clockwise = Facing(first, nx, ny, nz) > 0.0;
                triangles.AddRange(clockwise
                    ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 }
                    : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }

            // Above 0: the corners in their order are clockwise as seen from the side of the normal.
            private double Facing(int first, float nx, float ny, float nz)
            {
                double Side(int corner, int axis) => positions[3 * (first + corner) + axis] - positions[3 * first + axis];
                return (Side(1, 1) * Side(2, 2) - Side(1, 2) * Side(2, 1)) * nx
                    + (Side(1, 2) * Side(2, 0) - Side(1, 0) * Side(2, 2)) * ny
                    + (Side(1, 0) * Side(2, 1) - Side(1, 1) * Side(2, 0)) * nz;
            }

            internal ObjMesh ToMesh() => new ObjMesh(positions.ToArray(), texCoords.ToArray(), normals.ToArray(), triangles.ToArray());
        }

        // ---------- picture ----------

        /// <summary>The picture of the blocks: 4 bytes for each pixel (red, green, blue, alpha), the bottom line first.</summary>
        public static byte[] Picture()
        {
            var pixels = new byte[PictureSize * PictureSize * 4];
            for (int row = 0; row < BlockSlots.Rows; row++)
            {
                byte[] colour = RowColours[row], dark = Array.ConvertAll(colour, c => (byte)(c * 0.6));
                for (int shape = 0; shape < BlockSlots.Shapes; shape++) Cell(pixels, row, shape, colour, BlockSlots.Name(row, shape, false).Remove(2, 1).Substring(1));
                Cell(pixels, FarLine, row, dark, "F" + row);
            }
            Cell(pixels, InsideLine, 0, new byte[] { 150, 150, 150 }, "");
            Cell(pixels, InsideLine, 1, new byte[] { 110, 110, 110 }, "");
            Cell(pixels, InsideLine, 2, new byte[] { 70, 70, 70 }, "");
            Cell(pixels, InsideLine, BlockSlots.Garage, RowColours[BlockSlots.Garage], "");
            Cell(pixels, InsideLine, BlockSlots.SideGarage, RowColours[BlockSlots.SideGarage], "");
            return pixels;
        }

        private static void Cell(byte[] pixels, int line, int column, byte[] colour, string text)
        {
            const int point = 5, letter = 5 * point, gap = 4, high = 7 * point;
            for (int y = 0; y < CellSize; y++)
            {
                for (int x = 0; x < CellSize; x++) Paint(pixels, line, column, x, y, colour[0], colour[1], colour[2]);
            }
            for (int i = 0; i < text.Length; i++)
            {
                byte[] points = Points[Glyphs.IndexOf(text[i])];
                int left = (CellSize - 2 * letter - gap) / 2 + i * (letter + gap), top = (CellSize + high) / 2 - 1;
                for (int y = 0; y < high; y++)
                {
                    for (int x = 0; x < letter; x++)
                    {
                        if ((points[y / point] >> (4 - x / point) & 1) == 1) Paint(pixels, line, column, left + x, top - y, 255, 255, 255);
                    }
                }
            }
        }

        private static void Paint(byte[] pixels, int line, int column, int x, int y, byte red, byte green, byte blue)
        {
            int at = 4 * ((line * CellSize + y) * PictureSize + column * CellSize + x);
            pixels[at] = red;
            pixels[at + 1] = green;
            pixels[at + 2] = blue;
            pixels[at + 3] = 255;
        }
    }
}
