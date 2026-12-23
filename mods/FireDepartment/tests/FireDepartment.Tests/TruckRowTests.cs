using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class TruckRowTests
    {
        private static readonly (double, double)[] None = Array.Empty<(double, double)>();

        [Fact]
        public void Without_a_junction_the_trucks_stand_two_metres_apart()
        {
            double[] stops = TruckRow.Stops(300, 0, new[] { 8.0, 8.0, 8.3 }, None);
            Near.Assert(300.0, stops[0], 1e-9);
            Near.Assert(290.0, stops[1], 1e-9);
            Near.Assert(279.85, stops[2], 1e-9);
        }

        [Fact]
        public void A_truck_that_would_stand_in_a_junction_stands_before_it()
        {
            double[] stops = TruckRow.Stops(74, 0, new[] { 8.0, 8.3 }, new[] { (55.0, 68.0) });
            Near.Assert(74.0, stops[0], 1e-9);
            Near.Assert(55.0 - 4.0 - 4.15, stops[1], 1e-9);
        }

        [Fact]
        public void Two_junctions_near_each_other_are_both_free()
        {
            double[] stops = TruckRow.Stops(100, 0, new[] { 8.0 }, new[] { (70.0, 80.0), (84.0, 98.0) });
            Near.Assert(62.0, stops[0], 1e-9);
        }

        [Fact]
        public void Without_road_before_the_junction_the_truck_keeps_its_place()
        {
            double[] stops = TruckRow.Stops(30, 0, new[] { 8.0, 8.0 }, new[] { (9.0, 25.0) });
            Near.Assert(30.0, stops[0], 1e-9);
            Near.Assert(20.0, stops[1], 1e-9);
        }

        [Fact]
        public void The_trip_uses_the_places_and_the_vehicles_never_go_back()
        {
            VehicleType engine = Vehicles.All[0];
            var way = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(150, 0, 0) });
            double[] stops = TruckRow.Stops(150, 0, new[] { engine.Length, engine.Length }, new[] { (125.0, 142.0) });
            var trip = new Trip(new[] { engine, engine }, 0, 40);
            trip.SetWayThere(way, stops);

            double before = 0.0;
            for (int i = 0; i < 600; i++)
            {
                trip.Advance(0.1, true);
                VehicleState second = trip.Vehicle(1);
                if (second.Phase == VehiclePhase.Waiting) continue;
                Assert.True(second.Distance >= before - 1e-9);
                Assert.True(second.Distance - before < 3.0, "jump at " + trip.Elapsed);
                before = second.Distance;
            }
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(1).Phase);
            Near.Assert(150.0, trip.Vehicle(0).Distance, 1e-6);
            Near.Assert(stops[1], trip.Vehicle(1).Distance, 1e-6);
            Near.Assert(150.0 - stops[1], trip.RowLength, 1e-6);
        }
    }
}
