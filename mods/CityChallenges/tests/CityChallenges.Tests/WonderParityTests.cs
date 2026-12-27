using System;
using System.Collections.Generic;
using System.IO;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The reader gives the same mesh as before the allocation changes: a hash of every mesh file of the monuments.</summary>
    public class WonderParityTests
    {
        private const string Expected = @"Obelisk/stage1.txt 19810 32001 E628F75BA40B87EA
Obelisk/stage1_far.txt 396 612 9034F8A5B2A1DC27
Obelisk/stage1_close.gz.txt 176652 285696 91545E075DF143D6
Stonehenge/stage1.txt 13484 15159 0BC25381D96B1200
Stonehenge/stage1_far.txt 5241 5706 B5035A415D2839BF
Stonehenge/stage1_close.gz.txt 116806 255108 AA64047A010D6FD7
Moai/stage1.txt 15483 44682 52E2DACDE91B7A69
Moai/stage1_far.txt 2540 6678 0B085121E0E4492F
Moai/stage1_close.gz.txt 133445 326958 C896F5003E071ECA
Pisa/stage1.txt 26447 44898 61E28ABA4E9EC179
Pisa/stage1_far.txt 4453 6696 2CEE40D464F95034
Pisa/stage1_close.gz.txt 206469 329142 86A0BBB59D835336
Lighthouse/stage1.txt 6376 11454 7DA00BC913204317
Lighthouse/stage1_far.txt 2726 4416 ABCEF97371526E70
Lighthouse/stage2.txt 14079 23391 536DA86804F4AD34
Lighthouse/stage2_far.txt 6333 10209 FB0B1E28C5386B19
Lighthouse/stage3.txt 20091 33357 C53AFE3F828C2A6D
Lighthouse/stage3_far.txt 6755 11355 55619DE83CD00C00
Lighthouse/stage4.txt 23610 41400 F76DEE7F14EAF75A
Lighthouse/stage4_far.txt 6402 11406 905E642825774912
Lighthouse/stage4_close.gz.txt 117446 314313 5B51ADFDCA613CE0";

        [Fact]
        public void Every_mesh_file_of_the_monuments_reads_to_the_same_mesh()
        {
            var lines = new List<string>();
            foreach (MonumentModel row in MonumentModel.All)
            {
                string folder = Path.Combine(WonderMeshTests.WonderFolder(), row.Folder);
                for (int stage = 1; stage <= row.Stages; stage++)
                {
                    foreach (string file in row.StageFiles(stage))
                    {
                        MeshData mesh;
                        using (Stream stream = File.OpenRead(Path.Combine(folder, file)))
                        {
                            mesh = WonderMesh.Read(stream, file.EndsWith(".gz.txt", StringComparison.Ordinal));
                        }
                        lines.Add(row.Folder + "/" + file + " " + Hash(mesh));
                    }
                }
            }

            string actual = string.Join("\n", lines);
            string dump = Path.Combine(Path.GetTempPath(), "cc-parity-dump.txt");
            File.WriteAllText(dump, actual);
            Assert.Equal(Expected, actual);
        }

        private static string Hash(MeshData mesh)
        {
            ulong h = 1469598103934665603UL;
            foreach (float f in mesh.Positions) h = Mix(h, (uint)BitConverter.SingleToInt32Bits(f));
            foreach (float f in mesh.Normals) h = Mix(h, (uint)BitConverter.SingleToInt32Bits(f));
            foreach (float f in mesh.Tangents) h = Mix(h, (uint)BitConverter.SingleToInt32Bits(f));
            foreach (float f in mesh.Uvs) h = Mix(h, (uint)BitConverter.SingleToInt32Bits(f));
            foreach (int i in mesh.Triangles) h = Mix(h, (uint)i);
            return mesh.VertexCount + " " + mesh.Triangles.Length + " " + h.ToString("X16");
        }

        private static ulong Mix(ulong h, uint value)
        {
            h ^= value;
            return h * 1099511628211UL;
        }
    }
}
