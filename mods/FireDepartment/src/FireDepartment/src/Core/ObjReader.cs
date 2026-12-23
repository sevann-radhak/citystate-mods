using System;
using System.Collections.Generic;
using System.Globalization;

namespace FireDepartment.Core
{
    /// <summary>
    /// Triangle mesh from OBJ text. Flat arrays: 3 numbers per position and normal, 2 per texture
    /// coordinate, 3 indices per triangle. One vertex for each different v/vt/vn combination.
    /// </summary>
    public sealed class ObjMesh
    {
        public ObjMesh(float[] positions, float[] texCoords, float[] normals, int[] triangles)
        {
            Positions = positions;
            TexCoords = texCoords;
            Normals = normals;
            Triangles = triangles;
        }

        public float[] Positions { get; }
        public float[] TexCoords { get; }
        public float[] Normals { get; }
        public int[] Triangles { get; }
    }

    /// <summary>
    /// Reads the v, vt, vn and f lines of OBJ text. Numbers use the invariant culture, so the
    /// system's decimal sign does not matter. A wrong line is a FormatException with its line number.
    /// </summary>
    public static class ObjReader
    {
        // One corner of a face: 1-based indices, 0 when the form has none.
        private struct Corner
        {
            public int Vertex;
            public int TexCoord;
            public int Normal;
        }

        private struct Face
        {
            public int Line;
            public Corner[] Corners;
        }

        /// <summary>Mesh of the OBJ text. Faces have exactly 3 corners.</summary>
        public static ObjMesh Read(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));

            var positions = new List<double>();
            var texCoords = new List<double>();
            var normals = new List<double>();
            var faces = new List<Face>();

            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                int number = i + 1;
                string[] parts = lines[i].Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || parts[0].StartsWith("#", StringComparison.Ordinal)) continue;

                switch (parts[0])
                {
                    case "v":
                        ReadNumbers(parts, 3, number, positions);
                        break;
                    case "vt":
                        ReadNumbers(parts, 2, number, texCoords);
                        break;
                    case "vn":
                        ReadNumbers(parts, 3, number, normals);
                        break;
                    case "f":
                        faces.Add(new Face { Line = number, Corners = ReadFace(parts, number) });
                        break;
                    default:
                        break; // other lines are not used
                }
            }

            return Build(faces, positions, texCoords, normals);
        }

        private static void ReadNumbers(string[] parts, int count, int line, List<double> into)
        {
            if (parts.Length != count + 1) throw Error(line, $"expected {count} numbers");

            for (int i = 1; i <= count; i++)
            {
                if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                    || !double.IsFinite(value))
                {
                    throw Error(line, $"not a number: {parts[i]}");
                }
                into.Add(value);
            }
        }

        private static Corner[] ReadFace(string[] parts, int line)
        {
            if (parts.Length != 4) throw Error(line, "a face needs 3 corners");

            var corners = new Corner[3];
            for (int i = 0; i < 3; i++) corners[i] = ReadCorner(parts[i + 1], line);
            return corners;
        }

        // Forms: v, v/vt, v//vn, v/vt/vn.
        private static Corner ReadCorner(string text, int line)
        {
            string[] s = text.Split('/');
            if (s.Length > 3 || s[0].Length == 0) throw Error(line, $"bad corner: {text}");

            return new Corner
            {
                Vertex = ReadIndex(s[0], line),
                TexCoord = s.Length > 1 && s[1].Length > 0 ? ReadIndex(s[1], line) : 0,
                Normal = s.Length > 2 && s[2].Length > 0 ? ReadIndex(s[2], line) : 0,
            };
        }

        private static int ReadIndex(string text, int line)
        {
            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int index) || index < 1)
            {
                throw Error(line, $"bad index: {text}");
            }
            return index;
        }

        private static ObjMesh Build(List<Face> faces, List<double> positions, List<double> texCoords, List<double> normals)
        {
            var vertexOf = new Dictionary<(int, int, int), int>();
            var outPositions = new List<float>();
            var outTexCoords = new List<float>();
            var outNormals = new List<float>();
            var triangles = new List<int>();

            foreach (Face face in faces)
            {
                foreach (Corner c in face.Corners)
                {
                    if (c.Vertex * 3 > positions.Count) throw Error(face.Line, "vertex index out of range");
                    if (c.TexCoord * 2 > texCoords.Count) throw Error(face.Line, "texture index out of range");
                    if (c.Normal * 3 > normals.Count) throw Error(face.Line, "normal index out of range");

                    var key = (c.Vertex, c.TexCoord, c.Normal);
                    if (!vertexOf.TryGetValue(key, out int vertex))
                    {
                        vertex = vertexOf.Count;
                        vertexOf.Add(key, vertex);
                        AddFloats(outPositions, positions, (c.Vertex - 1) * 3, 3);
                        AddFloats(outTexCoords, texCoords, c.TexCoord > 0 ? (c.TexCoord - 1) * 2 : -1, 2);
                        AddFloats(outNormals, normals, c.Normal > 0 ? (c.Normal - 1) * 3 : -1, 3);
                    }
                    triangles.Add(vertex);
                }
            }

            return new ObjMesh(outPositions.ToArray(), outTexCoords.ToArray(), outNormals.ToArray(), triangles.ToArray());
        }

        // Adds count values from the index; a start below 0 (missing index) adds zeros.
        private static void AddFloats(List<float> target, List<double> source, int start, int count)
        {
            for (int i = 0; i < count; i++)
            {
                target.Add(start < 0 ? 0f : (float)source[start + i]);
            }
        }

        private static FormatException Error(int line, string message)
        {
            return new FormatException($"OBJ line {line}: {message}");
        }
    }
}
