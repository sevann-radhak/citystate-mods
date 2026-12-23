using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class DispatchTests
    {
        private const int Own = 4;
        private const int Other = 9;
        private const double Now = 0.0;

        // Forecast with a fire distance and the game estimate of 55 s. Free roads: arrival 33 s at distance 0.
        private static FireForecast Forecast(double distance, int floors, double quality, NoCover cover = NoCover.None)
        {
            return FireRules.Forecast(distance, 55.0, floors, quality, cover);
        }

        // Others are asked: this records it, and gives the stations in the list.
        private sealed class Others
        {
            private readonly IReadOnlyList<StationOffer> _offers;

            public Others(params StationOffer[] offers)
            {
                _offers = offers;
            }

            public bool Asked { get; private set; }

            public IReadOnlyList<StationOffer> Get()
            {
                Asked = true;
                return _offers;
            }

            public Func<IReadOnlyList<StationOffer>> Func => Get;
        }

        private static void AssertSameForecast(FireForecast expected, FireForecast actual)
        {
            Near.Assert(expected.Arrival, actual.Arrival, 1e-9);
            Near.Assert(expected.Control, actual.Control, 1e-9);
            Near.Assert(expected.Limit, actual.Limit, 1e-9);
            Assert.Equal(expected.Saved, actual.Saved);
        }

        [Fact]
        public void Moderate_fire_with_own_station_at_quality_100_sends_one_engine()
        {
            StationOffer own = new StationOffer(Own, 100.0, Forecast(0.0, 2, 100.0));
            var others = new Others();
            Dispatch d = Dispatch.Plan(FireLevel.Moderate, 2, own, others.Func, new Fleet(), Now);

            Assert.Single(d.Crews);
            Crew crew = d.Crews[0];
            Assert.Equal(Own, crew.Station);
            Assert.Equal(1, crew.Engines);
            Assert.Equal(0, crew.Ladders);
            Assert.Equal(0.0, crew.Departure, 9);
            Near.Assert(33.0, crew.Arrival, 1e-9);
            AssertSameForecast(own.Forecast, d.Forecast);
            Assert.False(others.Asked);
            Assert.False(d.AllBusy);
        }

        [Fact]
        public void Moderate_fire_with_7_floors_sends_a_ladder()
        {
            StationOffer own = new StationOffer(Own, 100.0, Forecast(0.0, 7, 100.0));
            Dispatch d = Dispatch.Plan(FireLevel.Moderate, 7, own, new Others().Func, new Fleet(), Now);

            Assert.Single(d.Crews);
            Assert.Equal(1, d.Crews[0].Engines);
            Assert.Equal(1, d.Crews[0].Ladders);
        }

        [Fact]
        public void Large_fire_with_4_floors_sends_2_engines_and_1_ladder()
        {
            StationOffer own = new StationOffer(Own, 100.0, Forecast(0.0, 4, 100.0));
            Dispatch d = Dispatch.Plan(FireLevel.Large, 4, own, new Others().Func, new Fleet(), Now);

            Assert.Single(d.Crews);
            Assert.Equal(2, d.Crews[0].Engines);
            Assert.Equal(1, d.Crews[0].Ladders);
        }

        [Fact]
        public void Large_fire_at_station_of_quality_40_takes_control_times_3_halves()
        {
            StationOffer own = new StationOffer(Own, 40.0, Forecast(0.0, 4, 40.0));
            Dispatch d = Dispatch.Plan(FireLevel.Large, 4, own, new Others().Func, new Fleet(), Now);

            Assert.Single(d.Crews);
            Assert.Equal(1, d.Crews[0].Engines);
            Assert.Equal(1, d.Crews[0].Ladders);
            // Needed 3 units (2 engines and 1 ladder), sent 2: factor 3 / 2.
            Near.Assert(own.Forecast.Control * 3.0 / 2.0, d.Forecast.Control, 1e-9);
        }

        [Fact]
        public void Second_moderate_fire_with_one_engine_out_sends_the_free_engine_at_once()
        {
            var fleet = new Fleet();
            fleet.Send(Own, false, 200.0);
            StationOffer own = new StationOffer(Own, 100.0, Forecast(0.0, 2, 100.0));
            Dispatch d = Dispatch.Plan(FireLevel.Moderate, 2, own, new Others().Func, fleet, Now);

            Assert.Single(d.Crews);
            Assert.Equal(1, d.Crews[0].Engines);
            Assert.Equal(0.0, d.Crews[0].Departure, 9);
        }

        [Fact]
        public void With_both_engines_out_until_100_the_crew_leaves_at_100_and_the_building_is_lost_when_it_was_saved()
        {
            var fleet = new Fleet();
            fleet.Send(Own, false, 100.0);
            fleet.Send(Own, false, 100.0);
            StationOffer own = new StationOffer(Own, 100.0, Forecast(0.0, 2, 100.0));
            var others = new Others();
            Dispatch d = Dispatch.Plan(FireLevel.Moderate, 2, own, others.Func, fleet, Now);

            Assert.Single(d.Crews);
            Assert.Equal(Own, d.Crews[0].Station);
            Near.Assert(100.0, d.Crews[0].Departure, 1e-9);
            Near.Assert(100.0 + 33.0, d.Crews[0].Arrival, 1e-9);
            Assert.False(d.Forecast.Saved); // 133 + 14 s is after the limit of 106 s
            Assert.True(d.AllBusy);
            Assert.True(others.Asked);
        }

        [Fact]
        public void With_both_engines_out_a_free_station_that_arrives_sooner_is_chosen()
        {
            var fleet = new Fleet();
            fleet.Send(Own, false, 100.0);
            fleet.Send(Own, false, 100.0);

            // Own: distance 600 m, arrival 55.5 s. Other: at the fire, arrival 33 s.
            StationOffer own = new StationOffer(Own, 100.0, Forecast(600.0, 2, 100.0));
            StationOffer other = new StationOffer(Other, 100.0, Forecast(0.0, 2, 100.0));
            Dispatch d = Dispatch.Plan(FireLevel.Moderate, 2, own, new Others(other).Func, fleet, Now);

            Assert.Single(d.Crews);
            Assert.Equal(Other, d.Crews[0].Station);
            Assert.Equal(0.0, d.Crews[0].Departure, 9);
            Assert.False(d.AllBusy);
        }

        [Fact]
        public void Extreme_fire_sends_a_second_crew_from_a_station_within_1_5_times_the_arrival()
        {
            StationOffer own = new StationOffer(Own, 100.0, Forecast(0.0, 4, 100.0));
            StationOffer other = new StationOffer(Other, 100.0, Forecast(300.0, 4, 100.0)); // arrival 44.25 s
            Dispatch d = Dispatch.Plan(FireLevel.Extreme, 4, own, new Others(other).Func, new Fleet(), Now);

            Assert.Equal(2, d.Crews.Count);
            Assert.Equal(Own, d.Crews[0].Station);
            Assert.Equal(2, d.Crews[0].Engines);
            Assert.Equal(Other, d.Crews[1].Station);
            Assert.Equal(1, d.Crews[1].Engines);
            Assert.True(d.Crews[1].Arrival >= d.Crews[0].Arrival, "a second crew never arrives before the first");
        }

        [Fact]
        public void Extreme_fire_sends_no_second_crew_from_a_station_farther_than_1_5_times_the_arrival()
        {
            StationOffer own = new StationOffer(Own, 100.0, Forecast(0.0, 4, 100.0));
            StationOffer far = new StationOffer(Other, 100.0, Forecast(600.0, 4, 100.0)); // arrival 55.5 s, over 49.5 s
            Dispatch d = Dispatch.Plan(FireLevel.Extreme, 4, own, new Others(far).Func, new Fleet(), Now);

            Assert.Single(d.Crews);
            // Needed 3 engines and 1 ladder (4 units), sent 2 engines and 1 ladder (3 units): factor 4 / 3.
            Near.Assert(own.Forecast.Control * 4.0 / 3.0, d.Forecast.Control, 1e-9);
        }

        [Fact]
        public void Without_a_station_there_are_no_crews_and_nothing_is_busy()
        {
            StationOffer own = new StationOffer(Own, 100.0, Forecast(0.0, 2, 100.0, NoCover.NoStation));
            var fleet = new Fleet();
            var others = new Others();
            Dispatch d = Dispatch.Plan(FireLevel.Moderate, 2, own, others.Func, fleet, Now);

            Assert.Empty(d.Crews);
            AssertSameForecast(own.Forecast, d.Forecast);
            Assert.Equal(NoCover.NoStation, d.Forecast.NoCover);
            Assert.False(others.Asked);
            Assert.Empty(fleet.Busy);
            Assert.False(d.AllBusy);
        }

        [Fact]
        public void Units_are_busy_until_the_end_of_the_fire_and_the_way_home_then_free()
        {
            const double now = 500.0;
            var fleet = new Fleet();
            StationOffer own = new StationOffer(Own, 100.0, Forecast(0.0, 2, 100.0));
            Dispatch.Plan(FireLevel.Moderate, 2, own, new Others().Func, fleet, now);

            // Saved at arrival + control = 47 s. Home: 47 s + 33 s / 0.6 = 102 s after the start.
            Assert.Single(fleet.Busy);
            Near.Assert(now + 102.0, fleet.Busy[0].Until, 1e-6);
            Assert.Equal(1, fleet.Free(Own, false, 100.0, now + 101.0));
            Assert.Equal(2, fleet.Free(Own, false, 100.0, now + 102.0));
        }
    }
}
