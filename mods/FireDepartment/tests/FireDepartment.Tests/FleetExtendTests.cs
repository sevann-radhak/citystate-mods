using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FleetExtendTests
    {
        private const int Station = 1;
        private const double Now = 100.0;

        [Fact]
        public void Extend_keeps_the_units_that_are_home_soonest_out_longest()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 10);
            fleet.Send(Station, false, Now + 30);
            fleet.Extend(Station, false, 1, Now + 50, Now);

            double[] untils = fleet.Busy.Select(unit => unit.Until).OrderBy(u => u).ToArray();
            Assert.Equal(new[] { Now + 30, Now + 50 }, untils);
            Assert.Equal(0, fleet.Free(Station, false, 100.0, Now));
        }

        [Fact]
        public void Extend_never_counts_a_unit_twice()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 10);
            fleet.Extend(Station, false, 1, Now + 50, Now);

            Assert.Single(fleet.Busy);
            Assert.Equal(Now + 50, fleet.Busy[0].Until, 9);
        }

        [Fact]
        public void Extend_sends_the_units_that_are_missing()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 10);
            fleet.Extend(Station, false, 3, Now + 50, Now);

            Assert.Equal(3, fleet.Busy.Count);
            Assert.All(fleet.Busy, unit => Assert.Equal(Now + 50, unit.Until, 9));
            Assert.Equal(0, fleet.Free(Station, false, 110.0, Now));
        }

        [Fact]
        public void Units_that_are_home_are_not_extended()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now);
            fleet.Send(Station, false, Now + 10);
            fleet.Extend(Station, false, 1, Now + 50, Now);

            // The unit that is home stays home; the one out is extended.
            Assert.Equal(1, fleet.Free(Station, false, 100.0, Now));
            Assert.Equal(2, fleet.Busy.Count);
            Assert.Equal(Now, fleet.Busy.Single(unit => unit.Until <= Now).Until, 9);
        }

        [Fact]
        public void Ladders_and_engines_are_extended_apart()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 10);
            fleet.Extend(Station, true, 1, Now + 50, Now);

            Assert.Equal(2, fleet.Busy.Count);
            Assert.Single(fleet.Busy, unit => unit.Ladder);
            Assert.Equal(Now + 10, fleet.Busy.Single(unit => !unit.Ladder).Until, 9);
        }

        [Fact]
        public void Extend_with_no_count_does_nothing()
        {
            var fleet = new Fleet();
            fleet.Send(Station, false, Now + 10);
            fleet.Extend(Station, false, 0, Now + 50, Now);

            Assert.Single(fleet.Busy);
            Assert.Equal(Now + 10, fleet.Busy[0].Until, 9);
        }
    }
}
