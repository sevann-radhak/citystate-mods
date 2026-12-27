using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    // Trip.SecondsToGoHome: the seconds until a vehicle starts its way home, checked against the moment it really goes.
    public class TripGoHomeTests
    {
        private static VehicleType Engine => Vehicles.All[0];

        private const double FireOut = 50.0;
        private const double Step = 0.05;

        // Straight way there along +X, way home back along -X. Arrival at 33 s, so the vehicle is on site from 33 s.
        private static RoadPath There() => new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(300, 0, 0) });

        private static RoadPath Home() => new RoadPath(new[] { new RoadPoint(300, 0, 0), new RoadPoint(0, 0, 0) });

        private static double[] Speeds(RoadPath path)
        {
            var result = new double[path.Count];
            for (int i = 0; i < result.Length; i++) result[i] = 14.0;
            return result;
        }

        private static Trip Crew(double extraStay = 0.0, int engines = 1)
        {
            var types = new List<VehicleType>();
            for (int k = 0; k < engines; k++) types.Add(Engine);
            var trip = new Trip(types, 0, 33);
            trip.ExtraStaySeconds = extraStay;
            trip.SetWayThere(There());
            return trip;
        }

        // One step of the clock. The fire burns until FireOut; the way home is set as soon as a vehicle wants to leave.
        private static void Tick(Trip trip, bool wayHomeFails = false)
        {
            bool burning = trip.Elapsed < FireOut;
            trip.Advance(Step, burning);
            if (!burning && trip.NeedsWayHome)
            {
                if (wayHomeFails) trip.SetWayHome(null, null);
                else trip.SetWayHome(Home(), Speeds(Home()));
            }
        }

        // Runs the trip. Reads SecondsToGoHome(0) at the first step at or after probeAt (NaN: no probe) and the clock when vehicle 0 first
        // drives home (NaN: never). endExtraAt: EndExtraStay is called at that clock (NaN: never).
        private static void Play(Trip trip, double probeAt, double endExtraAt, out double seconds, out double departure, bool wayHomeFails = false)
        {
            seconds = double.NaN;
            departure = double.NaN;
            bool ended = false;
            while (trip.Elapsed < 200.0)
            {
                if (!ended && !double.IsNaN(endExtraAt) && trip.Elapsed >= endExtraAt)
                {
                    trip.EndExtraStay();
                    ended = true;
                }
                if (double.IsNaN(seconds) && !double.IsNaN(probeAt) && trip.Elapsed >= probeAt) seconds = trip.SecondsToGoHome(0);
                Tick(trip, wayHomeFails);
                if (double.IsNaN(departure))
                {
                    VehiclePhase phase = trip.Vehicle(0).Phase;
                    if (phase == VehiclePhase.Returning || phase == VehiclePhase.Gone) departure = trip.Elapsed;
                }
                if (!double.IsNaN(departure) && (double.IsNaN(probeAt) || !double.IsNaN(seconds))) break;
            }
        }

        [Fact]
        public void BeforeTheFireIsOut_IsInfinity()
        {
            Trip trip = Crew();
            while (trip.Elapsed < FireOut - 1.0) Tick(trip);

            Assert.True(double.IsPositiveInfinity(trip.SecondsToGoHome(0)));
        }

        [Fact]
        public void AfterPlanning_CountsDownToTheDeparture()
        {
            Play(Crew(), double.NaN, double.NaN, out _, out double departure);

            // Five seconds after the fire is out (out at 50 s, read at the step after it).
            Assert.InRange(departure, 55.0, 55.2);

            Play(Crew(), 52.0, double.NaN, out double seconds, out double again);
            Assert.Equal(departure, again, 9);
            Assert.Equal(departure - 52.0, seconds, 1);
            Assert.True(seconds > 0.0);
        }

        [Fact]
        public void WithExtraStay_CountsToTheLaterDeparture()
        {
            Play(Crew(extraStay: 10.0), 52.0, double.NaN, out double seconds, out double departure);

            Assert.InRange(departure, 65.0, 65.2);
            Assert.Equal(departure - 52.0, seconds, 1);
        }

        [Fact]
        public void AfterEndExtraStay_CountsToTheUsualDeparture()
        {
            Play(Crew(extraStay: 10.0), 52.0, 52.0, out double seconds, out double departure);

            Assert.InRange(departure, 55.0, 55.2);
            Assert.Equal(departure - 52.0, seconds, 1);
        }

        [Fact]
        public void AfterTheDeparture_IsZero()
        {
            Play(Crew(), 60.0, double.NaN, out double seconds, out double departure);

            Assert.True(departure < 60.0);
            Assert.Equal(0.0, seconds, 9);
        }

        [Fact]
        public void TheSecondVehicle_LeavesThreeSecondsAfterTheFirst()
        {
            Trip trip = Crew(engines: 2);
            Play(trip, 52.0, double.NaN, out double first, out double firstDeparture);
            Assert.True(trip.SecondsToGoHome(1) > trip.SecondsToGoHome(0));

            var check = Crew(engines: 2);
            double secondDeparture = double.NaN;
            while (check.Elapsed < 200.0 && double.IsNaN(secondDeparture))
            {
                Tick(check);
                VehiclePhase phase = check.Vehicle(1).Phase;
                if (phase == VehiclePhase.Returning || phase == VehiclePhase.Gone) secondDeparture = check.Elapsed;
            }
            Assert.Equal(3.0, secondDeparture - firstDeparture, 1);
        }

        [Fact]
        public void Removed_IsInfinity()
        {
            Trip trip = Crew();
            trip.Advance(10.0, true);
            trip.Release(0);

            Assert.True(double.IsPositiveInfinity(trip.SecondsToGoHome(0)));
        }

        [Fact]
        public void WithoutAWayHome_TheVehicleIsRemovedWhenItWantsToLeave_AndIsInfinity()
        {
            Trip trip = Crew();
            while (trip.Elapsed < 56.0) Tick(trip, wayHomeFails: true);

            Assert.True(double.IsPositiveInfinity(trip.SecondsToGoHome(0)));
            Assert.Equal(VehiclePhase.Gone, trip.Vehicle(0).Phase);
        }
    }
}
