using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class TripRowStartTests
    {
        // Straight way there along +X, 300 m long.
        private static RoadPath Route()
        {
            return new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(300, 0, 0) });
        }

        [Fact]
        public void The_first_vehicle_stops_row_start_metres_before_the_end_of_the_way()
        {
            var trip = new Trip(new[] { Vehicles.All[0] }, 0, 33, 20.0);
            trip.Advance(40, true);
            trip.SetWayThere(Route());

            VehicleState first = trip.Vehicle(0);
            Assert.Equal(VehiclePhase.OnSite, first.Phase);
            Near.Assert(280.0, first.Distance, 1e-6);
        }

        [Fact]
        public void Without_row_start_the_first_vehicle_stops_at_the_end()
        {
            var trip = new Trip(new[] { Vehicles.All[0] }, 0, 33);
            trip.Advance(40, true);
            trip.SetWayThere(Route());

            Near.Assert(300.0, trip.Vehicle(0).Distance, 1e-6);
        }

        [Fact]
        public void The_row_goes_from_the_end_of_the_way_to_the_middle_of_the_last_vehicle()
        {
            var trip = new Trip(new[] { Vehicles.All[0], Vehicles.All[0] }, 0, 33, 20.0);
            trip.SetWayThere(Route());
            Near.Assert(300.0 - trip.StopOf(1), trip.RowLength, 1e-6);
        }

        [Fact]
        public void To_a_near_fire_the_crew_gets_ready_first_and_does_not_creep()
        {
            var way = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(80, 0, 0) });
            var trip = new Trip(new[] { Vehicles.All[0] }, 0, 46); // 80 m: 14 s of driving
            trip.SetWayThere(way);
            trip.Advance(31, true);
            Assert.Equal(VehiclePhase.Waiting, trip.Vehicle(0).Phase);
            trip.Advance(8, true);
            Assert.Equal(VehiclePhase.Driving, trip.Vehicle(0).Phase);
            trip.Advance(7.1, true);
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(0).Phase);
        }
    }
}
