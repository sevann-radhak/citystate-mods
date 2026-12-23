using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class TripOnRoadTests
    {
        private static VehicleType Engine => Vehicles.All[0];

        // Straight way there along +X.
        private static RoadPath Route(double length)
        {
            return new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(length, 0, 0) });
        }

        // Way home from the end of Route(length) back along -X.
        private static RoadPath HomeRoute(double length)
        {
            return new RoadPath(new[] { new RoadPoint(length, 0, 0), new RoadPoint(0, 0, 0) });
        }

        private static double[] Speeds(RoadPath path, double speed = 14.0)
        {
            var result = new double[path.Count];
            for (int i = 0; i < result.Length; i++) result[i] = speed;
            return result;
        }

        // Three engines on the road at these places, going to a fire at the end of the route.
        private static Trip OnRoad(double arrival, double[] places, double routeLength)
        {
            var trip = new Trip(new[] { Engine, Engine, Engine }, 0, arrival);
            trip.StartOnRoad(places);
            trip.SetWayThere(Route(routeLength));
            return trip;
        }

        [Fact]
        public void The_vehicles_start_at_their_places_at_time_0()
        {
            double[] places = { 100.0, 90.0, 80.0 };
            Trip trip = OnRoad(25.0, places, 300.0);

            for (int k = 0; k < places.Length; k++)
            {
                VehicleState state = trip.Vehicle(k);
                Assert.Equal(VehiclePhase.Driving, state.Phase);
                Near.Assert(places[k], state.Distance, 1e-6);
            }
            Assert.True(trip.SecondsToLeave(2) <= 0.0);
        }

        [Fact]
        public void Vehicle_0_arrives_exactly_at_the_arrival_time()
        {
            Trip trip = OnRoad(20.0, new[] { 100.0, 90.0, 80.0 }, 300.0);
            double firstOnSite = double.NaN;
            for (int i = 0; i < 300; i++)
            {
                trip.Advance(0.1, true);
                Assert.NotEqual(VehiclePhase.Waiting, trip.Vehicle(0).Phase);
                if (double.IsNaN(firstOnSite) && trip.Vehicle(0).Phase == VehiclePhase.OnSite) firstOnSite = trip.Elapsed;
            }

            Assert.InRange(firstOnSite, 19.999, 20.1 + 1e-6);
            Near.Assert(300.0, trip.Vehicle(0).Distance, 1e-6);
        }

        [Fact]
        public void The_row_keeps_its_order_and_space_at_every_step_and_never_drives_back()
        {
            double[] places = { 120.0, 100.0, 80.0 };
            Trip trip = OnRoad(25.0, places, 300.0);
            var last = new double[places.Length];
            Array.Copy(places, last, places.Length);

            for (int i = 0; i < 300; i++)
            {
                trip.Advance(0.1, true);
                for (int k = 0; k < places.Length; k++)
                {
                    VehicleState state = trip.Vehicle(k);
                    Assert.NotEqual(VehiclePhase.Waiting, state.Phase);
                    Assert.True(state.Distance >= last[k] - 1e-9, "a vehicle drives back");
                    last[k] = state.Distance;
                    if (k > 0)
                    {
                        double before = trip.Vehicle(k - 1).Distance;
                        double space = before - state.Distance - Engine.Length;
                        Assert.True(space > 0.0, $"vehicles {k - 1} and {k} overlap");
                        Assert.True(space >= 0.5 - 1e-9, "less than the least space");
                    }
                }
            }

            for (int k = 0; k < places.Length; k++)
            {
                Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(k).Phase);
                Near.Assert(trip.StopOf(k), trip.Vehicle(k).Distance, 1e-6);
            }
        }

        [Fact]
        public void Vehicles_stop_in_the_row_when_the_way_is_long_enough()
        {
            Trip trip = OnRoad(25.0, new[] { 100.0, 90.0, 80.0 }, 300.0);

            Near.Assert(300.0, trip.StopOf(0), 1e-9);
            Near.Assert(300.0 - (Engine.Length + 2.0), trip.StopOf(1), 1e-9);
            Near.Assert(300.0 - 2.0 * (Engine.Length + 2.0), trip.StopOf(2), 1e-9);
        }

        [Fact]
        public void On_a_short_way_a_vehicle_stands_where_it_is_and_keeps_its_start_distance()
        {
            // The way ends at 60 m; the second and third vehicle are already almost there.
            double[] places = { 59.9, 59.8, 59.7 };
            Trip trip = OnRoad(25.0, places, 60.0);

            Near.Assert(60.0, trip.StopOf(0), 1e-9);
            Near.Assert(59.9, trip.StopOf(1), 1e-9);
            Near.Assert(59.8, trip.StopOf(2), 1e-9);

            for (int i = 0; i < 300; i++)
            {
                trip.Advance(0.1, true);
                for (int k = 0; k < places.Length; k++)
                {
                    Assert.NotEqual(VehiclePhase.Waiting, trip.Vehicle(k).Phase);
                    Assert.True(trip.Vehicle(k).Distance >= places[k] - 1e-9, "a vehicle is behind its start");
                }
            }
            for (int k = 0; k < places.Length; k++)
            {
                Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(k).Phase);
                Near.Assert(trip.StopOf(k), trip.Vehicle(k).Distance, 1e-6);
            }
        }

        [Fact]
        public void Releasing_the_front_vehicle_does_not_block_the_others_on_the_way_home()
        {
            Trip trip = OnRoad(25.0, new[] { 100.0, 90.0, 80.0 }, 300.0);
            trip.SetWayHome(HomeRoute(300.0), Speeds(HomeRoute(300.0)));
            for (int i = 0; i < 300; i++) trip.Advance(0.1, false);

            trip.Release(0);
            Assert.Equal(VehiclePhase.Gone, trip.Vehicle(0).Phase);

            bool others = false;
            for (int i = 0; i < 1200 && !trip.IsOver; i++)
            {
                trip.Advance(0.5, false);
                if (trip.Vehicle(1).Phase == VehiclePhase.Returning) others = true;
            }

            Assert.True(others, "the second vehicle never drove home");
            Assert.True(trip.IsOver);
        }

        [Fact]
        public void Bad_numbers_in_Advance_count_as_0()
        {
            Trip trip = OnRoad(25.0, new[] { 100.0, 90.0, 80.0 }, 300.0);
            trip.Advance(double.NaN, true);
            trip.Advance(-3.0, true);
            trip.Advance(double.PositiveInfinity, true);

            Assert.Equal(0.0, trip.Elapsed, 9);
            Near.Assert(100.0, trip.Vehicle(0).Distance, 1e-6);
        }

        [Fact]
        public void Bad_places_count_as_0_and_no_vehicle_is_ahead_of_the_one_before()
        {
            var trip = new Trip(new[] { Engine, Engine }, 0, 25.0);
            trip.StartOnRoad(new[] { double.NaN, -1.0 });
            trip.SetWayThere(Route(300.0));

            Near.Assert(0.0, trip.Vehicle(0).Distance, 1e-6);
            Near.Assert(0.0, trip.Vehicle(1).Distance, 1e-6);
        }

        [Fact]
        public void StartOnRoad_needs_one_place_per_vehicle_and_must_come_before_the_way()
        {
            var trip = new Trip(new[] { Engine, Engine }, 0, 25.0);
            Assert.Throws<ArgumentException>(() => trip.StartOnRoad(new[] { 1.0 }));
            Assert.Throws<ArgumentNullException>(() => trip.StartOnRoad(null));

            trip.SetWayThere(Route(300.0));
            Assert.Throws<InvalidOperationException>(() => trip.StartOnRoad(new[] { 1.0, 0.0 }));
        }
    }
}
