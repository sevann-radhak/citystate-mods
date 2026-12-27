using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;

namespace CityChallenges.Logic
{
    /// <summary>
    /// Reads the mesh files of a monument: lines "v x y z", "vt u v", "vn x y z" and "f a/b/c a/b/c a/b/c".
    /// One vertex for each different a/b/c. Tangents are any unit vector at a right angle to the normal.
    /// Numbers always use the invariant culture. No Unity types. Words are read as spans: no string is made for a number or a corner.
    /// </summary>
    public static class WonderMesh
    {
        /// <summary>Reads a mesh. When packed, the stream is gzip. Throws FormatException with the line number.</summary>
        public static MeshData Read(Stream file, bool packed)
        {
            Stream source = packed ? new GZipStream(file, CompressionMode.Decompress) : file;
            using (var reader = new StreamReader(source))
            {
                return Parse(reader);
            }
        }

        /// <summary>Reads a mesh from text (the lines of a file). Same rules as Read.</summary>
        public static MeshData ReadText(string text)
        {
            using (var reader = new StringReader(text))
            {
                return Parse(reader);
            }
        }

        private static MeshData Parse(TextReader reader)
        {
            var v = new List<float>();
            var vt = new List<float>();
            var vn = new List<float>();
            var positions = new List<float>();
            var normals = new List<float>();
            var uvs = new List<float>();
            var triangles = new List<int>();
            var known = new Dictionary<long, int>();

            int lineNumber = 0;
            for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
            {
                lineNumber++;
                ReadOnlySpan<char> trimmed = line.AsSpan().Trim();
                if (trimmed.Length == 0 || trimmed[0] == '#') continue;

                int position = 0;
                ReadOnlySpan<char> keyword = NextToken(trimmed, ref position);
                if (keyword.SequenceEqual("v".AsSpan()))
                {
                    Numbers(trimmed, ref position, 3, lineNumber, v);
                }
                else if (keyword.SequenceEqual("vt".AsSpan()))
                {
                    Numbers(trimmed, ref position, 2, lineNumber, vt);
                }
                else if (keyword.SequenceEqual("vn".AsSpan()))
                {
                    Numbers(trimmed, ref position, 3, lineNumber, vn);
                }
                else if (keyword.SequenceEqual("f".AsSpan()))
                {
                    Face(trimmed, ref position, lineNumber, v, vt, vn, positions, normals, uvs, triangles, known);
                }
                // Other keywords (groups, materials, smoothing) do not change the mesh.
            }

            if (triangles.Count == 0) throw new FormatException("The mesh file has no faces.");
            return new MeshData
            {
                Positions = positions.ToArray(),
                Normals = normals.ToArray(),
                Tangents = Tangents(normals),
                Uvs = uvs.ToArray(),
                Triangles = triangles.ToArray()
            };
        }

        private static void Numbers(ReadOnlySpan<char> line, ref int position, int count, int lineNumber, List<float> into)
        {
            for (int i = 0; i < count; i++)
            {
                ReadOnlySpan<char> token = NextToken(line, ref position);
                if (token.Length == 0) throw new FormatException("Line " + lineNumber + ": a number is missing.");
                float value;
                if (!float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || float.IsNaN(value) || float.IsInfinity(value))
                {
                    throw new FormatException("Line " + lineNumber + ": '" + token.ToString() + "' is not a number.");
                }
                into.Add(value);
            }
        }

        private static void Face(ReadOnlySpan<char> line, ref int position, int lineNumber, List<float> v, List<float> vt, List<float> vn,
            List<float> positions, List<float> normals, List<float> uvs, List<int> triangles, Dictionary<long, int> known)
        {
            int count = 0;
            int c0 = 0, c1 = 0, c2 = 0;
            for (ReadOnlySpan<char> token = NextToken(line, ref position); token.Length > 0; token = NextToken(line, ref position))
            {
                int corner = Corner(token, lineNumber, v, vt, vn, positions, normals, uvs, known);
                if (count == 0) c0 = corner;
                else if (count == 1) c1 = corner;
                else if (count == 2) c2 = corner;
                count++;
            }
            if (count != 3) throw new FormatException("Line " + lineNumber + ": a face needs 3 corners, it has " + count + ".");
            triangles.Add(c0);
            triangles.Add(c1);
            triangles.Add(c2);
        }

        /// <summary>The vertex of one a/b/c corner. Adds it the first time it is seen.</summary>
        private static int Corner(ReadOnlySpan<char> token, int lineNumber, List<float> v, List<float> vt, List<float> vn,
            List<float> positions, List<float> normals, List<float> uvs, Dictionary<long, int> known)
        {
            int first = token.IndexOf('/');
            int second = first < 0 ? -1 : token.Slice(first + 1).IndexOf('/');
            if (second >= 0) second += first + 1;
            if (second < 0 || token.Slice(second + 1).IndexOf('/') >= 0) throw new FormatException("Line " + lineNumber + ": '" + token.ToString() + "' is not a/b/c.");
            int a = Index(token.Slice(0, first), lineNumber, v.Count / 3);
            int b = Index(token.Slice(first + 1, second - first - 1), lineNumber, vt.Count / 2);
            int c = Index(token.Slice(second + 1), lineNumber, vn.Count / 3);

            long key = ((long)a << 42) | ((long)b << 21) | (long)c;
            int vertex;
            if (known.TryGetValue(key, out vertex)) return vertex;

            vertex = positions.Count / 3;
            known[key] = vertex;
            positions.Add(v[(a - 1) * 3]);
            positions.Add(v[(a - 1) * 3 + 1]);
            positions.Add(v[(a - 1) * 3 + 2]);
            normals.Add(vn[(c - 1) * 3]);
            normals.Add(vn[(c - 1) * 3 + 1]);
            normals.Add(vn[(c - 1) * 3 + 2]);
            uvs.Add(vt[(b - 1) * 2]);
            uvs.Add(vt[(b - 1) * 2 + 1]);
            return vertex;
        }

        private static int Index(ReadOnlySpan<char> text, int lineNumber, int count)
        {
            int index;
            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out index))
            {
                throw new FormatException("Line " + lineNumber + ": '" + text.ToString() + "' is not an index.");
            }
            if (index < 1 || index > count)
            {
                throw new FormatException("Line " + lineNumber + ": index " + index + " is outside 1 to " + count + ".");
            }
            return index;
        }

        /// <summary>The next word of the line, as a span of it. Empty at the end of the line.</summary>
        private static ReadOnlySpan<char> NextToken(ReadOnlySpan<char> line, ref int position)
        {
            while (position < line.Length && (line[position] == ' ' || line[position] == '\t')) position++;
            int start = position;
            while (position < line.Length && line[position] != ' ' && line[position] != '\t') position++;
            return line.Slice(start, position - start);
        }

        /// <summary>One unit tangent for each normal, at a right angle to it. Vertices without a normal get the X axis.</summary>
        private static float[] Tangents(List<float> normals)
        {
            var result = new float[normals.Count / 3 * 4];
            for (int i = 0; i < normals.Count / 3; i++)
            {
                float nx = normals[i * 3], ny = normals[i * 3 + 1], nz = normals[i * 3 + 2];
                float length = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (length > 0f) { nx /= length; ny /= length; nz /= length; }
                normals[i * 3] = nx; normals[i * 3 + 1] = ny; normals[i * 3 + 2] = nz;

                // Cross with the axis that is least parallel to the normal.
                float ax = Math.Abs(ny) < 0.9f ? 0f : 1f, ay = Math.Abs(ny) < 0.9f ? 1f : 0f;
                float tx = ny * 0f - nz * ay, ty = nz * ax - nx * 0f, tz = nx * ay - ny * ax;
                float tl = (float)Math.Sqrt(tx * tx + ty * ty + tz * tz);
                if (tl == 0f) { tx = 1f; ty = 0f; tz = 0f; tl = 1f; }
                result[i * 4] = tx / tl;
                result[i * 4 + 1] = ty / tl;
                result[i * 4 + 2] = tz / tl;
                result[i * 4 + 3] = 1f;
            }
            return result;
        }
    }
}
