using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    // Junctions on the way of a truck that leaves a garage: the junction metres are metres of the route, not of the garage way.
    public class TripGarageJunctionsTests
    {
        private const double Arrival = 40.0;
        private const double Step = 0.01;

        private static Trip FromGarage(IReadOnlyList<(double From, double To)> junctions)
        {
            var points = new RoadPoint[301];
            for (int i = 0; i < points.Length; i++) points[i] = new RoadPoint(0, 0, i);
            var trip = new Trip(new[] { Vehicles.All[0] }, 0, Arrival);
            trip.SetGarage(0, new RoadPoint(12, 0, 5), new RoadPoint(-1, 0, 0));
            trip.SetWayThere(new RoadPath(points), null, junctions);
            Assert.True(trip.HasGarageWay(0), "the garage way is not used");
            return trip;
        }

        // Seconds that the truck needs from one place of the route to another.
        private static double Seconds(Trip trip, double from, double to)
        {
            while (Place(trip) < from && trip.Elapsed < 120.0) trip.Advance(Step, true);
            double start = trip.Elapsed;
            while (Place(trip) < to && trip.Elapsed < 120.0) trip.Advance(Step, true);
            return trip.Elapsed - start;
        }

        private static double Place(Trip trip) => trip.Vehicle(0).Distance - trip.Vehicle(0).RouteStart;

        [Fact]
        public void GarageTruck_IsSlowerInTheJunction_AndArrivesAtTheSameTime()
        {
            var junctions = new List<(double From, double To)> { (150, 200) };
            double without = Seconds(FromGarage(null), 150, 200);
            double with = Seconds(FromGarage(junctions), 150, 200);
            Assert.True(with > without * 1.3, $"in the junction: {with} s against {without} s");

            foreach (Trip trip in new[] { FromGarage(null), FromGarage(junctions) })
            {
                while (trip.Vehicle(0).Phase != VehiclePhase.OnSite && trip.Elapsed < 120.0) trip.Advance(Step, true);
                Assert.InRange(trip.Elapsed, Arrival - 1e-6, Arrival + Step + 1e-6);
            }
        }
    }
}
