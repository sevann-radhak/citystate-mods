using System.IO;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class LadderModelTests
    {
        private static int Triangles(string file) =>
            ObjReader.Read(File.ReadAllText(Path.Combine(PublishedFilesTests.ModFolder(), "Vehicles", "ladder", file))).Triangles.Length / 3;

        [Fact]
        public void The_parts_of_the_ladder_truck_stowed_are_the_whole_body()
        {
            int parts = Triangles("ladder_body.txt") + Triangles("turntable.txt") + Triangles("ladder_base.txt") + Triangles("ladder_tip.txt");
            Assert.Equal(Triangles("body.txt"), parts);
        }

        [Theory]
        [InlineData("ladder_fly1.txt")]
        [InlineData("ladder_fly2.txt")]
        [InlineData("ladder_fly3.txt")]
        [InlineData("ladder_fly4.txt")]
        public void Each_fly_section_can_be_read(string file)
        {
            Assert.True(Triangles(file) > 0);
        }
    }
}
