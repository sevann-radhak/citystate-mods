using System.Linq;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The lamps by night: how many each model has, and that each one stands inside its model's box.</summary>
    public class LampsTests
    {
        [Theory]
        [InlineData("factory", 3)]
        [InlineData("market", 3)]
        [InlineData("offices", 2)]
        [InlineData("library", 3)]
        [InlineData("palmhouse", 2)]
        [InlineData("arch", 2)]
        public void Each_new_landmark_has_its_lamps(string id, int count)
        {
            Assert.Equal(count, MonumentModel.Find(id).Lamps.Length);
        }

        [Theory]
        [InlineData("obelisk")]
        [InlineData("stonehenge")]
        [InlineData("moai")]
        [InlineData("pisa")]
        [InlineData("lighthouse")]
        public void The_old_five_have_no_lamps(string id)
        {
            Assert.Empty(MonumentModel.Find(id).Lamps);
        }

        [Fact]
        public void Each_lamp_is_inside_the_box_of_its_model_with_1_m_of_margin()
        {
            foreach (MonumentModel row in MonumentModel.All.Where(r => r.Lamps.Length > 0))
            {
                foreach (LampSpot lamp in row.Lamps)
                {
                    Assert.True(lamp.X >= row.MinX - 1f && lamp.X <= row.MaxX + 1f, row.Id + ": x outside the box");
                    Assert.True(lamp.Z >= row.MinZ - 1f && lamp.Z <= row.MaxZ + 1f, row.Id + ": z outside the box");
                    Assert.True(lamp.Y >= 0f && lamp.Y <= row.Height + 1f, row.Id + ": y outside the box");
                }
            }
        }
    }
}
