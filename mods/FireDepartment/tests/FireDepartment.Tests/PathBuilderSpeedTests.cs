using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class PathBuilderSpeedTests
    {
        // A straight curve along X from x0 to x0 + length, as a cubic curve with its points on the line.
        private static Curve Straight(double x0, double length, double speed, double start = 0, double end = 1)
        {
            return new Curve(
                new RoadPoint(x0, 0, 0),
                new RoadPoint(x0 + length / 3, 0, 0),
                new RoadPoint(x0 + 2 * length / 3, 0, 0),
                new RoadPoint(x0 + length, 0, 0),
                length, start, end, speed);
        }

        [Fact]
        public void There_is_one_speed_for_each_point_and_it_is_the_speed_of_its_curve()
        {
            RoadPath path = PathBuilder.Build(new[] { Straight(0, 10, 5), Straight(10, 20, 9) }, out double[] speeds);

            Assert.Equal(path.Count, speeds.Length);
            Assert.Equal(5.0, speeds[0]);
            Assert.Equal(9.0, speeds[speeds.Length - 1]);
            // The join point belongs to the first curve (it is kept once, as the first point of the second curve is left out).
            Assert.Equal(new[] { 5.0, 9.0 }, new[] { speeds.Where((s, i) => path.DistanceOf(i) <= 10.0).Last(), speeds.Where((s, i) => path.DistanceOf(i) > 10.0).First() });
        }

        [Fact]
        public void A_point_that_the_path_leaves_out_has_no_speed_either()
        {
            // The second curve starts where the first ends: its first point is at distance 0 from the last kept one and is left out.
            RoadPath path = PathBuilder.Build(new[] { Straight(0, 10, 5), Straight(10, 10, 9) }, out double[] speeds);

            Assert.Equal(path.Count, speeds.Length);
            for (int i = 1; i < path.Count; i++)
            {
                Assert.True(path.DistanceOf(i) - path.DistanceOf(i - 1) >= 0.2);
            }
        }

        [Fact]
        public void A_lane_change_keeps_the_speeds_and_the_count_of_the_points()
        {
            // The second curve is 3 m to the side: a lane change, so the points before it move.
            var second = new Curve(
                new RoadPoint(10, 0, 3), new RoadPoint(10 + 20.0 / 3, 0, 3), new RoadPoint(10 + 40.0 / 3, 0, 3), new RoadPoint(30, 0, 3),
                20, 0, 1, 12);
            RoadPath path = PathBuilder.Build(new[] { Straight(0, 10, 5), second }, out double[] speeds);

            Assert.Equal(path.Count, speeds.Length);
            Assert.Equal(12.0, speeds[speeds.Length - 1]);
            Assert.All(speeds, speed => Assert.True(speed > 0));
        }

        [Fact]
        public void A_cut_curve_gives_speeds_only_for_its_used_part()
        {
            RoadPath path = PathBuilder.Build(new[] { Straight(0, 10, 7, 0.2, 0.7) }, out double[] speeds);

            Assert.Equal(path.Count, speeds.Length);
            Assert.All(speeds, speed => Assert.Equal(7.0, speed));
        }
    }
}
