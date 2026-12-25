using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class TripGarageTests
    {
        private static VehicleType Engine => Vehicles.All[0];

        // Straight way along +Z at x = 0, from z = 0 to z = length.
        private static RoadPath Straight(double length)
        {
            return new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(0, 0, length) });
        }

        // Straight way along -Z at x = -3.5: the far lane from the garage.
        private static RoadPath FarLane(double length)
        {
            return new RoadPath(new[] { new RoadPoint(-3.5, 0, 0), new RoadPoint(-3.5, 0, -length) });
        }

        // The garage of the tests: 12 m to the side of the way; the truck leaves it towards -X.
        private static readonly RoadPoint Garage = new RoadPoint(12, 0, 5);
        private static readonly RoadPoint OutOfGarage = new RoadPoint(-1, 0, 0);

        private static void AssertPoint(RoadPoint expected, RoadPoint actual, double tolerance)
        {
            Near.Assert(expected.X, actual.X, tolerance);
            Near.Assert(expected.Y, actual.Y, tolerance);
            Near.Assert(expected.Z, actual.Z, tolerance);
        }

        // Where the middle of a vehicle is in the world.
        private static RoadPoint MiddleOf(VehicleState state) => state.Path.At(state.Distance);

        // Place of a vehicle on the route: its metres on the path, less the start of the route.
        private static double PlaceOf(VehicleState state) => state.Distance - state.RouteStart;

        private static bool OnTheWayThere(VehiclePhase phase) => phase == VehiclePhase.Ready || phase == VehiclePhase.Driving || phase == VehiclePhase.OnSite;

        // Angle in degrees between two directions in the ground plane (X and Z).
        private static double TurnDegrees(RoadPoint a, RoadPoint b)
        {
            double dot = a.X * b.X + a.Z * b.Z;
            double norm = Math.Sqrt(a.X * a.X + a.Z * a.Z) * Math.Sqrt(b.X * b.X + b.Z * b.Z);
            return Math.Acos(Math.Clamp(dot / norm, -1.0, 1.0)) * 180.0 / Math.PI;
        }

        private static Trip OneTruckFromGarage(RoadPath route, RoadPoint garage, double arrival)
        {
            var trip = new Trip(new[] { Engine }, 0, arrival);
            trip.SetGarage(0, garage, OutOfGarage);
            trip.SetWayThere(route);
            Assert.True(trip.HasGarageWay(0), "the garage way is not used");
            return trip;
        }

        // Ready in the garage, then out at the drive start, and on site at the arrival at the stop of the route.
        private static void AssertLeavesGarageAndStops(RoadPath route, RoadPoint garage, RoadPoint end)
        {
            Trip trip = OneTruckFromGarage(route, garage, 40);

            // The first place is the garage. The drive takes 36 s, so the crew is ready until 4 s.
            VehicleState parked = trip.Vehicle(0);
            Assert.Equal(VehiclePhase.Ready, parked.Phase);
            AssertPoint(garage, parked.Path.At(parked.Distance), 1e-6);
            Near.Assert(4.0, trip.SecondsToLeave(0), 1e-9);

            trip.Advance(3.9, true);
            Assert.Equal(VehiclePhase.Ready, trip.Vehicle(0).Phase);
            trip.Advance(0.2, true);
            Assert.Equal(VehiclePhase.Driving, trip.Vehicle(0).Phase);

            // On site within 0.05 s of the arrival.
            while (trip.Vehicle(0).Phase != VehiclePhase.OnSite)
            {
                Assert.True(trip.Elapsed < 60.0, "the truck did not arrive");
                trip.Advance(0.05, true);
            }
            Assert.InRange(trip.Elapsed, 40.0 - 1e-6, 40.0 + 0.05 + 1e-6);

            // The last place is the stop: the end of the route.
            VehicleState stopped = trip.Vehicle(0);
            AssertPoint(end, MiddleOf(stopped), 0.01);
            Near.Assert(route.Length, PlaceOf(stopped), 0.01);
        }

        // The middle and the points 3 m before and behind it move at most 1.6 m in 0.05 s, and turn at most 6 degrees.
        private static void AssertNoJump(RoadPath route, RoadPoint garage)
        {
            Trip trip = OneTruckFromGarage(route, garage, 40);
            RoadPoint lastMiddle = default, lastBehind = default, lastAhead = default;
            for (int n = 0; n <= 900; n++)
            {
                VehicleState state = trip.Vehicle(0);
                RoadPoint middle = MiddleOf(state);
                RoadPoint behind = state.Path.At(state.Distance - 3.0);
                RoadPoint ahead = state.Path.At(state.Distance + 3.0);
                if (n > 0)
                {
                    Assert.True(middle.DistanceTo(lastMiddle) <= 1.6, $"the middle jumped at {trip.Elapsed} s");
                    Assert.True(behind.DistanceTo(lastBehind) <= 1.6, $"the point behind jumped at {trip.Elapsed} s");
                    Assert.True(ahead.DistanceTo(lastAhead) <= 1.6, $"the point ahead jumped at {trip.Elapsed} s");
                    Assert.True(TurnDegrees(lastAhead - lastBehind, ahead - behind) <= 6.0, $"the truck turned too fast at {trip.Elapsed} s");
                }
                lastMiddle = middle;
                lastBehind = behind;
                lastAhead = ahead;
                trip.Advance(0.05, true);
            }
        }

        // 1. Without a garage: two trips with the same calls give the same phases, places and times; one truck gives the old drive.
        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public void Without_a_garage_two_trips_give_the_same_phases_and_places(int count)
        {
            var types = new VehicleType[count];
            for (int k = 0; k < count; k++) types[k] = Engine;
            RoadPath route = Straight(300);

            var first = new Trip(types, 0, 40);
            first.SetWayThere(route);
            var second = new Trip(types, 0, 40);
            second.SetWayThere(route);

            // The old drive: 300 m at the least mean speed plus 4 s is 41.5 s, so 36 s (40 s less the 4 s to get ready) is taken.
            DriveTimes oldTimes = DriveTimes.Exact(route, 36.0);
            for (int n = 0; n < 500; n++) // 50 s in steps of 0.1 s
            {
                first.Advance(0.1, true);
                second.Advance(0.1, true);
                for (int k = 0; k < count; k++)
                {
                    VehicleState a = first.Vehicle(k);
                    VehicleState b = second.Vehicle(k);
                    Assert.Equal(a.Phase, b.Phase);
                    Assert.Equal(a.Distance, b.Distance);
                    Assert.Same(route, a.Path);
                    Assert.Same(route, b.Path);
                    Assert.Equal(0.0, a.RouteStart);
                    Assert.NotEqual(VehiclePhase.Ready, a.Phase);
                }

                if (count == 1 && first.Vehicle(0).Phase != VehiclePhase.Waiting)
                {
                    Near.Assert(oldTimes.PlaceAt(first.Elapsed - 4.0), first.Vehicle(0).Distance, 1e-9);
                }
            }
        }

        // 2. With a garage: Ready until the drive, then out of the garage, on site at the arrival at the stop.
        [Fact]
        public void With_a_garage_the_truck_is_ready_until_its_drive_then_leaves_the_garage_and_stops_on_time()
        {
            AssertLeavesGarageAndStops(Straight(300), Garage, new RoadPoint(0, 0, 300));
        }

        // 3. With a garage: no jump between two steps of 0.05 s.
        [Fact]
        public void With_a_garage_the_truck_does_not_jump_out_of_the_garage()
        {
            AssertNoJump(Straight(300), Garage);
        }

        // 4. Three trucks, garages 6 m apart in both orders: they keep their gaps, and a truck waits in its garage until the one before is a gap ahead.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Three_trucks_keep_their_gaps_and_a_truck_waits_in_its_garage(bool reversed)
        {
            RoadPath route = Straight(300);
            var trip = new Trip(new[] { Engine, Engine, Engine }, 0, 40);
            var garages = new RoadPoint[3];
            for (int k = 0; k < 3; k++)
            {
                // 6 m apart. Reversed: the first truck is the furthest up the street.
                double z = reversed ? 17.0 - 6.0 * k : 5.0 + 6.0 * k;
                garages[k] = new RoadPoint(12, 0, z);
                trip.SetGarage(k, garages[k], OutOfGarage);
            }
            trip.SetWayThere(route);
            for (int k = 0; k < 3; k++) Assert.True(trip.HasGarageWay(k), $"the garage way of truck {k} is not used");

            double gap = (Engine.Length + Engine.Length) / 2.0 + 2.0;
            var last = new double[] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
            while (trip.Elapsed < 60.0)
            {
                trip.Advance(0.05, true);
                var states = new VehicleState[3];
                var place = new double[3];
                for (int k = 0; k < 3; k++)
                {
                    states[k] = trip.Vehicle(k);
                    if (!OnTheWayThere(states[k].Phase)) continue;
                    place[k] = PlaceOf(states[k]);
                    Assert.True(place[k] >= last[k] - 1e-9, $"truck {k} went back at {trip.Elapsed} s");
                    last[k] = place[k];
                    if (states[k].Phase == VehiclePhase.Ready) Near.Assert(0.0, states[k].Distance, 1e-9);
                }

                for (int k = 1; k < 3; k++)
                {
                    // A truck that drives has the truck before it a gap ahead.
                    if (states[k].Phase == VehiclePhase.Driving && OnTheWayThere(states[k - 1].Phase))
                    {
                        Assert.True(place[k - 1] - place[k] >= gap - 1e-6, $"gap of truck {k} broken at {trip.Elapsed} s");
                    }
                }

                for (int j = 0; j < 3; j++)
                {
                    for (int k = j + 1; k < 3; k++)
                    {
                        if (states[j].Phase != VehiclePhase.Driving || states[k].Phase != VehiclePhase.Driving) continue;
                        Assert.True(place[j] - place[k] >= gap - 1e-6, $"trucks {j} and {k} are too near on the route at {trip.Elapsed} s");
                        Assert.True(MiddleOf(states[j]).DistanceTo(MiddleOf(states[k])) >= 3.0, $"trucks {j} and {k} are too near at {trip.Elapsed} s");
                    }
                }
            }

            for (int k = 0; k < 3; k++)
            {
                VehicleState state = trip.Vehicle(k);
                Assert.Equal(VehiclePhase.OnSite, state.Phase);
                Near.Assert(trip.StopOf(k), PlaceOf(state), 0.01);
            }
        }

        // 5. Far lane: the route runs along -Z at x = -3.5. The same checks as 2 and 3.
        [Fact]
        public void Far_lane_route_the_truck_leaves_the_garage_and_stops_on_time()
        {
            AssertLeavesGarageAndStops(FarLane(300), Garage, new RoadPoint(-3.5, 0, -300));
        }

        [Fact]
        public void Far_lane_route_the_truck_does_not_jump_out_of_the_garage()
        {
            AssertNoJump(FarLane(300), Garage);
        }

        // 6. No garage way: a 15 m route and a garage 3 m from the lane. The results are those without a garage.
        [Fact]
        public void A_garage_way_that_is_not_clear_is_not_used_and_the_truck_is_as_without_a_garage()
        {
            RoadPath route = Straight(15);
            var garaged = new Trip(new[] { Engine }, 0, 2);
            garaged.SetGarage(0, new RoadPoint(3, 0, 5), OutOfGarage);
            garaged.SetWayThere(route);
            Assert.False(garaged.HasGarageWay(0));

            var plain = new Trip(new[] { Engine }, 0, 2);
            plain.SetWayThere(route);

            for (int n = 0; n < 60; n++) // 3 s in steps of 0.05 s
            {
                garaged.Advance(0.05, true);
                plain.Advance(0.05, true);
                VehicleState a = garaged.Vehicle(0);
                VehicleState b = plain.Vehicle(0);
                Assert.Equal(b.Phase, a.Phase);
                Assert.Equal(b.Distance, a.Distance);
                Assert.Same(route, a.Path);
                Assert.Equal(0.0, a.RouteStart);
            }
        }

        // 7. After the curve, the place on the route and the place on the path are the same point.
        [Fact]
        public void After_the_curve_the_place_on_the_route_is_the_point_where_the_truck_is()
        {
            RoadPath route = Straight(300);
            Trip trip = OneTruckFromGarage(route, Garage, 40);
            int compared = 0;
            while (trip.Elapsed < 45.0)
            {
                trip.Advance(0.1, true);
                VehicleState state = trip.Vehicle(0);
                if (PlaceOf(state) < 60.0) continue;
                AssertPoint(route.At(PlaceOf(state)), MiddleOf(state), 0.05);
                compared++;
            }
            Assert.True(compared > 50, "the truck was not seen after the curve");
        }

        // A truck that took this fire on the road stays on its path while it gets ready to go home.
        [Fact]
        public void In_road_mode_the_truck_keeps_its_path_until_it_leaves_for_home()
        {
            RoadPath route = Straight(300);
            var trip = new Trip(new[] { Engine }, 0, 20);
            trip.StartOnRoad(new double[] { 100.0 });
            trip.SetWayThere(route);
            trip.Advance(25.0, false);
            trip.SetWayHome(new RoadPath(new[] { new RoadPoint(0, 0, 300), new RoadPoint(0, 0, 600) }), new[] { 10.0, 10.0 });
            trip.Advance(1.0, false);

            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(0).Phase);
            Assert.Same(route, trip.Vehicle(0).Path);
        }

        // 8. SetGarage after the way there, or in road mode, and StartOnRoad after a garage: exceptions.
        [Fact]
        public void SetGarage_after_the_way_there_throws()
        {
            var trip = new Trip(new[] { Engine }, 0, 40);
            trip.SetWayThere(Straight(300));
            Assert.Throws<InvalidOperationException>(() => trip.SetGarage(0, Garage, OutOfGarage));
        }

        [Fact]
        public void SetGarage_in_road_mode_throws()
        {
            var trip = new Trip(new[] { Engine }, 0, 40);
            trip.StartOnRoad(new double[] { 100.0 });
            Assert.Throws<InvalidOperationException>(() => trip.SetGarage(0, Garage, OutOfGarage));
        }

        [Fact]
        public void StartOnRoad_after_SetGarage_throws()
        {
            var trip = new Trip(new[] { Engine }, 0, 40);
            trip.SetGarage(0, Garage, OutOfGarage);
            Assert.Throws<InvalidOperationException>(() => trip.StartOnRoad(new double[] { 100.0 }));
        }

        // 9. The state of a vehicle in its garage on the contract.
        [Fact]
        public void StateOf_Ready_is_station()
        {
            Assert.Equal("station", SharedLists.StateOf(VehiclePhase.Ready));
        }
    }
}
