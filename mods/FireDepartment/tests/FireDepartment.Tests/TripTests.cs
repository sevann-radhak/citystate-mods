using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class TripTests
    {
        private static VehicleType Engine => Vehicles.All[0];

        private static VehicleType Ladder => Vehicles.All[1];

        private static VehicleType Van => new VehicleType("test-van", 5.0, false, call => 1);

        // Straight way there along +X.
        private static RoadPath Route(double length)
        {
            return new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(length, 0, 0) });
        }

        // Way home from the end of Route(300) back along -X.
        private static RoadPath HomeRoute()
        {
            return new RoadPath(new[] { new RoadPoint(300, 0, 0), new RoadPoint(0, 0, 0) });
        }

        private static double[] Speeds(RoadPath path, double speed = 14.0)
        {
            var result = new double[path.Count];
            for (int i = 0; i < result.Length; i++) result[i] = speed;
            return result;
        }

        private static Trip Make(double elapsed, double arrival, params VehicleType[] types)
        {
            return new Trip(types, elapsed, arrival);
        }

        [Fact]
        public void Delay_of_vehicle_k_is_3_times_k()
        {
            Assert.Equal(0.0, Trip.Delay(0));
            Assert.Equal(9.0, Trip.Delay(3));
        }

        [Fact]
        public void Without_a_route_the_vehicles_wait_and_the_clock_runs()
        {
            Trip trip = Make(0, 33, Engine, Engine);
            trip.Advance(40, true);
            Assert.Equal(40.0, trip.Elapsed, 9);
            Assert.Equal(VehiclePhase.Waiting, trip.Vehicle(0).Phase);
            Assert.Equal(VehiclePhase.Waiting, trip.Vehicle(1).Phase);
        }

        [Fact]
        public void A_route_that_arrives_late_shows_the_vehicles_at_the_right_place()
        {
            Trip trip = Make(0, 33, Engine, Engine);
            trip.Advance(40, true);
            trip.SetWayThere(Route(300));

            VehicleState first = trip.Vehicle(0);
            Assert.Equal(VehiclePhase.OnSite, first.Phase);
            Near.Assert(300.0, first.Distance, 1e-6);

            // Gap: half of both lengths (8 m) plus 2 m.
            VehicleState second = trip.Vehicle(1);
            Assert.Equal(VehiclePhase.OnSite, second.Phase);
            Near.Assert(290.0, second.Distance, 1e-6);
        }

        [Fact]
        public void Vehicles_start_3_s_apart_and_arrive_at_arrival_plus_delay()
        {
            Trip trip = Make(0, 33, Engine, Engine);
            trip.SetWayThere(Route(300));

            trip.Advance(2, true); // the crew gets ready
            Assert.Equal(VehiclePhase.Waiting, trip.Vehicle(0).Phase);
            Near.Assert(2.0, trip.SecondsToLeave(0), 1e-9);
            trip.Advance(4, true);
            Assert.Equal(VehiclePhase.Driving, trip.Vehicle(0).Phase);
            Assert.Equal(VehiclePhase.Waiting, trip.Vehicle(1).Phase);

            trip.Advance(29.5, true); // clock 35.5
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(0).Phase);
            Assert.Equal(VehiclePhase.Driving, trip.Vehicle(1).Phase);

            trip.Advance(1.0, true); // clock 36.5
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(1).Phase);
        }

        [Fact]
        public void Fire_still_burning_keeps_the_vehicles_on_site()
        {
            Trip trip = Make(0, 33, Engine);
            trip.SetWayThere(Route(300));
            trip.Advance(33.5, true);
            trip.Advance(100, true);
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(0).Phase);
            Assert.False(trip.NeedsWayHome);
        }

        [Fact]
        public void Vehicles_leave_5_s_after_the_fire_is_out_and_3_s_apart_and_go_home()
        {
            Trip trip = Make(0, 33, Engine, Engine);
            trip.SetWayThere(Route(300));
            trip.Advance(40, true); // both on site at 40 s

            trip.Advance(10, false); // fire out at 50 s
            Assert.True(trip.NeedsWayHome);
            trip.SetWayHome(HomeRoute(), Speeds(HomeRoute()));
            Assert.False(trip.NeedsWayHome);

            trip.Advance(4.9, false); // 54.9 s
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(0).Phase);

            trip.Advance(0.2, false); // 55.1 s: vehicle 0 leaves
            Assert.Equal(VehiclePhase.Returning, trip.Vehicle(0).Phase);
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(1).Phase);

            trip.Advance(3.0, false); // 58.1 s: vehicle 1 leaves
            Assert.Equal(VehiclePhase.Returning, trip.Vehicle(1).Phase);
        }

        [Fact]
        public void A_vehicle_on_the_way_home_is_gone_at_the_end_of_the_route()
        {
            Trip trip = Make(0, 33, Engine);
            trip.SetWayThere(Route(300));
            trip.Advance(33.5, true);
            trip.Advance(10, false);
            trip.SetWayHome(HomeRoute(), Speeds(HomeRoute()));

            trip.Advance(6, false); // leaves at 48.5 s
            Assert.Equal(VehiclePhase.Returning, trip.Vehicle(0).Phase);

            trip.Advance(200, false);
            Assert.Equal(VehiclePhase.Gone, trip.Vehicle(0).Phase);
            Assert.True(trip.IsOver);
        }

        [Fact]
        public void No_route_there_removes_all_vehicles_at_once()
        {
            Trip trip = Make(0, 33, Engine, Ladder);
            trip.SetWayThere(null);
            Assert.True(trip.IsOver);
            Assert.Equal(VehiclePhase.Gone, trip.Vehicle(1).Phase);
        }

        [Fact]
        public void No_way_home_removes_the_vehicle_when_it_wants_to_leave()
        {
            Trip trip = Make(0, 33, Engine);
            trip.SetWayThere(Route(300));
            trip.Advance(33.5, true);
            trip.SetWayHome(null, null);
            trip.Advance(10, false); // fire out at 43.5 s, wants to leave at 48.5 s
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(0).Phase);

            trip.Advance(4.9, false); // 48.4 s
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(0).Phase);

            trip.Advance(0.2, false); // 48.6 s
            Assert.Equal(VehiclePhase.Gone, trip.Vehicle(0).Phase);
        }

        [Fact]
        public void A_fire_loaded_after_arrival_starts_on_site_and_one_loaded_before_is_driving()
        {
            Trip late = Make(40, 33, Engine, Engine);
            late.SetWayThere(Route(300));
            Assert.Equal(VehiclePhase.OnSite, late.Vehicle(0).Phase);
            Assert.Equal(VehiclePhase.OnSite, late.Vehicle(1).Phase);

            Trip early = Make(20, 33, Engine);
            early.SetWayThere(Route(300));
            Assert.Equal(VehiclePhase.Driving, early.Vehicle(0).Phase);
        }

        [Fact]
        public void Bad_seconds_count_as_0()
        {
            Trip trip = Make(0, 33, Engine);
            trip.SetWayThere(Route(300));
            trip.Advance(0, true);
            trip.Advance(double.NaN, true);
            trip.Advance(-5, true);
            trip.Advance(double.PositiveInfinity, true);
            Assert.Equal(0.0, trip.Elapsed);
            // At 0 s the crew gets ready.
            Assert.Equal(VehiclePhase.Waiting, trip.Vehicle(0).Phase);
        }

        [Fact]
        public void One_step_of_1000_s_puts_the_vehicles_on_site()
        {
            Trip trip = Make(0, 33, Engine, Engine);
            trip.SetWayThere(Route(300));
            trip.Advance(1000, true);
            Assert.Equal(1000.0, trip.Elapsed, 9);
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(0).Phase);
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(1).Phase);
        }

        [Theory]
        [InlineData(33, 50)]
        [InlineData(33, 300)]
        [InlineData(60, 300)]
        [InlineData(120, 3000)]
        [InlineData(240, 50)]
        [InlineData(240, 3000)]
        public void Two_vehicles_keep_the_gap_and_no_vehicle_goes_back(double arrival, double length)
        {
            Trip trip = Make(0, arrival, Engine, Engine);
            trip.SetWayThere(Route(length));

            double gap = (Engine.Length + Engine.Length) / 2.0 + 2.0;
            double[] last = { double.NaN, double.NaN };
            for (double clock = 0; clock <= arrival + 10; clock += 0.5)
            {
                trip.Advance(0.5, true);
                VehicleState first = trip.Vehicle(0);
                VehicleState second = trip.Vehicle(1);

                for (int k = 0; k < 2; k++)
                {
                    VehicleState state = trip.Vehicle(k);
                    if (state.Phase == VehiclePhase.Waiting) continue;
                    if (!double.IsNaN(last[k])) Assert.True(state.Distance >= last[k] - 1e-9, $"vehicle {k} went back at {trip.Elapsed} s");
                    last[k] = state.Distance;
                }

                if (second.Phase != VehiclePhase.Waiting)
                {
                    Assert.True(first.Phase != VehiclePhase.Waiting);
                    Assert.True(second.Distance <= first.Distance - gap + 1e-6, $"gap broken at {trip.Elapsed} s");
                }
            }
        }

        [Fact]
        public void An_invented_vehicle_type_drives_waits_its_turn_and_goes_home()
        {
            Trip trip = Make(0, 33, Van, Engine);
            trip.SetWayThere(Route(300));
            trip.Advance(33.5, true);
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(0).Phase);
            Assert.Equal(VehiclePhase.Driving, trip.Vehicle(1).Phase);

            // Gap behind the van: (5 + 8) / 2 + 2 = 8.5 m.
            trip.Advance(3.5, true); // 37 s
            Assert.Equal(VehiclePhase.OnSite, trip.Vehicle(1).Phase);
            Near.Assert(291.5, trip.Vehicle(1).Distance, 1e-6);

            trip.Advance(10, false);
            trip.SetWayHome(HomeRoute(), Speeds(HomeRoute()));
            trip.Advance(200, false);
            Assert.True(trip.IsOver);
        }

        // Phases in their order; a vehicle never goes back to an earlier phase.
        private static int Rank(VehiclePhase phase)
        {
            switch (phase)
            {
                case VehiclePhase.Waiting: return 0;
                case VehiclePhase.Ready: return 0;
                case VehiclePhase.Driving: return 1;
                case VehiclePhase.OnSite: return 2;
                case VehiclePhase.Returning: return 3;
                default: return 4;
            }
        }

        [Fact]
        public void A_trip_with_two_curves_and_a_way_home_keeps_its_order_and_ends()
        {
            // About 390 m with two corners; the way home runs back 3 m to the side.
            var route = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(180, 0, 0), new RoadPoint(200, 0, 20), new RoadPoint(200, 0, 200) });
            var home = new RoadPath(new[] { new RoadPoint(203, 0, 200), new RoadPoint(203, 0, 20), new RoadPoint(183, 0, 3), new RoadPoint(0, 0, 3) });
            const double step = 0.05;
            double maxMove = DriveTimes.MaxSpeed * step + 1e-9;

            var trip = new Trip(new[] { Engine, Engine }, 0, 40);
            trip.SetWayThere(route);

            var lastRank = new[] { 0, 0 };
            var lastPath = new RoadPath[2];
            var lastDistance = new double[2];
            bool homeSet = false;

            for (int n = 0; n < 4000 && !trip.IsOver; n++)
            {
                trip.Advance(step, trip.Elapsed < 60.0); // fire out after 60 s
                if (!homeSet && trip.NeedsWayHome)
                {
                    trip.SetWayHome(home, Speeds(home));
                    homeSet = true;
                }

                for (int k = 0; k < 2; k++)
                {
                    VehicleState state = trip.Vehicle(k);
                    int rank = Rank(state.Phase);
                    Assert.True(rank >= lastRank[k], $"vehicle {k} went from rank {lastRank[k]} to {rank} at {trip.Elapsed} s");

                    // On the same path, a vehicle moves forward by at most the top speed in one step.
                    bool moving = state.Phase == VehiclePhase.Driving || state.Phase == VehiclePhase.OnSite || state.Phase == VehiclePhase.Returning;
                    if (moving && lastPath[k] == state.Path && state.Path != null)
                    {
                        double move = state.Distance - lastDistance[k];
                        Assert.True(move >= -1e-9, $"vehicle {k} went back by {-move} m at {trip.Elapsed} s");
                        Assert.True(move <= maxMove, $"vehicle {k} moved {move} m in one step at {trip.Elapsed} s");
                    }

                    // In the row on the way there, a vehicle keeps its gap of 10 m to the one before.
                    if (k == 1 && state.Path == route && trip.Vehicle(0).Path == route
                        && state.Phase != VehiclePhase.Waiting && trip.Vehicle(0).Phase != VehiclePhase.Waiting)
                    {
                        Assert.True(state.Distance <= trip.Vehicle(0).Distance - 10.0 + 1e-6, $"gap broken at {trip.Elapsed} s");
                    }

                    lastRank[k] = rank;
                    lastPath[k] = state.Path;
                    lastDistance[k] = state.Distance;
                }
            }

            Assert.True(homeSet);
            Assert.True(trip.IsOver);
            Assert.Equal(VehiclePhase.Gone, trip.Vehicle(0).Phase);
            Assert.Equal(VehiclePhase.Gone, trip.Vehicle(1).Phase);
        }
    }
}
