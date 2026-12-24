using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class DarknessTests
    {
        private const double NightBegins = 17.4; // Sun.maxHour of the game

        [Theory]
        [InlineData(8.0, 0.0)]
        [InlineData(13.5, 0.0)]
        [InlineData(16.0, 0.0)]
        [InlineData(16.7, 0.5)]
        [InlineData(17.4, 1.0)]
        [InlineData(20.0, 1.0)]
        [InlineData(23.99, 1.0)]
        [InlineData(0.0, 1.0)]
        [InlineData(3.0, 1.0)]
        [InlineData(6.6, 1.0)]
        [InlineData(7.3, 0.5)]
        public void Dusk_FromTheAfternoonToTheMorning(double hour, double dark)
        {
            Assert.Equal(dark, Darkness.Dusk(hour, NightBegins), 6);
        }

        [Theory]
        [InlineData(12.0, 0.0)]
        [InlineData(17.4, 0.0)]
        [InlineData(17.6, 0.5)]
        [InlineData(17.8, 1.0)]
        [InlineData(22.0, 1.0)]
        [InlineData(0.0, 1.0)]
        [InlineData(6.2, 1.0)]
        [InlineData(6.4, 0.5)]
        [InlineData(6.6, 0.0)]
        public void Night_WhenTheLastLightOfTheSunIsGone(double hour, double dark)
        {
            Assert.Equal(dark, Darkness.Night(hour, NightBegins), 6);
        }

        [Fact]
        public void WholeDay_NoJump()
        {
            const double step = 0.01;
            double dusk = Darkness.Dusk(0.0, NightBegins), night = Darkness.Night(0.0, NightBegins);
            for (double hour = step; hour <= 24.0 + step; hour += step)
            {
                double nextDusk = Darkness.Dusk(hour % 24.0, NightBegins), nextNight = Darkness.Night(hour % 24.0, NightBegins);
                Assert.InRange(nextDusk - dusk, -0.03, 0.03);
                Assert.InRange(nextNight - night, -0.03, 0.03);
                dusk = nextDusk;
                night = nextNight;
            }
        }

        [Theory]
        [InlineData(16.0)]
        [InlineData(15.0)]
        public void NightBeginsBeforeDusk_StillANumber(double nightBegins)
        {
            Assert.Equal(0.0, Darkness.Dusk(13.0, nightBegins));
            Assert.Equal(1.0, Darkness.Dusk(16.5, nightBegins));
            Assert.Equal(1.0, Darkness.Dusk(2.0, nightBegins));
        }
    }
}
