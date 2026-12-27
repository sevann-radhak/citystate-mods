using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class AlarmLampTests
    {
        [Fact]
        public void The_lamp_lasts_10_seconds_and_flashes()
        {
            Assert.False(AlarmLamp.Over(9.9));
            Assert.True(AlarmLamp.Over(10.0));
            Assert.True(AlarmLamp.Lit(0.1));
            Assert.False(AlarmLamp.Lit(0.4));
            Assert.True(AlarmLamp.Lit(0.7));
        }

        [Fact]
        public void The_lamp_is_above_the_door_just_before_the_wall()
        {
            // The street is toward +x. A truck of 9 m with 3 m of nose outside: its middle is 1.5 m inside the wall at x = 0.
            RoadPoint at = AlarmLamp.PlaceOf(new RoadPoint(-1.5, 10.0, 4.0), new RoadPoint(1.0, 0.0, 0.0), 9.0);
            Assert.Equal(AlarmLamp.BeforeWall, at.X, 6);
            Assert.Equal(10.0 + AlarmLamp.Height, at.Y, 6);
            Assert.Equal(4.0, at.Z, 6);
        }
    }
}
