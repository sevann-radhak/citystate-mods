using System;
using System.Collections.Generic;

namespace CityChallenges.Logic
{
    /// <summary>
    /// Divides a mesh into parts with a limit of points each, so that the game can make one part for each frame.
    /// Pure code: no Unity types. The parts keep the triangles in file order, and the same attributes of each point.
    /// </summary>
    public static class MeshParts
    {
        /// <summary>The most points in one part. A part is one mesh of the game: this keeps each step short.</summary>
        public const int MaxPoints = 40000;

        /// <summary>
        /// Splits a mesh. Triangles are taken in file order. A triangle whose new points do not fit in the current part starts the
        /// next part. A point that two parts use is copied into both. A mesh that fits comes back as one part: the same object.
        /// </summary>
        /// <exception cref="ArgumentNullException">The mesh is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The limit is below 3: one triangle must fit in a part.</exception>
        /// <exception cref="ArgumentException">The index count is not a multiple of 3.</exception>
        public static List<MeshData> Split(MeshData mesh, int maxPoints)
        {
            if (mesh == null) throw new ArgumentNullException("mesh");
            if (maxPoints < 3) throw new ArgumentOutOfRangeException("maxPoints", "A part needs room for one triangle (3 points).");
            if (mesh.Triangles.Length % 3 != 0) throw new ArgumentException("The triangle indices are not a multiple of 3.", "mesh");

            var parts = new List<MeshData>();
            if (mesh.VertexCount <= maxPoints)
            {
                parts.Add(mesh);
                return parts;
            }

            var builder = new PartBuilder(mesh);
            for (int t = 0; t < mesh.Triangles.Length; t += 3)
            {
                int a = mesh.Triangles[t], b = mesh.Triangles[t + 1], c = mesh.Triangles[t + 2];
                int needed = builder.Needed(a) + (b == a ? 0 : builder.Needed(b)) + (c == a || c == b ? 0 : builder.Needed(c));
                if (builder.Count > 0 && builder.Count + needed > maxPoints)
                {
                    parts.Add(builder.Finish());
                    builder = new PartBuilder(mesh);
                }
                builder.Add(a);
                builder.Add(b);
                builder.Add(c);
            }
            if (builder.Count > 0 || parts.Count == 0) parts.Add(builder.Finish());
            return parts;
        }

        /// <summary>Collects the points and triangles of one part. Each point of the source is copied once per part.</summary>
        private sealed class PartBuilder
        {
            private readonly MeshData source;
            private readonly Dictionary<int, int> map = new Dictionary<int, int>();
            private readonly List<int> order = new List<int>();
            private readonly List<int> triangles = new List<int>();

            public PartBuilder(MeshData source)
            {
                this.source = source;
            }

            /// <summary>Points of the part so far.</summary>
            public int Count { get { return order.Count; } }

            /// <summary>1 when the source point is not in the part yet, else 0.</summary>
            public int Needed(int index)
            {
                return map.ContainsKey(index) ? 0 : 1;
            }

            /// <summary>Adds one triangle corner: its point is copied when the part does not have it yet.</summary>
            public void Add(int index)
            {
                int local;
                if (!map.TryGetValue(index, out local))
                {
                    local = order.Count;
                    map[index] = local;
                    order.Add(index);
                }
                triangles.Add(local);
            }

            /// <summary>Makes the part: the copied attributes and the triangles with the new point numbers.</summary>
            public MeshData Finish()
            {
                int n = order.Count;
                var result = new MeshData
                {
                    Positions = new float[n * 3],
                    Normals = new float[n * 3],
                    Tangents = new float[n * 4],
                    Uvs = new float[n * 2],
                    Triangles = triangles.ToArray()
                };
                for (int i = 0; i < n; i++)
                {
                    int from = order[i];
                    Array.Copy(source.Positions, from * 3, result.Positions, i * 3, 3);
                    Array.Copy(source.Normals, from * 3, result.Normals, i * 3, 3);
                    Array.Copy(source.Tangents, from * 4, result.Tangents, i * 4, 4);
                    Array.Copy(source.Uvs, from * 2, result.Uvs, i * 2, 2);
                }
                return result;
            }
        }
    }
}
