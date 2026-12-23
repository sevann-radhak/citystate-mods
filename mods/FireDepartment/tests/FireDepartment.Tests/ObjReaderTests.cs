using System;
using System.Globalization;
using System.Threading;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class ObjReaderTests
    {
        private const string Square = @"# square
v 0 0 0
v 1 0 0
v 0 1 0
v 1 1 0
vt 0 0
vt 1 0
vn 0 0 1
f 1/1/1 2/2/1 3/1/1
f 2/2/1 4/2/1 3/1/1
";

        [Fact]
        public void A_good_file_gives_one_vertex_per_combination_and_the_triangles()
        {
            ObjMesh mesh = ObjReader.Read(Square);

            Assert.Equal(12, mesh.Positions.Length);
            Assert.Equal(8, mesh.TexCoords.Length);
            Assert.Equal(12, mesh.Normals.Length);
            Assert.Equal(new[] { 0, 1, 2, 1, 3, 2 }, mesh.Triangles);

            // Vertex 1 is "2/2/1": position (1, 0, 0), texture (1, 0), normal (0, 0, 1).
            Assert.Equal(1f, mesh.Positions[3]);
            Assert.Equal(0f, mesh.Positions[4]);
            Assert.Equal(1f, mesh.TexCoords[2]);
            Assert.Equal(1f, mesh.Normals[5]);
        }

        [Fact]
        public void Corners_without_texture_and_normal_get_zeros()
        {
            ObjMesh mesh = ObjReader.Read("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n");

            Assert.Equal(new[] { 0, 1, 2 }, mesh.Triangles);
            Assert.Equal(new float[6], mesh.TexCoords);
            Assert.Equal(new float[9], mesh.Normals);
        }

        [Fact]
        public void A_wrong_line_is_an_error_with_its_line_number()
        {
            var error = Assert.Throws<FormatException>(() => ObjReader.Read("# head\nv 1 2\n"));
            Assert.Contains("line 2", error.Message);
        }

        [Fact]
        public void A_bad_number_is_an_error_with_its_line_number()
        {
            var error = Assert.Throws<FormatException>(() => ObjReader.Read("v 0 0 0\nv 0 x 0\n"));
            Assert.Contains("line 2", error.Message);
        }

        [Fact]
        public void A_face_with_4_corners_is_an_error()
        {
            string text = "v 0 0 0\nv 1 0 0\nv 0 1 0\nv 1 1 0\nf 1 2 3 4\n";
            var error = Assert.Throws<FormatException>(() => ObjReader.Read(text));
            Assert.Contains("line 5", error.Message);
        }

        [Fact]
        public void A_face_index_outside_the_vertices_is_an_error()
        {
            var error = Assert.Throws<FormatException>(() => ObjReader.Read("v 0 0 0\nv 1 0 0\nf 1 2 3\n"));
            Assert.Contains("line 3", error.Message);
        }

        [Fact]
        public void Numbers_are_read_the_same_with_a_comma_decimal_sign_on_the_system()
        {
            const string text = "v 0.5 1.25 -2\nv 0 0 0\nv 0 0 1\nf 1 2 3\n";
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                ObjMesh mesh = ObjReader.Read(text);
                Assert.Equal(0.5f, mesh.Positions[0]);
                Assert.Equal(1.25f, mesh.Positions[1]);
                Assert.Equal(-2f, mesh.Positions[2]);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }
}
