using System;
using System.Collections.Generic;
using System.IO;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The near mesh is divided into parts of at most 40,000 points, with the same triangles in the same order.</summary>
    public class MeshPartsTests
    {
        [Fact]
        public void Near_mesh_of_every_monument_splits_into_exact_parts()
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                MeshData mesh = ReadClose(row);
                List<MeshData> parts = MeshParts.Split(mesh, MeshParts.MaxPoints);
                AssertExact(mesh, parts, MeshParts.MaxPoints, row.Id);
            }
        }

        [Fact]
        public void Limit_is_40000_points()
        {
            Assert.Equal(40000, MeshParts.MaxPoints);
        }

        [Fact]
        public void Mesh_with_exactly_the_limit_is_one_part_and_the_same_object()
        {
            MeshData mesh = Strip(7);
            List<MeshData> parts = MeshParts.Split(mesh, 7);
            Assert.Single(parts);
            Assert.Same(mesh, parts[0]);
        }

        [Fact]
        public void One_point_more_than_the_limit_gives_two_parts()
        {
            MeshData mesh = Disjoint(2);
            Assert.Equal(6, mesh.VertexCount);
            Assert.Single(MeshParts.Split(mesh, 6));

            List<MeshData> parts = MeshParts.Split(mesh, 5);
            Assert.Equal(2, parts.Count);
            AssertExact(mesh, parts, 5, "disjoint");
        }

        [Fact]
        public void Shared_points_are_copied_into_both_parts()
        {
            MeshData mesh = Strip(10);
            List<MeshData> parts = MeshParts.Split(mesh, 4);
            Assert.True(parts.Count > 1);
            AssertExact(mesh, parts, 4, "strip");
        }

        [Fact]
        public void Empty_mesh_gives_no_exception_and_at_most_one_part()
        {
            var empty = new MeshData
            {
                Positions = new float[0],
                Normals = new float[0],
                Tangents = new float[0],
                Uvs = new float[0],
                Triangles = new int[0]
            };
            List<MeshData> parts = MeshParts.Split(empty, MeshParts.MaxPoints);
            Assert.True(parts.Count <= 1);
            foreach (MeshData part in parts) Assert.Equal(0, part.VertexCount);
        }

        [Fact]
        public void Limit_below_three_is_an_error()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => MeshParts.Split(Strip(5), 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => MeshParts.Split(Strip(5), 0));
        }

        /// <summary>The near mesh of a monument, read as the game reads it.</summary>
        private static MeshData ReadClose(MonumentModel row)
        {
            string file = "stage" + row.Stages + "_close.gz.txt";
            string path = Path.Combine(WonderMeshTests.WonderFolder(), row.Folder, file);
            using (Stream stream = File.OpenRead(path))
            {
                return WonderMesh.Read(stream, true);
            }
        }

        /// <summary>Checks that the parts hold the same triangles in order, with the same attributes, and that the rules hold.</summary>
        private static void AssertExact(MeshData mesh, List<MeshData> parts, int limit, string name)
        {
            int triangle = 0;
            foreach (MeshData part in parts)
            {
                Assert.True(part.VertexCount <= limit, name + ": a part has " + part.VertexCount + " points.");
                Assert.Equal(0, part.Triangles.Length % 3);
                var used = new bool[part.VertexCount];
                for (int k = 0; k < part.Triangles.Length; k += 3)
                {
                    for (int corner = 0; corner < 3; corner++)
                    {
                        int local = part.Triangles[k + corner];
                        Assert.InRange(local, 0, part.VertexCount - 1);
                        used[local] = true;
                        int source = mesh.Triangles[triangle * 3 + corner];
                        for (int c = 0; c < 3; c++) Assert.Equal(mesh.Positions[source * 3 + c], part.Positions[local * 3 + c]);
                        for (int c = 0; c < 3; c++) Assert.Equal(mesh.Normals[source * 3 + c], part.Normals[local * 3 + c]);
                        for (int c = 0; c < 4; c++) Assert.Equal(mesh.Tangents[source * 4 + c], part.Tangents[local * 4 + c]);
                        for (int c = 0; c < 2; c++) Assert.Equal(mesh.Uvs[source * 2 + c], part.Uvs[local * 2 + c]);
                    }
                    triangle++;
                }
                foreach (bool u in used) Assert.True(u, name + ": a part has a point that no triangle uses.");
            }
            Assert.Equal(mesh.Triangles.Length / 3, triangle);
        }

        /// <summary>A strip of triangles (i, i+1, i+2): each point is shared by up to three triangles.</summary>
        private static MeshData Strip(int points)
        {
            var triangles = new List<int>();
            for (int i = 0; i + 2 < points; i++)
            {
                triangles.Add(i);
                triangles.Add(i + 1);
                triangles.Add(i + 2);
            }
            return Build(points, triangles.ToArray());
        }

        /// <summary>Disjoint triangles: each has three points of its own.</summary>
        private static MeshData Disjoint(int triangles)
        {
            var list = new int[triangles * 3];
            for (int i = 0; i < list.Length; i++) list[i] = i;
            return Build(triangles * 3, list);
        }

        private static MeshData Build(int points, int[] triangles)
        {
            var mesh = new MeshData
            {
                Positions = new float[points * 3],
                Normals = new float[points * 3],
                Tangents = new float[points * 4],
                Uvs = new float[points * 2],
                Triangles = triangles
            };
            for (int i = 0; i < points; i++)
            {
                mesh.Positions[i * 3] = i;
                mesh.Positions[i * 3 + 1] = i * 0.5f;
                mesh.Positions[i * 3 + 2] = -i;
                mesh.Normals[i * 3 + 1] = 1f;
                mesh.Tangents[i * 4] = 1f;
                mesh.Tangents[i * 4 + 3] = 1f;
                mesh.Uvs[i * 2] = i;
                mesh.Uvs[i * 2 + 1] = i * 2f;
            }
            return mesh;
        }
    }
}
