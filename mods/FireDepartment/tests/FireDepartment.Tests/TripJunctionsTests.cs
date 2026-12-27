using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    // Junctions on the way to the fire (Trip.SetWayThere): the arrival does not change, a junction is driven more slowly,
    // and in road mode the junction metres are counted from the place where the vehicle is on the road.
    public class TripJunctionsTests
    {
        private static VehicleType Engine => Vehicles.All[0];

        private const double Step = 0.01;
        private const double Arrival = 33.0;

        // One metre points: a junction on it counts in full.
        private static RoadPath Dense()
        {
            var points = new RoadPoint[301];
            for (int i = 0; i < points.Length; i++) points[i] = new RoadPoint(i, 0, 0);
            return new RoadPath(points);
        }

        private static readonly IReadOnlyList<(double From, double To)> Junctions = new List<(double From, double To)> { (100, 150) };

        // Normal mode: one engine, a row of one, arrival at 33 s, the fire burns all the time.
        private static Trip Row(IReadOnlyList<(double From, double To)> junctions)
        {
            var trip = new Trip(new[] { Engine }, 0, Arrival);
            trip.SetWayThere(Dense(), null, junctions);
            return trip;
        }

        // Road mode: the engine is on the road at 50 m when the drive starts.
        private static Trip OnRoad(IReadOnlyList<(double From, double To)> junctions)
        {
            var trip = new Trip(new[] { Engine }, 0, Arrival);
            trip.StartOnRoad(new[] { 50.0 });
            trip.SetWayThere(Dense(), null, junctions);
            return trip;
        }

        // The clock when vehicle 0 is OnSite.
        private static double ArrivalTime(Trip trip)
        {
            while (trip.Vehicle(0).Phase != VehiclePhase.OnSite && trip.Elapsed < 120.0) trip.Advance(Step, true);
            return trip.Elapsed;
        }

        // The clock when vehicle 0 first reaches a distance on the way there (in metres of the whole route).
        private static double TimeAt(Trip trip, double metres)
        {
            while (trip.Vehicle(0).Distance < metres && trip.Elapsed < 120.0) trip.Advance(Step, true);
            return trip.Elapsed;
        }

        [Fact]
        public void Arrival_IsTheSameWithAndWithoutJunctions_NormalMode()
        {
            double plain = ArrivalTime(Row(null));
            double with = ArrivalTime(Row(Junctions));

            Assert.Equal(Arrival, plain, 1);
            Assert.Equal(plain, with, 1);
        }

        [Fact]
        public void Arrival_IsTheSameWithAndWithoutJunctions_RoadMode()
        {
            double plain = ArrivalTime(OnRoad(null));
            double with = ArrivalTime(OnRoad(Junctions));

            Assert.Equal(Arrival, plain, 1);
            Assert.Equal(plain, with, 1);
        }

        [Fact]
        public void InsideAJunction_TheVehicleIsSlower_NormalMode()
        {
            Trip plain = Row(null);
            double p100 = TimeAt(plain, 100), p150 = TimeAt(plain, 150), p200 = TimeAt(plain, 200);
            Trip with = Row(Junctions);
            double w100 = TimeAt(with, 100), w150 = TimeAt(with, 150), w200 = TimeAt(with, 200);

            // Same total: the metres inside the junction take longer, the metres after it less.
            Assert.True(w150 - w100 > 1.2 * (p150 - p100), $"inside {w150 - w100} vs plain {p150 - p100}");
            Assert.True(w200 - w150 < p200 - p150, $"after {w200 - w150} vs plain {p200 - p150}");
        }

        [Fact]
        public void InsideAJunction_TheVehicleIsSlower_RoadMode_AtTheRightMetres()
        {
            // The vehicle starts at 50 m; the junction is at 100 to 150 m of the whole route, that is 50 to 100 m of the way from the start.
            Trip plain = OnRoad(null);
            double p100 = TimeAt(plain, 100), p150 = TimeAt(plain, 150), p200 = TimeAt(plain, 200);
            Trip with = OnRoad(Junctions);
            double w100 = TimeAt(with, 100), w150 = TimeAt(with, 150), w200 = TimeAt(with, 200);

            Assert.True(w150 - w100 > 1.2 * (p150 - p100), $"inside {w150 - w100} vs plain {p150 - p100}");
            Assert.True(w200 - w150 < p200 - p150, $"after {w200 - w150} vs plain {p200 - p150}");
        }

        [Fact]
        public void RoadMode_AJunctionThatBeganBeforeTheStart_CountsFromTheStart()
        {
            // The junction is 30 to 80 m of the route; the vehicle starts at 50 m, so only 50 to 80 m are in it. In the shifted path that is 0 to 30 m.
            Trip plain = OnRoad(null);
            Trip with = OnRoad(new List<(double From, double To)> { (30, 80) });
            double p80 = TimeAt(plain, 80), w80 = TimeAt(with, 80);

            Assert.True(w80 > p80 + 0.5, $"with {w80} vs plain {p80}");

            // Beyond the junction the drive is faster, as the same arrival needs. Measured from 100 m on: a point's speed is held
            // close to its neighbour's, so the first metres after the junction still feel it.
            double p100 = TimeAt(plain, 100), w100 = TimeAt(with, 100);
            double p150 = TimeAt(plain, 150), w150 = TimeAt(with, 150);
            Assert.True(w150 - w100 < p150 - p100, $"after {w150 - w100} vs plain {p150 - p100}");
        }

        [Fact]
        public void RoadMode_AJunctionThatBeganBeforeTheStart_IsTheSameAsOneThatBeginsAtTheStart()
        {
            // (30, 80) with the start at 50 m is 0 to 30 m of the way: the same as (50, 80) with the start at 50 m.
            Trip before = OnRoad(new List<(double From, double To)> { (30, 80) });
            Trip atStart = OnRoad(new List<(double From, double To)> { (50, 80) });

            Assert.Equal(TimeAt(atStart, 80), TimeAt(before, 80), 9);
            Assert.Equal(TimeAt(atStart, 200), TimeAt(before, 200), 9);
        }

        [Fact]
        public void RoadMode_AJunctionThatEndedBeforeTheStart_IsLeftOut()
        {
            Trip plain = OnRoad(null);
            Trip with = OnRoad(new List<(double From, double To)> { (20, 40) });

            Assert.Equal(TimeAt(plain, 100), TimeAt(with, 100), 9);
            Assert.Equal(TimeAt(plain, 200), TimeAt(with, 200), 9);
        }

        [Fact]
        public void NullAndEmptyJunctions_GiveTheSameDrive()
        {
            Trip none = Row(null);
            Trip empty = Row(new List<(double From, double To)>());

            Assert.Equal(TimeAt(none, 120), TimeAt(empty, 120), 9);
            Assert.Equal(TimeAt(none, 300), TimeAt(empty, 300), 9);
        }

        [Fact]
        public void BackwardsJunction_IsRefusedInRoadMode()
        {
            var trip = new Trip(new[] { Engine }, 0, Arrival);
            trip.StartOnRoad(new[] { 50.0 });
            Assert.Throws<ArgumentException>(() => trip.SetWayThere(Dense(), null, new List<(double From, double To)> { (150, 100) }));
        }
    }
}
