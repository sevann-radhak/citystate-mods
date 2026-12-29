using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using CityChallenges.Logic;
using Xunit;
using Xunit.Abstractions;

namespace CityChallenges.Tests
{
    /// <summary>The mesh reader on small texts and on the real mesh files of the monuments.</summary>
    public class WonderMeshTests
    {
        private readonly ITestOutputHelper _output;

        public WonderMeshTests(ITestOutputHelper output)
        {
            _output = output;
        }

        // A square of two triangles. Vertex 2/2/1 and 3/3/1 are shared by both faces.
        private const string Square =
            "# square\n" +
            "v 0 0 0\nv 1 0 0\nv 0 1 0\nv 1 1 0\n" +
            "vt 0 0\nvt 1 0\nvt 0 1\nvt 1 1\n" +
            "vn 0 0 1\n" +
            "f 1/1/1 2/2/1 3/3/1\n" +
            "f 3/3/1 2/2/1 4/4/1\n";

        [Fact]
        public void A_small_mesh_with_a_shared_corner_has_four_vertices_and_two_faces()
        {
            MeshData mesh = WonderMesh.ReadText(Square);

            Assert.Equal(4, mesh.VertexCount);
            Assert.Equal(6, mesh.Triangles.Length);
            Assert.Equal(4 * 3, mesh.Positions.Length);
            Assert.Equal(4 * 3, mesh.Normals.Length);
            Assert.Equal(4 * 4, mesh.Tangents.Length);
            Assert.Equal(4 * 2, mesh.Uvs.Length);
        }

        [Fact]
        public void Tangents_are_unit_vectors_at_a_right_angle_to_the_normal()
        {
            MeshData mesh = WonderMesh.ReadText(Square);

            for (int i = 0; i < mesh.VertexCount; i++)
            {
                float[] n = { mesh.Normals[i * 3], mesh.Normals[i * 3 + 1], mesh.Normals[i * 3 + 2] };
                float[] t = { mesh.Tangents[i * 4], mesh.Tangents[i * 4 + 1], mesh.Tangents[i * 4 + 2] };
                Assert.Equal(1f, mesh.Tangents[i * 4 + 3]);
                Assert.InRange(Length(t), 0.99f, 1.01f);
                Assert.InRange(Math.Abs(Dot(n, t)), 0f, 0.01f);
            }
        }

        [Fact]
        public void A_packed_mesh_gives_the_same_mesh_as_the_plain_one()
        {
            byte[] plain = Encoding.UTF8.GetBytes(Square);
            byte[] packed;
            using (var memory = new MemoryStream())
            {
                using (var gzip = new GZipStream(memory, CompressionMode.Compress, leaveOpen: true))
                {
                    gzip.Write(plain, 0, plain.Length);
                }
                packed = memory.ToArray();
            }

            MeshData a = WonderMesh.Read(new MemoryStream(plain), packed: false);
            MeshData b = WonderMesh.Read(new MemoryStream(packed), packed: true);

            Assert.Equal(a.Positions, b.Positions);
            Assert.Equal(a.Normals, b.Normals);
            Assert.Equal(a.Tangents, b.Tangents);
            Assert.Equal(a.Uvs, b.Uvs);
            Assert.Equal(a.Triangles, b.Triangles);
        }

        [Fact]
        public void A_comma_culture_reads_the_same_numbers()
        {
            const string text = "v 0.5 0.25 -1.5\nvt 0.5 0.5\nvn 0 1 0\nf 1/1/1 1/1/1 1/1/1\n";
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("es-ES");
                MeshData mesh = WonderMesh.ReadText(text);
                Assert.Equal(0.5f, mesh.Positions[0]);
                Assert.Equal(0.25f, mesh.Positions[1]);
                Assert.Equal(-1.5f, mesh.Positions[2]);
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Theory]
        [InlineData("v 0 0 0\nvt 0 0\nvn 0 0 1\nf 0/1/1 1/1/1 1/1/1\n", "Line 4")]
        [InlineData("v 0 0 0\nvt 0 0\nvn 0 0 1\nf 1/2/1 1/1/1 1/1/1\n", "Line 4")]
        [InlineData("v 0 0 0\nvt 0 0\nvn 0 0 1\nf 1/1/1 1/1/1 1/1/9\n", "Line 4")]
        [InlineData("v 0 0 0\nvt 0 0\nvn 0 0 1\nf 1/1/1 1/1/1 1/1/1 1/1/1\n", "Line 4")]
        [InlineData("v 0 0 0\nvt 0 0\nvn 0 0 1\nf 1/1/1 1/1/1\n", "Line 4")]
        [InlineData("v 0 0 0\nvt 0 0\nvn 0 0 1\nf 1/1 1/1/1 1/1/1\n", "Line 4")]
        [InlineData("v 0 0 0\nvt 0 0\nvn 0 0 1\nf a/1/1 1/1/1 1/1/1\n", "Line 4")]
        [InlineData("v 0 0\nvt 0 0\nvn 0 0 1\nf 1/1/1 1/1/1 1/1/1\n", "Line 1")]
        [InlineData("v 0 0 x\nvt 0 0\nvn 0 0 1\nf 1/1/1 1/1/1 1/1/1\n", "Line 1")]
        public void A_bad_line_throws_with_its_line_number(string text, string where)
        {
            var error = Assert.Throws<FormatException>(() => WonderMesh.ReadText(text));
            Assert.Contains(where, error.Message);
        }

        [Fact]
        public void The_real_mesh_files_have_the_triangle_counts_of_the_spec_and_unit_normals()
        {
            // Order of the spec: normal, close, far.
            var expected = new (string Folder, string File, int Triangles)[]
            {
                ("Obelisk", "stage1.txt", 10667),
                ("Obelisk", "stage1_close.gz.txt", 95232),
                ("Obelisk", "stage1_far.txt", 204),
                ("Stonehenge", "stage1.txt", 5053),
                ("Stonehenge", "stage1_close.gz.txt", 85036),
                ("Stonehenge", "stage1_far.txt", 1902),
                ("Moai", "stage1.txt", 14894),
                ("Moai", "stage1_close.gz.txt", 108986),
                ("Moai", "stage1_far.txt", 2226),
                ("Pisa", "stage1.txt", 14966),
                ("Pisa", "stage1_close.gz.txt", 109926),
                ("Pisa", "stage1_far.txt", 2232),
                ("Lighthouse", "stage4.txt", 13800),
                ("Lighthouse", "stage4_close.gz.txt", 104771),
                ("Lighthouse", "stage4_far.txt", 3802)
            };

            foreach (var item in expected)
            {
                MeshData mesh = ReadFile(item.Folder, item.File);
                Assert.Equal(item.Triangles, mesh.Triangles.Length / 3);
                AssertFinite(mesh.Positions);
                AssertFinite(mesh.Normals);
                AssertFinite(mesh.Tangents);
                for (int i = 0; i < mesh.VertexCount; i++)
                {
                    float[] n = { mesh.Normals[i * 3], mesh.Normals[i * 3 + 1], mesh.Normals[i * 3 + 2] };
                    float[] t = { mesh.Tangents[i * 4], mesh.Tangents[i * 4 + 1], mesh.Tangents[i * 4 + 2] };
                    Assert.InRange(Length(n), 0.99f, 1.01f);
                    Assert.InRange(Length(t), 0.99f, 1.01f);
                    Assert.InRange(Math.Abs(Dot(n, t)), 0f, 0.01f);
                }
            }
        }

        [Fact]
        public void The_largest_mesh_file_is_read_in_under_five_seconds()
        {
            // The limit is 5 s. A slow PC for a moment may take a second try; up to three reads. The test stops at the first
            // read under the limit, and checks the best time. Each time is written to the output.
            const long LimitMs = 5000;
            long best = long.MaxValue;
            for (int attempt = 1; attempt <= 3 && best >= LimitMs; attempt++)
            {
                var watch = Stopwatch.StartNew();
                MeshData mesh = ReadFile("Lighthouse", "stage4_close.gz.txt");
                watch.Stop();

                _output.WriteLine("Read " + attempt + ": largest close mesh (Lighthouse, " + mesh.Triangles.Length / 3 + " triangles): " + watch.ElapsedMilliseconds + " ms");
                best = Math.Min(best, watch.ElapsedMilliseconds);
            }

            Assert.True(best < LimitMs, "Best of three reads: " + best + " ms (limit " + LimitMs + " ms)");
        }

        [Fact]
        public void No_wonder_file_is_over_3_MB_and_no_folder_is_over_8_MB()
        {
            string root = WonderFolder();
            foreach (string folder in Directory.GetDirectories(root))
            {
                long total = 0;
                foreach (string file in Directory.GetFiles(folder))
                {
                    // Only the files the game reads are deployed: the sources (albedo.jpg, mask.png) stay in the repository.
                    string name = Path.GetFileName(file);
                    bool deployed = name.StartsWith("stage", StringComparison.Ordinal) || name.StartsWith("inside", StringComparison.Ordinal)
                        || name.EndsWith(".dxt1.gz.txt", StringComparison.Ordinal) || name.EndsWith(".dxt5.gz.txt", StringComparison.Ordinal);
                    if (!deployed) continue;
                    long size = new FileInfo(file).Length;
                    Assert.True(size <= 3L * 1024 * 1024, Path.GetFileName(file) + " is " + size + " bytes");
                    total += size;
                }
                Assert.True(total <= 8L * 1024 * 1024, Path.GetFileName(folder) + " is " + total + " bytes");
            }
        }

        internal static string WonderFolder()
        {
            return Path.Combine(AppContext.BaseDirectory, "Wonders");
        }

        private static MeshData ReadFile(string folder, string file)
        {
            string path = Path.Combine(WonderFolder(), folder, file);
            using (Stream stream = File.OpenRead(path))
            {
                return WonderMesh.Read(stream, packed: file.EndsWith(".gz.txt", StringComparison.Ordinal));
            }
        }

        private static void AssertFinite(float[] values)
        {
            foreach (float value in values)
            {
                Assert.False(float.IsNaN(value));
                Assert.False(float.IsInfinity(value));
            }
        }

        private static float Length(float[] v)
        {
            return (float)Math.Sqrt(Dot(v, v));
        }

        private static float Dot(float[] a, float[] b)
        {
            return a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        }
    }
}
