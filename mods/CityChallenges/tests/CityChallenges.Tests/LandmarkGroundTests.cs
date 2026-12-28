using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>Which tiles a real landmark may use, and how far its model goes up.</summary>
    public class LandmarkGroundTests
    {
        [Fact]
        public void Each_tile_type_follows_the_rule()
        {
            Assert.False(LandmarkRules.Usable(false, 0, 0));
            Assert.True(LandmarkRules.Usable(true, 0, 5));
            Assert.False(LandmarkRules.Usable(true, 1, 0));
            Assert.False(LandmarkRules.Usable(true, 2, 0));
            Assert.True(LandmarkRules.Usable(true, 3, 0));
            Assert.True(LandmarkRules.Usable(true, 7, -0.5));
        }

        [Theory]
        [InlineData(-1.0, true)]
        [InlineData(0.85, true)]
        [InlineData(-1.01, false)]
        [InlineData(0.851, false)]
        public void Other_tiles_limit_the_ground_at_minus_1_0_and_0_85(double ground, bool expected)
        {
            Assert.Equal(expected, LandmarkRules.Usable(true, 4, ground));
        }

        [Theory]
        [InlineData(0.0, 0.0)]
        [InlineData(0.25, 0.0)]
        [InlineData(0.84, 0.59)]
        [InlineData(1.5, 0.6)]
        public void The_lift_is_the_ground_minus_025_from_0_to_0_6(double ground, double expected)
        {
            Assert.Equal(expected, LandmarkRules.Lift(ground), 6);
        }
    }
}
