using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class RoadPathTests
    {
        private static RoadPath Line(double length)
        {
            return new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(length, 0, 0) });
        }

        // Largest turn in degrees between two neighbour steps of a path.
        // Turn from the direction +X of the truck to the first step: it must not turn on the spot.
        private static double FirstTurn(RoadPath path)
        {
            RoadPoint step = path.PointOf(1) - path.PointOf(0);
            return Math.Acos(step.X / step.Norm) * 180.0 / Math.PI;
        }

        private static double LargestTurn(RoadPath path)
        {
            double largest = 0;
            for (int i = 1; i + 1 < path.Count; i++)
            {
                RoadPoint a = path.PointOf(i) - path.PointOf(i - 1);
                RoadPoint b = path.PointOf(i + 1) - path.PointOf(i);
                double cos = (a.X * b.X + a.Y * b.Y + a.Z * b.Z) / (a.Norm * b.Norm);
                double degrees = Math.Acos(Math.Max(-1.0, Math.Min(1.0, cos))) * 180.0 / Math.PI;
                largest = Math.Max(largest, degrees);
            }
            return largest;
        }

        [Fact]
        public void Length_is_the_sum_of_the_segments()
        {
            var path = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(3, 0, 0), new RoadPoint(3, 0, 4) });
            Assert.Equal(3, path.Count);
            Near.Assert(7.0, path.Length, 1e-9);
            Near.Assert(3.0, path.DistanceOf(1), 1e-9);
        }

        [Fact]
        public void Points_closer_than_0_2_m_to_the_last_one_are_left_out()
        {
            var path = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(0.1, 0, 0), new RoadPoint(0.15, 0, 0), new RoadPoint(1, 0, 0) });
            Assert.Equal(2, path.Count);
            Near.Assert(1.0, path.Length, 1e-9);
        }

        [Fact]
        public void Fewer_than_2_points_is_an_argument_exception()
        {
            Assert.Throws<ArgumentException>(() => new RoadPath(new[] { new RoadPoint(0, 0, 0) }));
            Assert.Throws<ArgumentException>(() => new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(0.1, 0, 0) }));
        }

        [Fact]
        public void At_inside_the_path_is_linear()
        {
            RoadPoint p = Line(3).At(1.5);
            Near.Assert(1.5, p.X, 1e-9);
            Near.Assert(0.0, p.Z, 1e-9);
        }

        [Fact]
        public void At_before_the_start_goes_straight_on()
        {
            RoadPoint p = Line(3).At(-2);
            Near.Assert(-2.0, p.X, 1e-9);
            Near.Assert(0.0, p.Z, 1e-9);
        }

        [Fact]
        public void At_after_the_end_goes_straight_on()
        {
            RoadPoint p = Line(3).At(5);
            Near.Assert(5.0, p.X, 1e-9);
        }

        [Fact]
        public void Double_points_do_not_break_the_distance()
        {
            var path = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(0, 0, 0), new RoadPoint(2, 0, 0) });
            RoadPoint p = path.At(1);
            Near.Assert(1.0, p.X, 1e-9);
            Near.Assert(2.0, path.Length, 1e-9);
        }

        [Fact]
        public void Radius_of_a_straight_point_is_infinity()
        {
            var path = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(10, 0, 0), new RoadPoint(20, 0, 0) });
            Assert.True(double.IsPositiveInfinity(path.Radius(1)));
            Assert.True(double.IsPositiveInfinity(path.Radius(0)));
        }

        [Fact]
        public void Radius_of_a_right_angle_corner_is_half_the_chord()
        {
            var path = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(10, 0, 0), new RoadPoint(10, 0, 10) });
            Near.Assert(Math.Sqrt(50.0), path.Radius(1), 1e-9);
        }

        [Fact]
        public void Radius_ignores_the_height()
        {
            var path = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(10, 5, 0), new RoadPoint(10, 9, 10) });
            Near.Assert(Math.Sqrt(50.0), path.Radius(1), 1e-9);
        }

        [Fact]
        public void Join_starts_at_the_point_with_the_given_direction()
        {
            RoadPath joined = RoadPath.Join(new RoadPoint(0, 0, 0), new RoadPoint(1, 0, 0), 0, Line(100), out _, out _);
            Near.Assert(0.0, joined.PointOf(0).DistanceTo(new RoadPoint(0, 0, 0)), 1e-9);

            RoadPoint step = joined.PointOf(1) - joined.PointOf(0);
            Near.Assert(1.0, step.X / step.Norm, 1e-6);
        }

        [Fact]
        public void Join_to_a_route_straight_ahead_does_not_turn()
        {
            RoadPath joined = RoadPath.Join(new RoadPoint(0, 0, 0), new RoadPoint(1, 0, 0), 0, Line(100), out _, out _);
            Assert.True(LargestTurn(joined) < 1e-6);
            Near.Assert(100.0, joined.PointOf(joined.Count - 1).X, 1e-9);
        }

        [Theory]
        [InlineData(3.0)]
        [InlineData(6.0)]
        [InlineData(9.0)]
        public void Join_to_the_opposite_direction_turns_at_most_25_degrees_per_0_5_m(double sideways)
        {
            // Going +X; the route comes back along -X at a sideways offset.
            var route = new RoadPath(new[] { new RoadPoint(0, 0, sideways), new RoadPoint(-100, 0, sideways) });
            RoadPath joined = RoadPath.Join(new RoadPoint(0, 0, 0), new RoadPoint(1, 0, 0), 0, route, out _, out _);
            Assert.True(LargestTurn(joined) <= 25.0, $"largest turn {LargestTurn(joined)} degrees");
            Assert.True(FirstTurn(joined) <= 25.0, $"first turn {FirstTurn(joined)} degrees");
        }

        [Fact]
        public void Join_with_the_route_start_ahead_turns_at_most_25_degrees_per_0_5_m()
        {
            // The route starts 10 m ahead, 3 m to the side, and comes back: the truck is beside its metre 10.
            var route = new RoadPath(new[] { new RoadPoint(10, 0, 3), new RoadPoint(-90, 0, 3) });
            RoadPath joined = RoadPath.Join(new RoadPoint(0, 0, 0), new RoadPoint(1, 0, 0), 0, route, out _, out _);
            Assert.True(LargestTurn(joined) <= 25.0, $"largest turn {LargestTurn(joined)} degrees");
            Assert.True(FirstTurn(joined) <= 25.0, $"first turn {FirstTurn(joined)} degrees");
        }

        [Fact]
        public void Join_reports_the_reach_and_the_curve_length()
        {
            var route = new RoadPath(new[] { new RoadPoint(0, 0, 3), new RoadPoint(-100, 0, 3) });
            RoadPath joined = RoadPath.Join(new RoadPoint(0, 0, 0), new RoadPoint(1, 0, 0), 0, route, out double reach, out double curveLength);
            Assert.True(reach >= 0.0 && reach <= 25.0, $"reach {reach}");
            Assert.True(curveLength > reach - 1e-9, $"curve {curveLength} m");

            // The route after the reach is kept, so the path ends at the route end.
            RoadPoint last = joined.PointOf(joined.Count - 1);
            Near.Assert(-100.0, last.X, 1e-9);
            Near.Assert(3.0, last.Z, 1e-9);
        }

        [Fact]
        public void Join_with_a_zero_direction_is_an_argument_exception()
        {
            Assert.Throws<ArgumentException>(() => RoadPath.Join(new RoadPoint(0, 0, 0), new RoadPoint(0, 0, 0), 0, Line(10), out _, out _));
        }

        [Fact]
        public void Build_of_straight_curves_joins_their_lengths()
        {
            var a = new Curve(new RoadPoint(0, 0, 0), new RoadPoint(10.0 / 3, 0, 0), new RoadPoint(20.0 / 3, 0, 0), new RoadPoint(10, 0, 0), 10, 0, 1, 14);
            var b = new Curve(new RoadPoint(10, 0, 0), new RoadPoint(20.0 / 3 + 10, 0, 0), new RoadPoint(10 + 20.0 / 3, 0, 0), new RoadPoint(20, 0, 0), 10, 0, 1, 14);
            RoadPath path = PathBuilder.Build(new[] { a, b }, out _);
            Near.Assert(20.0, path.Length, 1e-6);
        }

        [Fact]
        public void Build_cuts_both_ends_of_a_curve()
        {
            var c = new Curve(new RoadPoint(0, 0, 0), new RoadPoint(10.0 / 3, 0, 0), new RoadPoint(20.0 / 3, 0, 0), new RoadPoint(10, 0, 0), 10, 0.2, 0.7, 14);
            RoadPath path = PathBuilder.Build(new[] { c }, out _);
            Near.Assert(5.0, path.Length, 1e-6);
            Near.Assert(2.0, path.At(0).X, 1e-6);
            Near.Assert(7.0, path.At(path.Length).X, 1e-6);
        }

        [Fact]
        public void Lane_change_moves_smoothly_with_no_step_over_0_6_m_per_2_m()
        {
            var a = new Curve(new RoadPoint(0, 0, 0), new RoadPoint(50.0 / 3, 0, 0), new RoadPoint(100.0 / 3, 0, 0), new RoadPoint(50, 0, 0), 50, 0, 1, 14);
            var b = new Curve(new RoadPoint(50, 0, 3), new RoadPoint(50 + 50.0 / 3, 0, 3), new RoadPoint(50 + 100.0 / 3, 0, 3), new RoadPoint(100, 0, 3), 50, 0, 1, 14);
            RoadPath path = PathBuilder.Build(new[] { a, b }, out _);

            for (int i = 1; i < path.Count; i++)
            {
                double sideways = Math.Abs(path.PointOf(i).Z - path.PointOf(i - 1).Z);
                double along = path.DistanceOf(i) - path.DistanceOf(i - 1);
                Assert.True(sideways <= 0.6 * along / 2.0 + 1e-9, $"sideways step {sideways} over {along} m");
            }
            Near.Assert(0.0, path.PointOf(0).Z, 1e-9);
            Near.Assert(3.0, path.PointOf(path.Count - 1).Z, 1e-9);
        }

        [Fact]
        public void Lane_change_is_done_before_the_change_point()
        {
            var a = new Curve(new RoadPoint(0, 0, 0), new RoadPoint(50.0 / 3, 0, 0), new RoadPoint(100.0 / 3, 0, 0), new RoadPoint(50, 0, 0), 50, 0, 1, 14);
            var b = new Curve(new RoadPoint(50, 0, 3), new RoadPoint(50 + 50.0 / 3, 0, 3), new RoadPoint(50 + 100.0 / 3, 0, 3), new RoadPoint(100, 0, 3), 50, 0, 1, 14);
            RoadPath path = PathBuilder.Build(new[] { a, b }, out _);

            // Far before the change: no move. Right at the change: full move.
            Near.Assert(0.0, path.At(10).Z, 1e-9);
            Near.Assert(3.0, path.At(55).Z, 1e-9);
        }
        [Fact]
        public void Join_WithALeadIn_GoesStraightFirst()
        {
            RoadPath route = new RoadPath(new[] { new RoadPoint(0, 0, 3), new RoadPoint(-100, 0, 3) });
            RoadPath joined = RoadPath.Join(new RoadPoint(0, 0, 0), new RoadPoint(1, 0, 0), 3, route, out double reach, out double curveLength);

            Assert.Equal(0, joined.At(0).X, 6);
            Assert.Equal(3, joined.At(3).X, 6);
            Assert.Equal(0, joined.At(3).Z, 6);
            Assert.Equal(joined.Length, curveLength + route.Length - reach, 1);
        }

        [Fact]
        public void Follow_GoesStraightOn()
        {
            RoadPath next = new RoadPath(new[] { new RoadPoint(100, 0, 0), new RoadPoint(150, 0, 5) });
            RoadPath joined = RoadPath.Follow(Line(100), 90, next, out double rest);

            Assert.Equal(10, rest, 6);
            Assert.Equal(90, joined.At(0).X, 6);
            Assert.Equal(10 + next.Length, joined.Length, 6);
        }

        [Fact]
        public void Follow_IsNullForAnotherLaneOrTheOtherWay()
        {
            RoadPath otherLane = new RoadPath(new[] { new RoadPoint(100, 0, 3), new RoadPoint(150, 0, 3) });
            RoadPath back = new RoadPath(new[] { new RoadPoint(100, 0, 0), new RoadPoint(0, 0, 0) });

            Assert.Null(RoadPath.Follow(Line(100), 90, otherLane, out _));
            Assert.Null(RoadPath.Follow(Line(100), 90, back, out _));
        }
    }
}
