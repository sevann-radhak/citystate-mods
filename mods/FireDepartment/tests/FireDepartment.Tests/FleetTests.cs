using System;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FleetTests
    {
        private const int Station = 1;
        private const int OtherStation = 2;
        private const double Now = 100.0;

        [Fact]
        public void Engines_by_quality()
        {
            Assert.Equal(0, Fleet.Engines(0.0));
            Assert.Equal(0, Fleet.Engines(-5.0));
            Assert.Equal(0, Fleet.Engines(double.NaN));
            Assert.Equal(1, Fleet.Engines(30.0));
            Assert.Equal(1, Fleet.Engines(49.9));
            Assert.Equal(2, Fleet.Engines(50.0));
            Assert.Equal(2, Fleet.Engines(109.9));
            Assert.Equal(3, Fleet.Engines(110.0));
            Assert.Equal(3, Fleet.Engines(150.0));
        }

        [Fact]
        public void Ladders_by_quality()
        {
            Assert.Equal(0, Fleet.Ladders(0.0));
            Assert.Equal(0, Fleet.Ladders(double.NaN));
            Assert.Equal(1, Fleet.Ladders(0.1));
            Assert.Equal(1, Fleet.Ladders(100.0));
        }

        [Fact]
        public void Free_counts_units_that_are_not_busy()
        {
            var fleet = new Fleet();
            Assert.Equal(2, fleet.Free(Station, false, 100.0, Now));
            fleet.Send(Station, false, Now + 10);
            Assert.Equal(1, fleet.Free(Station, false, 100.0, Now));
            fleet.Send(Station, false, Now + 10);
            Assert.Equal(0, fleet.Free(Station, false, 100.0, Now));
        }

        [Fact]
        public void A_unit_is_home_when_its_time_has_come()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now);
            fleet.Send(Station, false, Now);
            Assert.Equal(2, fleet.Free(Station, false, 100.0, Now));
        }

        [Fact]
        public void Engines_and_ladders_are_counted_apart()
        {
            var fleet = new Fleet();
            fleet.Send(Station, true, Now + 10);
            Assert.Equal(2, fleet.Free(Station, false, 100.0, Now));
            Assert.Equal(0, fleet.Free(Station, true, 100.0, Now));
        }

        [Fact]
        public void Stations_are_counted_apart()
        {
            var fleet = new Fleet();
            fleet.Send(OtherStation, false, Now + 10);
            fleet.Send(OtherStation, false, Now + 10);
            Assert.Equal(2, fleet.Free(Station, false, 100.0, Now));
            Assert.Equal(0, fleet.Free(OtherStation, false, 100.0, Now));
        }

        [Fact]
        public void Free_is_never_below_zero_when_quality_drops()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 10);
            fleet.Send(Station, false, Now + 10);
            // Quality 30 has one engine, but two are busy.
            Assert.Equal(0, fleet.Free(Station, false, 30.0, Now));
        }

        [Fact]
        public void Next_free_is_now_when_a_unit_is_free()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 10);
            Assert.Equal(Now, fleet.NextFree(Station, false, 100.0, Now));
        }

        [Fact]
        public void Next_free_is_the_first_return_when_all_are_busy()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 20);
            fleet.Send(Station, false, Now + 10);
            Assert.Equal(Now + 10, fleet.NextFree(Station, false, 100.0, Now));
        }

        [Fact]
        public void Next_free_handles_more_busy_units_than_the_total()
        {
            // Quality 30 has one engine. Three are busy: the engine is free only when the last one is home.
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 30);
            fleet.Send(Station, false, Now + 10);
            fleet.Send(Station, false, Now + 20);
            double next = fleet.NextFree(Station, false, 30.0, Now);
            Assert.Equal(Now + 30, next);
            Assert.Equal(0, fleet.Free(Station, false, 30.0, next - 1));
            Assert.Equal(1, fleet.Free(Station, false, 30.0, next));
        }

        [Fact]
        public void Next_free_is_infinity_when_the_station_has_no_units()
        {
            var fleet = new Fleet();
            Assert.True(double.IsPositiveInfinity(fleet.NextFree(Station, false, 0.0, Now)));
            Assert.True(double.IsPositiveInfinity(fleet.NextFree(Station, true, 0.0, Now)));
        }

        [Fact]
        public void Prune_removes_units_that_are_home()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now - 1);
            fleet.Send(Station, false, Now);
            fleet.Send(Station, false, Now + 1);
            fleet.Prune(Now);
            Assert.Equal(new[] { Now + 1 }, fleet.Busy.Select(u => u.Until).ToArray());
        }

        [Fact]
        public void Clear_removes_all_units()
        {
            var fleet = new Fleet();
            fleet.Send(Station, true, Now + 5);
            fleet.Clear();
            Assert.Empty(fleet.Busy);
        }

        [Fact]
        public void Restore_replaces_the_busy_units()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 5);
            fleet.Restore(new[] { new BusyUnit(OtherStation, true, Now + 7) });
            BusyUnit unit = fleet.Busy.Single();
            Assert.Equal(OtherStation, unit.Station);
            Assert.True(unit.Ladder);
            Assert.Equal(Now + 7, unit.Until);
        }

        [Fact]
        public void Restore_with_null_leaves_no_units()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 5);
            fleet.Restore(null);
            Assert.Empty(fleet.Busy);
        }
    }
}
