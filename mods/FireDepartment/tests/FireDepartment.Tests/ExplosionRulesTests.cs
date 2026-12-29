using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class ExplosionRulesTests
    {
        [Theory]
        [InlineData(-1.0, 1.0)]
        [InlineData(0.0, 3.0)]
        [InlineData(0.15, 3.0)]
        [InlineData(0.3, 3.0)]
        [InlineData(0.5, 2.0)]
        [InlineData(0.7, 1.0)]
        [InlineData(1.0, 1.0)]
        [InlineData(double.NaN, 1.0)]
        public void Flash_follows_the_rule(double seconds, double expected)
        {
            Assert.Equal(expected, ExplosionRules.Flash(seconds), 9);
        }

        [Fact]
        public void Flash_is_continuous_at_the_end_of_the_peak()
        {
            Assert.Equal(ExplosionRules.Flash(0.2999999), ExplosionRules.Flash(0.3000001), 3);
        }

        [Theory]
        [InlineData(0.0, 0.0)]
        [InlineData(340.0, 1.0)]
        [InlineData(680.0, 2.0)]
        [InlineData(5000.0, 2.0)]
        [InlineData(double.NaN, 0.0)]
        [InlineData(double.PositiveInfinity, 0.0)]
        [InlineData(-5.0, 0.0)]
        public void Sound_delay_is_the_travel_time_at_most_two_seconds(double metres, double expected)
        {
            Assert.Equal(expected, ExplosionRules.SoundDelay(metres), 9);
        }

        [Theory]
        [InlineData(ExplosionSize.Small, 0.5)]
        [InlineData(ExplosionSize.Medium, 0.7)]
        [InlineData(ExplosionSize.Large, 0.9)]
        public void Sound_volume_by_size(ExplosionSize size, double expected)
        {
            Assert.Equal(expected, ExplosionRules.SoundVolume(size), 9);
        }
    }
}
