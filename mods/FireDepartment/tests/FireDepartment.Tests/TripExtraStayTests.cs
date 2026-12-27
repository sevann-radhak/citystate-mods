using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class TripExtraStayTests
    {
        private static VehicleType Engine => Vehicles.All[0];

        // The loop looks every 0.05 s, and a leave shows at the first look after its time: up to 0.1 s late. 58 s and 65 s stay apart.
        private const double Tolerance = 0.2;

        // Straight way there along +X, way home back along -X.
        private static RoadPath Route() => new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(300, 0, 0) });

        private static RoadPath HomeRoute() => new RoadPath(new[] { new RoadPoint(300, 0, 0), new RoadPoint(0, 0, 0) });

        private static double[] Speeds(RoadPath path)
        {
            var result = new double[path.Count];
            for (int i = 0; i < result.Length; i++) result[i] = 14.0;
            return result;
        }

        // Crews on site at 36 s at the latest (arrival 33 s). The fire is burning until 50 s, out from then on.
        private static Trip Crew(int engines, double extraStay = 0.0, double gap = 3.0)
        {
            var types = new List<VehicleType>();
            for (int k = 0; k < engines; k++) types.Add(Engine);
            var trip = new Trip(types, 0, 33);
            trip.ExtraStaySeconds = extraStay;
            trip.DepartureGapSeconds = gap;
            trip.SetWayThere(Route());
            return trip;
        }

        // Runs the trip with the fire out at 50 s. endAt: when EndExtraStay is called (NaN: never). homeFails: no way home.
        // Returns, for each vehicle, the clock when it first leaves for home (or is removed without a way home), in steps of 0.05 s.
        private static double[] LeaveTimes(Trip trip, double endAt = double.NaN, bool homeFails = false)
        {
            const double step = 0.05;
            var leaves = new double[trip.Count];
            for (int k = 0; k < leaves.Length; k++) leaves[k] = double.NaN;

            bool homeSet = false;
            bool ended = false;
            for (int n = 0; n < 20000 && trip.Elapsed < 250.0; n++)
            {
                bool burning = trip.Elapsed < 50.0;
                if (!double.IsNaN(endAt) && !ended && trip.Elapsed >= endAt - 1e-9)
                {
                    trip.EndExtraStay();
                    ended = true;
                }

                trip.Advance(step, burning);
                if (!burning && !homeSet && trip.NeedsWayHome)
                {
                    if (homeFails) trip.SetWayHome(null, null);
                    else trip.SetWayHome(HomeRoute(), Speeds(HomeRoute()));
                    homeSet = true;
                }

                for (int k = 0; k < leaves.Length; k++)
                {
                    VehiclePhase phase = trip.Vehicle(k).Phase;
                    if (double.IsNaN(leaves[k]) && (phase == VehiclePhase.Returning || phase == VehiclePhase.Gone))
                    {
                        leaves[k] = trip.Elapsed;
                    }
                }
                if (trip.IsOver) break;
            }
            return leaves;
        }

        [Fact]
        public void By_default_the_last_vehicle_has_no_extra_stay_and_the_gap_is_3_seconds()
        {
            var trip = new Trip(new[] { Engine }, 0, 33);
            Assert.Equal(0.0, trip.ExtraStaySeconds);
            Assert.Equal(3.0, trip.DepartureGapSeconds);
        }

        [Fact]
        public void Bad_values_for_the_stay_and_the_gap_count_as_0()
        {
            var trip = new Trip(new[] { Engine }, 0, 33);
            trip.ExtraStaySeconds = -5;
            trip.DepartureGapSeconds = double.NaN;
            Assert.Equal(0.0, trip.ExtraStaySeconds);
            Assert.Equal(0.0, trip.DepartureGapSeconds);

            trip.ExtraStaySeconds = double.PositiveInfinity;
            Assert.Equal(0.0, trip.ExtraStaySeconds);
        }

        [Fact]
        public void With_the_defaults_the_vehicles_leave_at_5_s_and_8_s_after_the_fire_is_out()
        {
            // Stay of 5 s after the fire is out at 50 s: the first at 55 s, the second 3 s later.
            double[] leaves = LeaveTimes(Crew(2));
            Near.Assert(55.0, leaves[0], Tolerance);
            Near.Assert(58.0, leaves[1], Tolerance);
        }

        [Fact]
        public void The_last_vehicle_stays_the_extra_time_and_the_others_leave_as_usual()
        {
            // Last vehicle: 5 s + 10 s = 65 s. The first leaves at 55 s, and the gap of 3 s is kept.
            Trip trip = Crew(2, extraStay: 10);
            double[] leaves = LeaveTimes(trip);

            Near.Assert(55.0, leaves[0], Tolerance);
            Near.Assert(65.0, leaves[1], Tolerance);
            Assert.True(trip.IsOver);
        }

        [Fact]
        public void While_the_last_vehicle_stays_the_trip_is_not_over()
        {
            Trip trip = Crew(2, extraStay: 10);
            trip.Advance(40, true); // both on site
            trip.Advance(10, false); // fire out at 50 s
            trip.SetWayHome(HomeRoute(), Speeds(HomeRoute()));
            trip.Advance(12, false); // 62 s: the first has left at 55 s, the last stays until 65 s
            Assert.Equal(VehiclePhase.Returning, trip.Vehicle(0).Phase);
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(1).Phase);
            Assert.False(trip.IsOver);
        }

        [Fact]
        public void Ending_the_stay_of_a_truck_waiting_on_site_starts_its_way_home_in_the_same_update()
        {
            // One truck, extra 25 s: it would leave at 80 s. At 79.9 s it still waits on site; EndExtraStay starts the way home now.
            Trip trip = Crew(1, extraStay: 25);
            trip.Advance(40, true);
            trip.Advance(10, false); // fire out at 50 s
            trip.SetWayHome(HomeRoute(), Speeds(HomeRoute()));
            trip.Advance(29.9, false);
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(0).Phase);

            trip.EndExtraStay(); // no Advance: the phase is already the way home
            Assert.Equal(VehiclePhase.Returning, trip.Vehicle(0).Phase);
            Near.Assert(0.0, trip.Vehicle(0).Distance, 0.5);
        }

        [Fact]
        public void Ending_the_stay_of_the_last_of_two_starts_its_way_home_in_the_same_update()
        {
            // Two trucks, extra 10 s: the first leaves at 55 s, the last would leave at 65 s. At 60 s the last waits on site,
            // and its leave is due at 58 s (after the first and the gap), so it is Returning at once.
            Trip trip = Crew(2, extraStay: 10);
            trip.Advance(40, true);
            trip.Advance(10, false);
            trip.SetWayHome(HomeRoute(), Speeds(HomeRoute()));
            trip.Advance(10, false); // 60 s
            Assert.Equal(VehiclePhase.Returning, trip.Vehicle(0).Phase);
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(1).Phase);

            trip.EndExtraStay();
            Assert.Equal(VehiclePhase.Returning, trip.Vehicle(1).Phase);
        }

        [Fact]
        public void The_others_leave_at_the_set_gap_of_5_seconds()
        {
            // Three vehicles, extra 0: 55 s, 60 s, 65 s.
            double[] leaves = LeaveTimes(Crew(3, gap: 5));
            Near.Assert(55.0, leaves[0], Tolerance);
            Near.Assert(60.0, leaves[1], Tolerance);
            Near.Assert(65.0, leaves[2], Tolerance);
        }

        [Fact]
        public void The_set_gap_and_the_extra_stay_together()
        {
            // Gap 8 s, extra 10 s: the first 55 s, the second 63 s, the last max(65, 63 + 8) = 71 s.
            double[] leaves = LeaveTimes(Crew(3, extraStay: 10, gap: 8));
            Near.Assert(55.0, leaves[0], Tolerance);
            Near.Assert(63.0, leaves[1], Tolerance);
            Near.Assert(71.0, leaves[2], Tolerance);
        }

        [Fact]
        public void A_single_vehicle_stays_the_extra_time_too()
        {
            double[] leaves = LeaveTimes(Crew(1, extraStay: 25));
            Near.Assert(80.0, leaves[0], Tolerance);
        }

        [Fact]
        public void A_zero_gap_lets_the_vehicles_leave_together()
        {
            double[] leaves = LeaveTimes(Crew(2, gap: 0));
            Near.Assert(55.0, leaves[0], Tolerance);
            Near.Assert(55.0, leaves[1], Tolerance);
        }

        [Fact]
        public void Ending_the_stay_early_makes_the_last_vehicle_leave_at_the_usual_time()
        {
            // Stay ends at 52 s: the last vehicle leaves at max(55 s, 55 s + 3 s gap) = 58 s, not 65 s.
            double[] leaves = LeaveTimes(Crew(2, extraStay: 10), endAt: 52);
            Near.Assert(55.0, leaves[0], Tolerance);
            Near.Assert(58.0, leaves[1], Tolerance);
        }

        [Fact]
        public void Ending_the_stay_before_the_fire_is_out_applies_at_the_usual_time()
        {
            double[] leaves = LeaveTimes(Crew(2, extraStay: 10), endAt: 40);
            Near.Assert(55.0, leaves[0], Tolerance);
            Near.Assert(58.0, leaves[1], Tolerance);
        }

        [Fact]
        public void Ending_the_stay_after_the_last_vehicle_left_changes_nothing()
        {
            // The last vehicle leaves at 65 s; ending at 66 s is too late for it.
            double[] leaves = LeaveTimes(Crew(2, extraStay: 10), endAt: 66);
            Near.Assert(65.0, leaves[1], Tolerance);
        }

        [Fact]
        public void Ending_the_stay_with_no_vehicle_does_nothing_and_does_not_throw()
        {
            var trip = new Trip(new VehicleType[0], 0, 33);
            trip.EndExtraStay();
            Assert.Equal(0, trip.Count);
            Assert.True(trip.IsOver);
        }

        [Fact]
        public void Without_a_way_home_the_last_vehicle_is_removed_after_its_extra_stay()
        {
            double[] leaves = LeaveTimes(Crew(2, extraStay: 10), homeFails: true);
            Near.Assert(55.0, leaves[0], Tolerance);
            Near.Assert(65.0, leaves[1], Tolerance);
        }

        [Fact]
        public void Without_a_way_home_ending_the_stay_early_removes_the_last_vehicle_at_the_usual_time()
        {
            double[] leaves = LeaveTimes(Crew(2, extraStay: 10), endAt: 52, homeFails: true);
            Near.Assert(55.0, leaves[0], Tolerance);
            Near.Assert(55.0, leaves[1], Tolerance); // no way home: removed at the usual time, which is already past
        }

        [Fact]
        public void The_extra_stay_and_the_gap_do_not_change_the_way_there()
        {
            Trip plain = Crew(3);
            Trip changed = Crew(3, extraStay: 40, gap: 8);
            for (int n = 0; n < 40; n++)
            {
                plain.Advance(0.5, true);
                changed.Advance(0.5, true);
                for (int k = 0; k < 3; k++)
                {
                    Assert.Equal(plain.Vehicle(k).Phase, changed.Vehicle(k).Phase);
                    Near.Assert(plain.Vehicle(k).Distance, changed.Vehicle(k).Distance, 1e-9);
                }
            }
        }
    }
}
