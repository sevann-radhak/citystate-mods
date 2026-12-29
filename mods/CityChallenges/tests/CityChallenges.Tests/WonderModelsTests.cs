using System;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The table of the monument models: rows, files, slab, base and the box rules.</summary>
    public class WonderModelsTests
    {
        private static WonderCatalog RealCatalog()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json")));
        }

        [Fact]
        public void The_palm_house_and_the_arch_have_no_flat_face_below_0_29_metres_in_any_stage()
        {
            foreach (string folder in new[] { "PalmHouse", "Arch" })
            {
                MonumentModel row = MonumentModel.Find(folder == "Arch" ? "arch" : "palmhouse");
                string dir = Path.Combine(WonderMeshTests.WonderFolder(), row.Folder);
                for (int stage = 1; stage <= row.Stages; stage++)
                {
                    foreach (string file in row.StageFiles(stage))
                    {
                        if (file.Contains("close")) continue;
                        MeshData mesh;
                        using (Stream stream = File.OpenRead(Path.Combine(dir, file)))
                        {
                            mesh = WonderMesh.Read(stream, packed: file.EndsWith(".gz.txt", StringComparison.Ordinal));
                        }
                        for (int t = 0; t < mesh.Triangles.Length; t += 3)
                        {
                            float a = mesh.Positions[mesh.Triangles[t] * 3 + 1];
                            float b = mesh.Positions[mesh.Triangles[t + 1] * 3 + 1];
                            float c = mesh.Positions[mesh.Triangles[t + 2] * 3 + 1];
                            float low = Math.Min(a, Math.Min(b, c));
                            float high = Math.Max(a, Math.Max(b, c));
                            if (high - low <= 0.01f) Assert.False(high < 0.29f, row.Id + " " + file + " flat face below 0.29 at " + high);
                        }
                    }
                }
            }
        }

        [Fact]
        public void Each_catalog_id_has_a_row_and_a_slab_exactly_when_it_is_not_a_real_landmark()
        {
            foreach (WonderDefinition wonder in RealCatalog().Wonders)
            {
                MonumentModel row = MonumentModel.Find(wonder.Id);
                Assert.NotNull(row);
                Assert.Equal(!wonder.IsReal, row.OnSlab);
            }
        }

        [Fact]
        public void Each_wonder_of_the_real_file_has_a_model_row_and_its_files()
        {
            WonderCatalog catalog = RealCatalog();

            foreach (WonderDefinition wonder in catalog.Wonders)
            {
                MonumentModel row = MonumentModel.Find(wonder.Id);
                Assert.NotNull(row);
                Assert.Equal(wonder.StageCount, row.Stages);

                string folder = Path.Combine(WonderMeshTests.WonderFolder(), row.Folder);
                for (int stage = 1; stage <= row.Stages; stage++)
                {
                    foreach (string file in row.StageFiles(stage))
                    {
                        Assert.True(File.Exists(Path.Combine(folder, file)), "Missing " + row.Folder + "/" + file);
                    }
                }
                Assert.True(File.Exists(Path.Combine(folder, "albedo.jpg")));
                Assert.True(File.Exists(Path.Combine(folder, "mask.png")));
            }
        }

        [Fact]
        public void The_files_that_are_not_for_the_deploy_are_not_in_the_folders()
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                string folder = Path.Combine(WonderMeshTests.WonderFolder(), row.Folder);
                Assert.False(File.Exists(Path.Combine(folder, "anchor.txt")));
                Assert.False(File.Exists(Path.Combine(folder, "normal.jpg")));
            }
        }

        [Fact]
        public void Find_gives_null_for_an_unknown_id()
        {
            Assert.Null(MonumentModel.Find("moonbase"));
            Assert.Equal("Lighthouse", MonumentModel.Find("lighthouse").Folder);
        }

        [Fact]
        public void A_visible_slab_is_a_box_of_24_vertices_with_its_bounds_and_height()
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                MeshData slab = row.SlabMesh(visible: true);

                Assert.Equal(24, slab.VertexCount);
                Assert.Equal(12, slab.Triangles.Length / 3);
                Assert.Equal(row.MinX, slab.Positions.Where((_, i) => i % 3 == 0).Min());
                Assert.Equal(row.MaxX, slab.Positions.Where((_, i) => i % 3 == 0).Max());
                Assert.Equal(row.MinZ, slab.Positions.Where((_, i) => i % 3 == 2).Min());
                Assert.Equal(row.MaxZ, slab.Positions.Where((_, i) => i % 3 == 2).Max());
                Assert.Equal(0f, slab.Positions.Where((_, i) => i % 3 == 1).Min());
                Assert.Equal(0.3f, slab.Positions.Where((_, i) => i % 3 == 1).Max());
                Assert.True(TotalArea(slab) > 0);
            }
        }

        [Fact]
        public void A_visible_slab_faces_outward()
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                MeshData slab = row.SlabMesh(visible: true);
                for (int t = 0; t < slab.Triangles.Length; t += 3)
                {
                    float[] normal = Normal(slab, slab.Triangles[t]);
                    float[] cross = Cross(Sub(Corner(slab, t + 1), Corner(slab, t)), Sub(Corner(slab, t + 2), Corner(slab, t)));
                    Assert.True(Dot(cross, normal) > 0, row.Id + " triangle " + (t / 3) + " faces inward");
                }
            }
        }

        [Fact]
        public void A_slab_that_is_not_visible_keeps_its_24_vertices_and_has_no_area()
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                MeshData visible = row.SlabMesh(visible: true);
                MeshData hidden = row.SlabMesh(visible: false);

                Assert.Equal(24, hidden.VertexCount);
                Assert.Equal(visible.Positions, hidden.Positions);
                Assert.Equal(0.0, TotalArea(hidden), 9);
            }
        }

        [Fact]
        public void The_base_has_its_top_at_0_25_and_stays_inside_the_slab()
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                MeshData mesh = row.BaseMesh();

                Assert.Equal(0.25f, mesh.Positions.Where((_, i) => i % 3 == 1).Max());
                Assert.Equal(MonumentModel.FootBottom, mesh.Positions.Where((_, i) => i % 3 == 1).Min());
                Assert.True(mesh.Positions.Where((_, i) => i % 3 == 0).Min() >= row.MinX);
                Assert.True(mesh.Positions.Where((_, i) => i % 3 == 0).Max() <= row.MaxX);
                Assert.True(mesh.Positions.Where((_, i) => i % 3 == 2).Min() >= row.MinZ);
                Assert.True(mesh.Positions.Where((_, i) => i % 3 == 2).Max() <= row.MaxZ);
            }
        }

        [Fact]
        public void The_lowest_point_is_0_25_for_the_four_old_monuments_on_the_slab_and_0_for_the_lighthouse_and_the_landmarks()
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                string folder = Path.Combine(WonderMeshTests.WonderFolder(), row.Folder);
                float floor = row.Id == "obelisk" || row.Id == "stonehenge" || row.Id == "moai" || row.Id == "pisa" ? 0.25f : 0f;
                for (int stage = 1; stage <= row.Stages; stage++)
                {
                    foreach (string file in row.StageFiles(stage))
                    {
                        if (file.Contains("close")) continue;
                        MeshData mesh;
                        using (Stream stream = File.OpenRead(Path.Combine(folder, file)))
                        {
                            mesh = WonderMesh.Read(stream, packed: file.EndsWith(".gz.txt", StringComparison.Ordinal));
                        }
                        Assert.True(mesh.Positions.Where((_, i) => i % 3 == 1).Min() >= floor - 0.0001f, row.Id + " " + file + " min " + mesh.Positions.Where((_, i) => i % 3 == 1).Min());
                    }
                }
            }
        }

        [Fact]
        public void Only_the_lighthouse_has_four_stages_and_fires_at_the_last_stage_are_listed()
        {
            Assert.Equal(1, MonumentModel.Find("obelisk").Stages);
            Assert.Equal(1, MonumentModel.Find("stonehenge").Stages);
            Assert.Equal(1, MonumentModel.Find("moai").Stages);
            Assert.Equal(1, MonumentModel.Find("pisa").Stages);
            Assert.Empty(MonumentModel.Find("moai").Fires);
            Assert.Empty(MonumentModel.Find("pisa").Fires);
            Assert.Equal(4, MonumentModel.Find("lighthouse").Stages);
            Assert.Equal(4, MonumentModel.Find("obelisk").Fires.Length);
            Assert.Empty(MonumentModel.Find("stonehenge").Fires);
            Assert.Equal(5, MonumentModel.Find("lighthouse").Fires.Length);
            Assert.Equal(1, MonumentModel.Find("lighthouse").Fires.Count(f => f.Large));
        }

        private static float TotalArea(MeshData mesh)
        {
            float area = 0f;
            for (int t = 0; t < mesh.Triangles.Length; t += 3)
            {
                float[] c = Cross(Sub(Corner(mesh, t + 1), Corner(mesh, t)), Sub(Corner(mesh, t + 2), Corner(mesh, t)));
                area += (float)Math.Sqrt(Dot(c, c)) / 2f;
            }
            return area;
        }

        private static float[] Corner(MeshData mesh, int index)
        {
            int v = mesh.Triangles[index];
            return new[] { mesh.Positions[v * 3], mesh.Positions[v * 3 + 1], mesh.Positions[v * 3 + 2] };
        }

        private static float[] Normal(MeshData mesh, int vertex)
        {
            return new[] { mesh.Normals[vertex * 3], mesh.Normals[vertex * 3 + 1], mesh.Normals[vertex * 3 + 2] };
        }

        private static float[] Sub(float[] a, float[] b)
        {
            return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        }

        private static float[] Cross(float[] a, float[] b)
        {
            return new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        }

        private static float Dot(float[] a, float[] b)
        {
            return a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        }
    }
}
