using System;
using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class CorridorTests
    {
        [Fact]
        public void A_car_in_the_lane_of_the_truck_goes_to_the_edge_of_the_road()
        {
            double to = Corridor.Clear(2.3, 1.8, 1.8, 1.9, Corridor.MostOnEdge);
            Near.Assert(1.8 + 2.5, to, 1e-9); // half of both widths and 0.3 m
            Assert.True(to - 1.8 > (Corridor.TruckWidth + 1.9) / 2.0);
        }

        [Fact]
        public void A_longer_row_at_the_end_stands_straight_in_its_lane()
        {
            var distances = new double[201];
            var targets = new double[201];
            for (int i = 0; i < 201; i++)
            {
                distances[i] = i;
                targets[i] = -1.5;
            }
            double[] side = Corridor.Profile(distances, targets, 20.0);
            for (int i = 180; i < 201; i++) Near.Assert(0.0, side[i], 1e-9);
            Near.Assert(-1.5, side[140], 1e-9);
        }

        [Theory]
        [InlineData(1.5, new[] { -1.5, 1.5 }, 0.0)]                 // one lane each way: the middle of the road
        [InlineData(4.5, new[] { -4.5, -1.5, 1.5, 4.5 }, 3.0)]      // the right one of two lanes: between both
        [InlineData(1.5, new[] { -4.5, -1.5, 1.5, 4.5 }, 0.0)]
        [InlineData(4.0, new[] { -4.0, 4.0 }, 3.4)]                 // grass in the middle: only a small step
        [InlineData(-3.0, new[] { -3.0, 0.0, 3.0 }, -1.5)]          // left lane of a one-way road
        public void Middle_IsTheBorderOfTwoLanes(double lane, double[] lanes, double expected)
        {
            Assert.Equal(expected, Corridor.Middle(lane, lanes), 6);
        }

        [Theory]
        [InlineData(1.5, 0.0, 1.9)]
        [InlineData(-1.5, 0.0, 1.9)]
        [InlineData(1.5, 0.0, 2.5)]
        public void Aside_LeavesTheTruckRoom(double lane, double middle, double width)
        {
            double to = lane + Corridor.Aside(lane, middle, width);
            Assert.True(Math.Abs(to - middle) >= (Corridor.TruckWidth + width) / 2.0);
            Assert.Equal(Math.Sign(lane - middle), Math.Sign(to - middle));
        }

        [Fact]
        public void Aside_CarFarFromTheCorridorStays() => Assert.Equal(0.0, Corridor.Aside(4.5, 0.0, 1.9));

        [Fact]
        public void Build_WithSides_LeavesTheEndsAndHasNoJump()
        {
            // 100 m to the north, a right turn, 100 m to the east.
            var curves = new List<Curve>
            {
                Line(new RoadPoint(0, 0, 0), new RoadPoint(0, 0, 100)),
                new Curve(new RoadPoint(0, 0, 100), new RoadPoint(0, 0, 106), new RoadPoint(4, 0, 110), new RoadPoint(10, 0, 110), 16, 0, 1, 5),
                Line(new RoadPoint(10, 0, 110), new RoadPoint(110, 0, 110)),
            };
            RoadPath path = PathBuilder.Build(curves, new[] { -1.5, double.NaN, -1.5 }, out double[] speeds, out double[] starts, out _);

            Assert.Equal(path.Count, speeds.Length);
            Assert.InRange(path.At(0).X, -0.5, 0.0); // the shift starts at once
            Assert.Equal(-1.5, path.At(50).X, 2);                      // left of the way to the north
            Assert.Equal(111.5, path.At(path.Length - 50).Z, 2);       // left of the way to the east
            Assert.Equal(110.0, path.At(path.Length).Z, 1);
            Assert.Equal(0.0, starts[0]);
            Assert.InRange(starts[1], 97.0, 102.0);
            Assert.InRange(starts[2], starts[1] + 14.0, starts[1] + 21.0);
            for (int i = 1; i < path.Count; i++) Assert.InRange(path.DistanceOf(i) - path.DistanceOf(i - 1), 0.2, 3.0);
        }

        [Fact]
        public void Following_StopsBeforeARedLightAndNeverPasses()
        {
            double place = 0, speed = 14;
            for (int i = 0; i < 600; i++) Following.Drive(ref place, ref speed, _ => 14.0, 60.0 - place, 0.0, 1 / 30.0);
            Assert.InRange(place, 57.0, 60.0);
            Assert.InRange(speed, 0.0, 0.1);
        }

        [Fact]
        public void Following_StaysBehindACarThatDrives()
        {
            double place = 0, speed = 0, car = 20;
            double nearest = 20;
            for (int i = 0; i < 3000; i++)
            {
                double fast = i < 1500 ? 9.0 : 0.0; // the car stops hard after 50 s
                car += fast / 30.0;
                Following.Drive(ref place, ref speed, _ => 14.0, car - place, fast, 1 / 30.0);
                nearest = Math.Min(nearest, car - place);
            }
            Assert.InRange(nearest, 0.5, 6.0);
        }

        [Fact]
        public void Following_FreeRoad_StartsSoftly()
        {
            double place = 0, speed = 0;
            Following.Drive(ref place, ref speed, _ => 14.0, double.PositiveInfinity, 0.0, 1.0);
            Assert.InRange(speed, 1.7, 1.9);
        }

        private static Curve Line(RoadPoint a, RoadPoint b) =>
            new Curve(a, a + (b - a) * (1 / 3.0), a + (b - a) * (2 / 3.0), b, a.DistanceTo(b), 0, 1, 14);

        [Theory]
        [InlineData(1.65, 1.65, 0.0, 2.5)]    // in its lane, right of the truck
        [InlineData(-1.65, -1.65, 0.0, -2.5)] // in its lane, left of the truck
        [InlineData(-1.5, 1.65, 0.0, -2.5)]   // changes to the right lane, still on the left: it stays there
        [InlineData(0.1, 1.65, 0.0, 2.5)]     // in the middle: to the side of its lane
        public void A_car_goes_to_its_own_side_of_the_truck(double car, double lane, double middle, double expected)
        {
            Near.Assert(expected, Corridor.Clear(car, lane, middle, 1.9), 1e-9);
        }

        [Fact]
        public void A_vehicle_without_space_stands()
        {
            Assert.Equal(0.0, Following.SafeSpeed(0.0, 10.0));
            Assert.Equal(0.0, Following.SafeSpeed(-3.0, 10.0));
            Assert.True(Following.SafeSpeed(20.0, 0.0) > Following.SafeSpeed(5.0, 0.0));
        }
    }
}
