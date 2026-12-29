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
Pisa/stage1_close.gz.txt 200030 329778 07531547E1F3D0B4
Lighthouse/stage1.txt 6376 11454 7DA00BC913204317
Lighthouse/stage1_far.txt 2726 4416 ABCEF97371526E70
Lighthouse/stage2.txt 14079 23391 536DA86804F4AD34
Lighthouse/stage2_far.txt 6333 10209 FB0B1E28C5386B19
Lighthouse/stage3.txt 20091 33357 C53AFE3F828C2A6D
Lighthouse/stage3_far.txt 6755 11355 55619DE83CD00C00
Lighthouse/stage4.txt 23610 41400 F76DEE7F14EAF75A
Lighthouse/stage4_far.txt 6402 11406 905E642825774912
Lighthouse/stage4_close.gz.txt 117446 314313 5B51ADFDCA613CE0
Factory/stage1.txt 18613 29901 8FE7F6E8E941FE0C
Factory/stage1_far.txt 6804 10449 3DF0F8F11D842E88
Factory/stage2.txt 27015 44964 8953B52E3C4BCCE2
Factory/stage2_far.txt 6303 9648 0BA5A3051CB72D6B
Factory/stage2_close.gz.txt 170255 281373 11740B32700ACE16
Market/stage1.txt 17947 29790 8715D3A00927F40F
Market/stage1_far.txt 6252 9207 F04106C483FE60A1
Market/stage2.txt 22909 38553 38DDBB151DA2CDD5
Market/stage2_far.txt 4186 6360 3F4F68145C57DF7E
Market/stage2_close.gz.txt 199883 327369 CBE3758CC3DEB14A
Offices/stage1.txt 19618 29814 3017BFCC24129FF6
Offices/stage1_far.txt 6746 10488 3FF684F13C442B3B
Offices/stage2.txt 27048 42918 AD3DA73A6E78F85D
Offices/stage2_far.txt 5620 8766 19F67C7FDF13373B
Offices/stage2_close.gz.txt 234973 328506 3569B51DDC13BDEC
PalmHouse/stage1.txt 19622 29901 DED2F9F84F62BC21
PalmHouse/stage1_far.txt 5837 8808 E7C6A5D7FE6272B5
PalmHouse/stage2.txt 29720 45000 1735522D339937A4
PalmHouse/stage2_far.txt 3927 5853 93B6A2170235C7AC
PalmHouse/stage2_close.gz.txt 167033 259431 E6F6D55464E95A64
Library/stage1.txt 18402 29949 B1BF8F73837A7192
Library/stage1_far.txt 6749 10389 87F00EB72CFB00A3
Library/stage2.txt 26666 44949 99E9945B9B87F5AC
Library/stage2_far.txt 6827 10200 2C6916F39F8CC1A5
Library/stage2_close.gz.txt 182438 326763 518CC294D937F663
Arch/stage1.txt 19818 29886 F6AAF5B3DE0CCF94
Arch/stage1_far.txt 6750 10476 01B729ACBDD718E3
Arch/stage2.txt 26085 45000 153D4BA116558658
Arch/stage2_far.txt 7663 11970 68E665D2B40192E2
Arch/stage2_close.gz.txt 198379 329997 DF12B169D0DE852A
Pyramid/stage1.gz.txt 11602 18426 C4BF8F9A887EBA9A
Pyramid/stage1_far.gz.txt 2767 5292 580DA1E3F207232E
Pyramid/stage2.gz.txt 13376 21084 0B0C1289AF7DE1CB
Pyramid/stage2_far.gz.txt 4473 7722 60B08ACE3026A1AD
Pyramid/stage3.gz.txt 17092 26658 4ACFBCB858924D42
Pyramid/stage3_far.gz.txt 7525 11790 B04FEA84E6D4EAF3
Pyramid/stage4.gz.txt 18717 29934 DD90B6E9296EA1C6
Pyramid/stage4_far.gz.txt 7193 11640 AD22F7D42FC4660E
Pyramid/stage5.gz.txt 7927 15852 4B5966148A7E30B5
Pyramid/stage5_far.gz.txt 2871 5754 276EC587F8D7B687
Pyramid/stage5_close.gz.txt 165556 256641 B027AC4C4713B79B";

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
