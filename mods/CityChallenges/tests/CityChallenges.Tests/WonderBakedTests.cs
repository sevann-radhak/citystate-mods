using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The baked pictures, the foot of the base and the sizes of the deployed files.</summary>
    public class WonderBakedTests
    {
        [Fact]
        public void The_expected_lengths_match_the_mip_chains_of_the_three_pictures()
        {
            Assert.Equal(2796216L, BakedPicture.ExpectedBytes(BakedPicture.AlbedoSize, dxt5: false));
            Assert.Equal(1398128L, BakedPicture.ExpectedBytes(BakedPicture.MaskSize, dxt5: true));
            Assert.Equal(174776L, BakedPicture.ExpectedBytes(BakedPicture.FootSize, dxt5: false));
        }

        [Fact]
        public void A_tiny_picture_still_has_one_block_for_each_level()
        {
            // 1 x 1 has one block. 4 x 4 has one block at 4, 2 and 1: three blocks of 8 bytes.
            Assert.Equal(8L, BakedPicture.ExpectedBytes(1, dxt5: false));
            Assert.Equal(24L, BakedPicture.ExpectedBytes(4, dxt5: false));
        }
        [Fact]
        public void The_baked_files_unpack_to_the_expected_lengths()
        {
            string root = WonderMeshTests.WonderFolder();
            foreach (MonumentModel row in MonumentModel.All)
            {
                string folder = Path.Combine(root, row.Folder);
                AssertUnpacks(Path.Combine(folder, "albedo.dxt1.gz.txt"), BakedPicture.ExpectedBytes(BakedPicture.AlbedoSize, false));
                AssertUnpacks(Path.Combine(folder, "mask.dxt5.gz.txt"), BakedPicture.ExpectedBytes(BakedPicture.MaskSize, true));
                AssertUnpacks(Path.Combine(folder, "foot.dxt1.gz.txt"), BakedPicture.ExpectedBytes(BakedPicture.FootSize, false));
            }
        }

        private static void AssertUnpacks(string file, long expected)
        {
            long total = 0;
            using (var gzip = new GZipStream(File.OpenRead(file), CompressionMode.Decompress))
            {
                var buffer = new byte[64 * 1024];
                int read;
                while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0) total += read;
            }
            Assert.True(expected == total, Path.GetFileName(file) + " unpacks to " + total + " bytes, expected " + expected);
        }

        [Fact]
        public void The_base_sides_use_metres_divided_by_4_and_the_foot_goes_down_to_minus_3()
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                MeshData mesh = row.BaseMesh();
                int count = mesh.VertexCount;
                Assert.Equal(-3.0f, mesh.Positions.Where((_, i) => i % 3 == 1).Min());

                for (int v = 0; v < count; v++)
                {
                    float x = mesh.Positions[v * 3], y = mesh.Positions[v * 3 + 1], z = mesh.Positions[v * 3 + 2];
                    float nx = mesh.Normals[v * 3], ny = mesh.Normals[v * 3 + 1], nz = mesh.Normals[v * 3 + 2];
                    float u = mesh.Uvs[v * 2], w = mesh.Uvs[v * 2 + 1];

                    if (Math.Abs(nx) > 0.5f)
                    {
                        AssertNear(z / MonumentModel.FootMetres, u, row.Id);
                        AssertNear(y / MonumentModel.FootMetres, w, row.Id);
                    }
                    else if (Math.Abs(nz) > 0.5f)
                    {
                        AssertNear(x / MonumentModel.FootMetres, u, row.Id);
                        AssertNear(y / MonumentModel.FootMetres, w, row.Id);
                    }
                    else
                    {
                        AssertNear(x / MonumentModel.FootMetres, u, row.Id);
                        AssertNear(z / MonumentModel.FootMetres, w, row.Id);
                    }
                }
            }
        }

        private static void AssertNear(float expected, float actual, string id)
        {
            Assert.True(Math.Abs(expected - actual) < 0.0001f, id + ": expected " + expected + " got " + actual);
        }
    }
}
