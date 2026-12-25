using System;

namespace FireDepartment.Core
{
    /// <summary>
    /// The rules for the mesh of a block. The game stops the drawing of all buildings when one block is wrong, so each block is
    /// checked before the game gets it.
    /// </summary>
    public static class BlockCheck
    {
        private const float Tolerance = 0.35f; // metres over the edge of the tile: a cornice may stand out

        /// <summary>What is wrong with this mesh. Null: it is good.</summary>
        public static string ErrorOf(ObjMesh mesh)
        {
            if (mesh.Triangles.Length == 0) return "no triangles";
            for (int i = 0; i < mesh.Positions.Length; i += 3)
            {
                float limit = BlockSlots.Half + Tolerance;
                if (Math.Abs(mesh.Positions[i]) > limit || Math.Abs(mesh.Positions[i + 2]) > limit) return "it is wider than its tile";
                if (Math.Abs(Length(mesh.Normals, i) - 1.0) > 0.01) return "a vertex has no normal";
            }
            for (int i = 0; i < mesh.Triangles.Length; i += 3)
            {
                if (FacesAway(mesh, mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2])) return "triangle " + i / 3 + " shows its back";
            }
            return null;
        }

        // Front faces are clockwise: the cross product of two sides then points to the outside, as the normals.
        private static bool FacesAway(ObjMesh mesh, int a, int b, int c)
        {
            float[] p = mesh.Positions, n = mesh.Normals;
            double x1 = p[3 * b] - p[3 * a], y1 = p[3 * b + 1] - p[3 * a + 1], z1 = p[3 * b + 2] - p[3 * a + 2];
            double x2 = p[3 * c] - p[3 * a], y2 = p[3 * c + 1] - p[3 * a + 1], z2 = p[3 * c + 2] - p[3 * a + 2];
            double dot = (y1 * z2 - z1 * y2) * (n[3 * a] + n[3 * b] + n[3 * c])
                + (z1 * x2 - x1 * z2) * (n[3 * a + 1] + n[3 * b + 1] + n[3 * c + 1])
                + (x1 * y2 - y1 * x2) * (n[3 * a + 2] + n[3 * b + 2] + n[3 * c + 2]);
            return dot < -1e-6;
        }

        private static double Length(float[] v, int i) => Math.Sqrt(v[i] * v[i] + v[i + 1] * v[i + 1] + v[i + 2] * v[i + 2]);
    }
}
