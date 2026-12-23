using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class DispatchNearTests
    {
        private const int Own = 4;
        private const int NearStation = 9;
        private const int Other = 12;
        private const double Now = 0.0;

        // Own station at quality 100, a fire at distance 0 (free roads).
        private static StationOffer OwnOffer(int floors = 4)
        {
            return new StationOffer(Own, 100.0, FireRules.Forecast(0.0, 55.0, floors, 100.0, NoCover.None));
        }

        private static IReadOnlyList<StationOffer> OtherOffers()
        {
            return new List<StationOffer> { new StationOffer(Other, 100.0, FireRules.Forecast(0.0, 55.0, 4, 100.0, NoCover.None)) };
        }

        // Own engines busy until 40 s: the first unit of the station is free at 40 s.
        private static Fleet BusyFleet(int engines)
        {
            var fleet = new Fleet();
            for (int i = 0; i < engines; i++) fleet.Send(Own, false, 40.0);
            return fleet;
        }

        [Fact]
        public void A_crew_on_its_way_home_that_is_10_s_sooner_takes_the_fire()
        {
            StationOffer own = OwnOffer();
            var near = new[] { new NearOffer(7, NearStation, 2, 1, own.Forecast.Arrival - 10.0) };
            Dispatch d = Dispatch.Plan(FireLevel.Large, 4, own, () => new List<StationOffer>(), new Fleet(), Now, near);

            Assert.Equal(7, d.Crews[0].Near);
            Assert.Equal(NearStation, d.Crews[0].Station);
            Assert.Equal(2, d.Crews[0].Engines);
            Assert.Equal(1, d.Crews[0].Ladders);
            Assert.Equal(0.0, d.Crews[0].Departure, 9);
            Near.Assert(own.Forecast.Arrival - 10.0, d.Crews[0].Arrival, 1e-9);
            Near.Assert(own.Forecast.Arrival - 10.0, d.Forecast.Arrival, 1e-9);
        }

        [Fact]
        public void A_crew_that_is_less_than_10_s_sooner_does_not_take_the_fire()
        {
            StationOffer own = OwnOffer();
            var near = new[] { new NearOffer(7, NearStation, 2, 1, own.Forecast.Arrival - 9.5) };
            Dispatch d = Dispatch.Plan(FireLevel.Large, 4, own, () => new List<StationOffer>(), new Fleet(), Now, near);

            Assert.Single(d.Crews);
            Assert.Equal(-1, d.Crews[0].Near);
            Assert.Equal(Own, d.Crews[0].Station);
        }

        [Fact]
        public void Offers_without_an_engine_or_with_a_bad_arrival_are_ignored()
        {
            StationOffer own = OwnOffer();
            var near = new[]
            {
                new NearOffer(1, NearStation, 0, 1, 1.0),
                new NearOffer(2, NearStation, 2, 1, double.NaN),
                new NearOffer(3, NearStation, 2, 1, -5.0),
            };
            Dispatch d = Dispatch.Plan(FireLevel.Large, 4, own, () => new List<StationOffer>(), new Fleet(), Now, near);

            Assert.Single(d.Crews);
            Assert.Equal(-1, d.Crews[0].Near);
        }

        [Fact]
        public void The_offer_with_the_smallest_arrival_is_taken()
        {
            StationOffer own = OwnOffer();
            var near = new[]
            {
                new NearOffer(1, NearStation, 2, 1, own.Forecast.Arrival - 12.0),
                new NearOffer(2, Other, 2, 1, own.Forecast.Arrival - 20.0),
            };
            Dispatch d = Dispatch.Plan(FireLevel.Large, 4, own, () => new List<StationOffer>(), new Fleet(), Now, near);

            Assert.Equal(2, d.Crews[0].Near);
            Assert.Equal(Other, d.Crews[0].Station);
        }

        [Fact]
        public void Engines_and_ladders_still_missing_come_from_the_own_station()
        {
            StationOffer own = OwnOffer();
            double nearArrival = own.Forecast.Arrival - 10.0;
            var near = new[] { new NearOffer(7, NearStation, 1, 0, nearArrival) };
            Dispatch d = Dispatch.Plan(FireLevel.Large, 4, own, () => new List<StationOffer>(), new Fleet(), Now, near);

            Assert.Equal(2, d.Crews.Count);
            Assert.Equal(7, d.Crews[0].Near);
            Assert.Equal(1, d.Crews[0].Engines);
            Assert.Equal(0, d.Crews[0].Ladders);

            // The own station adds 1 engine and 1 ladder; it comes when the near crew comes, not before the first station.
            Assert.Equal(Own, d.Crews[1].Station);
            Assert.Equal(-1, d.Crews[1].Near);
            Assert.Equal(1, d.Crews[1].Engines);
            Assert.Equal(1, d.Crews[1].Ladders);
            Near.Assert(own.Forecast.Arrival, d.Crews[1].Arrival, 1e-9);
            Near.Assert(0.0, d.Crews[1].Departure, 1e-9);
            Near.Assert(nearArrival, d.Forecast.Arrival, 1e-9);
        }

        [Fact]
        public void No_crew_is_added_from_the_own_station_while_it_waits()
        {
            StationOffer own = OwnOffer();
            Fleet fleet = BusyFleet(2); // the own engines come home in 40 s: the wait is 40 s
            double wait = 40.0 - Now;
            var near = new[] { new NearOffer(7, NearStation, 1, 0, own.Forecast.Arrival + wait - 10.0) };
            // No other station: the own station stays the first one, and it waits.
            Dispatch d = Dispatch.Plan(FireLevel.Large, 4, own, () => new List<StationOffer>(), fleet, Now, near);

            Assert.Single(d.Crews);
            Assert.Equal(7, d.Crews[0].Near);
        }

        [Fact]
        public void The_control_factor_uses_the_units_that_really_go()
        {
            StationOffer own = OwnOffer();
            double nearArrival = own.Forecast.Arrival - 10.0;

            // All units of the crew and the own station: needed 3, sent 3.
            var full = new[] { new NearOffer(7, NearStation, 2, 1, nearArrival) };
            Dispatch all = Dispatch.Plan(FireLevel.Large, 4, own, () => new List<StationOffer>(), new Fleet(), Now, full);
            Near.Assert(own.Forecast.Control, all.Forecast.Control, 1e-9);

            // One engine comes and the own station waits: needed 3, sent 1.
            var one = new[] { new NearOffer(7, NearStation, 1, 0, nearArrival) };
            Dispatch few = Dispatch.Plan(FireLevel.Large, 4, own, () => new List<StationOffer>(), BusyFleet(2), Now, one);
            Near.Assert(own.Forecast.Control * 2.0, few.Forecast.Control, 1e-9);
        }

        [Fact]
        public void A_helper_for_extreme_fires_never_arrives_before_the_first_crew()
        {
            StationOffer own = OwnOffer();
            // One own engine is still out, so the crew on its way home and the own station give 2 engines; a helper gives the third.
            Fleet fleet = BusyFleet(1);
            var near = new[] { new NearOffer(7, NearStation, 1, 1, own.Forecast.Arrival - 10.0) };
            Dispatch d = Dispatch.Plan(FireLevel.Extreme, 4, own, OtherOffers, fleet, Now, near);

            Assert.Equal(7, d.Crews[0].Near);
            foreach (Crew crew in d.Crews)
            {
                Assert.True(crew.Arrival >= d.Forecast.Arrival - 1e-9, "no crew arrives before the fire");
            }
            Assert.Equal(Other, d.Crews[d.Crews.Count - 1].Station);
            Assert.True(d.Crews[d.Crews.Count - 1].Arrival >= own.Forecast.Arrival - 1e-9);
        }

        [Fact]
        public void Without_near_offers_the_result_is_the_same_for_every_level()
        {
            foreach (FireLevel level in new[] { FireLevel.Moderate, FireLevel.Large, FireLevel.Extreme })
            {
                foreach (int floors in new[] { 2, 7 })
                {
                    for (int busy = 0; busy <= 3; busy++)
                    {
                        Dispatch plain = Dispatch.Plan(level, floors, OwnOffer(floors), OtherOffers, BusyFleet(busy), Now);
                        Dispatch none = Dispatch.Plan(level, floors, OwnOffer(floors), OtherOffers, BusyFleet(busy), Now, null);
                        Dispatch empty = Dispatch.Plan(level, floors, OwnOffer(floors), OtherOffers, BusyFleet(busy), Now, new List<NearOffer>());

                        AssertSame(plain, none);
                        AssertSame(plain, empty);
                    }
                }
            }
        }

        private static void AssertSame(Dispatch expected, Dispatch actual)
        {
            Assert.Equal(expected.Crews.Count, actual.Crews.Count);
            for (int i = 0; i < expected.Crews.Count; i++)
            {
                Crew a = expected.Crews[i], b = actual.Crews[i];
                Assert.Equal(a.Station, b.Station);
                Assert.Equal(a.Engines, b.Engines);
                Assert.Equal(a.Ladders, b.Ladders);
                Near.Assert(a.Departure, b.Departure, 1e-9);
                Near.Assert(a.Arrival, b.Arrival, 1e-9);
                Assert.Equal(-1, b.Near);
            }
            Near.Assert(expected.Forecast.Arrival, actual.Forecast.Arrival, 1e-9);
            Near.Assert(expected.Forecast.Control, actual.Forecast.Control, 1e-9);
            Near.Assert(expected.Forecast.Limit, actual.Forecast.Limit, 1e-9);
            Assert.Equal(expected.Forecast.Saved, actual.Forecast.Saved);
            Assert.Equal(expected.AllBusy, actual.AllBusy);
        }
    }
}
