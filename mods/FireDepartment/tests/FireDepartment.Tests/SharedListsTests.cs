using System;
using System.Collections.Generic;
using System.Globalization;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    // The data of the application domain is shared by all tests of the process: each test has its own key.
    public class SharedListsTests
    {
        [Fact]
        public void The_keys_and_the_mod_id_are_the_ones_of_the_contract()
        {
            Assert.Equal("citystate.fleet.v1", SharedLists.Fleet);
            Assert.Equal("citystate.fleet.route.v1", SharedLists.Route);
            Assert.Equal("citystate.fleet.total.v1", SharedLists.Total);
            Assert.Equal("citystate.lot.v1", SharedLists.Lot);
            Assert.Equal("fc531809ebd042f5a881af1f8d3bb7b8", SharedLists.ModId);
            Assert.Equal(8.0, SharedLists.PointMetres);
        }

        // ---------- Offer ----------

        [Fact]
        public void Offer_makes_the_dictionary_when_the_key_has_none()
        {
            const string key = "test.offer.none.v1";
            Assert.True(SharedLists.Offer(key, new Func<int, int>(x => x + 1)));

            var table = Assert.IsAssignableFrom<IDictionary<string, Func<int, int>>>(AppDomain.CurrentDomain.GetData(key));
            Assert.Single(table);
            Assert.Equal(3, table[SharedLists.ModId](2));
        }

        [Fact]
        public void Offer_keeps_the_entries_of_another_mod()
        {
            const string key = "test.offer.other.v1";
            var other = new Dictionary<string, Func<int, int>> { ["another.mod"] = x => -x };
            AppDomain.CurrentDomain.SetData(key, other);

            Assert.True(SharedLists.Offer(key, new Func<int, int>(x => x * 10)));

            Assert.Equal(2, other.Count);
            Assert.Equal(-4, other["another.mod"](4));
            Assert.Equal(40, other[SharedLists.ModId](4));
        }

        [Fact]
        public void Offer_changes_nothing_when_the_key_holds_another_type()
        {
            const string key = "test.offer.text.v1";
            AppDomain.CurrentDomain.SetData(key, "not a list");

            Assert.False(SharedLists.Offer(key, new Func<int, int>(x => x)));
            Assert.Equal("not a list", AppDomain.CurrentDomain.GetData(key));
        }

        [Fact]
        public void Offer_changes_nothing_when_the_dictionary_has_another_function_type()
        {
            const string key = "test.offer.wrongfunc.v1";
            var other = new Dictionary<string, Func<int, int, float[]>>();
            AppDomain.CurrentDomain.SetData(key, other);

            Assert.False(SharedLists.Offer(key, new Func<int, int>(x => x)));
            Assert.Empty(other);
        }

        [Fact]
        public void Offer_two_times_keeps_one_entry_with_the_last_function()
        {
            const string key = "test.offer.twice.v1";
            Assert.True(SharedLists.Offer(key, new Func<int, int>(x => 1)));
            Assert.True(SharedLists.Offer(key, new Func<int, int>(x => 2)));

            var table = (IDictionary<string, Func<int, int>>)AppDomain.CurrentDomain.GetData(key);
            Assert.Single(table);
            Assert.Equal(2, table[SharedLists.ModId](0));
        }

        // ---------- Vehicle ----------

        [Fact]
        public void A_vehicle_has_the_11_fields_of_the_contract()
        {
            IDictionary<string, object> v = SharedLists.Vehicle(7, 3, "engine", "Fire engine", "driving", 1.5f, 2f, -3f, 90f, 12f, 9);

            Assert.Equal(11, v.Count);
            Assert.Equal(7, v["id"]);
            Assert.Equal(3, v["station"]);
            Assert.Equal("engine", v["type"]);
            Assert.Equal("Fire engine", v["name"]);
            Assert.Equal("driving", v["state"]);
            Assert.Equal(1.5f, v["x"]);
            Assert.Equal(2f, v["y"]);
            Assert.Equal(-3f, v["z"]);
            Assert.Equal(90f, v["heading"]);
            Assert.Equal(12f, v["speed"]);
            Assert.Equal(9, v["destination"]);
        }

        [Theory]
        [InlineData(370f, 10f)]
        [InlineData(-90f, 270f)]
        [InlineData(360f, 0f)]
        [InlineData(0f, 0f)]
        [InlineData(float.NaN, 0f)]
        [InlineData(float.PositiveInfinity, 0f)]
        public void The_heading_is_from_0_to_below_360(float heading, float expected)
        {
            IDictionary<string, object> v = SharedLists.Vehicle(1, 1, "engine", "", "driving", 0f, 0f, 0f, heading, 0f, 1);
            Assert.Equal(expected, (float)v["heading"]);
        }

        [Theory]
        [InlineData(float.NaN, 0f)]
        [InlineData(float.PositiveInfinity, 0f)]
        [InlineData(float.NegativeInfinity, 0f)]
        [InlineData(-3f, 0f)]
        [InlineData(4.5f, 4.5f)]
        public void A_bad_speed_is_0(float speed, float expected)
        {
            IDictionary<string, object> v = SharedLists.Vehicle(1, 1, "engine", "", "onsite", 0f, 0f, 0f, 0f, speed, -1);
            Assert.Equal(expected, (float)v["speed"]);
        }

        [Fact]
        public void The_state_names_are_the_ones_of_the_contract()
        {
            Assert.Equal("driving", SharedLists.StateOf(VehiclePhase.Driving));
            Assert.Equal("onsite", SharedLists.StateOf(VehiclePhase.OnSite));
            Assert.Equal("returning", SharedLists.StateOf(VehiclePhase.Returning));
            Assert.Null(SharedLists.StateOf(VehiclePhase.Waiting));
            Assert.Null(SharedLists.StateOf(VehiclePhase.Gone));
        }

        // ---------- Heading ----------

        [Theory]
        [InlineData(0.0, 1.0, 0.0)]     // +Z
        [InlineData(1.0, 0.0, 90.0)]    // +X
        [InlineData(0.0, -1.0, 180.0)]  // -Z
        [InlineData(-1.0, 0.0, 270.0)]  // -X
        [InlineData(1.0, 1.0, 45.0)]
        [InlineData(0.0, 0.0, 0.0)]     // zero vector
        [InlineData(double.NaN, 1.0, 0.0)]
        public void Heading_is_degrees_from_plus_Z_clockwise(double x, double z, double expected)
        {
            Near.Assert(expected, SharedLists.Heading(x, z), 0.001);
        }

        // ---------- Rest ----------

        private static RoadPath Line(double length) => new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(length, 0, 0) });

        [Fact]
        public void No_path_gives_no_points()
        {
            Assert.Empty(SharedLists.Rest(null, 0));
        }

        [Fact]
        public void Points_are_at_the_start_every_8_metres_and_at_the_end()
        {
            float[] r = SharedLists.Rest(Line(20), 0);
            Assert.Equal(new float[] { 0, 0, 0, 8, 0, 0, 16, 0, 0, 20, 0, 0 }, r);
        }

        [Fact]
        public void A_point_less_than_1_metre_before_the_end_is_left_out()
        {
            float[] r = SharedLists.Rest(Line(16.5), 0);
            Assert.Equal(new float[] { 0, 0, 0, 8, 0, 0, 16.5f, 0, 0 }, r);
        }

        [Fact]
        public void The_points_run_along_z_too()
        {
            float[] r = SharedLists.Rest(new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(0, 0, 20) }), 0);
            Assert.Equal(new float[] { 0, 0, 0, 0, 0, 8, 0, 0, 16, 0, 0, 20 }, r);
        }

        [Fact]
        public void A_start_below_0_or_not_a_number_is_0()
        {
            float[] zero = SharedLists.Rest(Line(20), 0);
            Assert.Equal(zero, SharedLists.Rest(Line(20), -5));
            Assert.Equal(zero, SharedLists.Rest(Line(20), double.NaN));
        }

        [Fact]
        public void A_start_at_or_after_the_end_gives_no_points()
        {
            Assert.Empty(SharedLists.Rest(Line(20), 20));
            Assert.Empty(SharedLists.Rest(Line(20), 25));
        }

        [Fact]
        public void A_start_in_the_middle_begins_there()
        {
            Assert.Equal(new float[] { 5, 0, 0, 13, 0, 0, 20, 0, 0 }, SharedLists.Rest(Line(20), 5));
        }

        [Fact]
        public void The_end_can_be_before_the_end_of_the_path()
        {
            Assert.Equal(new float[] { 0, 0, 0, 8, 0, 0, 10, 0, 0 }, SharedLists.Rest(Line(20), 0, 10));
            Assert.Equal(SharedLists.Rest(Line(20), 0), SharedLists.Rest(Line(20), 0, 30)); // beyond the path: the path
            Assert.Empty(SharedLists.Rest(Line(20), 5, 5));
        }

        // ---------- LotReport ----------

        [Fact]
        public void A_report_with_no_state_and_no_loss_is_empty()
        {
            Assert.Empty(SharedLists.LotReport("", 0, 0f, ""));
            Assert.Empty(SharedLists.LotReport(null, 3, -1f, "x"));
            Assert.Empty(SharedLists.LotReport("", 0, float.NaN, ""));
        }

        [Fact]
        public void A_report_has_its_four_fields()
        {
            IDictionary<string, object> r = SharedLists.LotReport("damaged", 4, 6f, "Fire damage.");
            Assert.Equal(4, r.Count);
            Assert.Equal("damaged", r["state"]);
            Assert.Equal(4, r["months"]);
            Assert.Equal(6f, r["landValue"]);
            Assert.Equal("Fire damage.", r["text"]);
        }

        [Fact]
        public void A_report_with_only_a_land_loss_has_an_empty_state()
        {
            IDictionary<string, object> r = SharedLists.LotReport("", 0, 3f, "The land value is lower.");
            Assert.Equal(4, r.Count);
            Assert.Equal("", r["state"]);
            Assert.Equal(3f, r["landValue"]);
        }

        // ---------- round trip with the reader of the contract ----------

        // The readers of the contract example, with the key as a parameter: the test keys are not the real ones.
        private static List<(string Mod, IDictionary<string, object> Vehicle)> ContractOf(string key, int stationLot)
        {
            var found = new List<(string, IDictionary<string, object>)>();
            if (!(AppDomain.CurrentDomain.GetData(key)
                is IDictionary<string, Func<int, IList<IDictionary<string, object>>>> mods)) return found;
            foreach (var mod in mods)
            {
                try { foreach (var vehicle in mod.Value(stationLot)) found.Add((mod.Key, vehicle)); }
                catch (Exception) { }
            }
            return found;
        }

        private static float[] ContractRoute(string key, string modId, int stationLot, int id)
        {
            if (AppDomain.CurrentDomain.GetData(key)
                is IDictionary<string, Func<int, int, float[]>> mods && mods.TryGetValue(modId, out var route))
            {
                try { return route(stationLot, id) ?? Array.Empty<float>(); }
                catch (Exception) { }
            }
            return Array.Empty<float>();
        }

        private static float Number(IDictionary<string, object> v, string key, float missing) =>
            v.TryGetValue(key, out object o) && o is IConvertible c && !(o is string) ? c.ToSingle(CultureInfo.InvariantCulture) : missing;

        private static string Text(IDictionary<string, object> v, string key) =>
            v.TryGetValue(key, out object o) ? o as string ?? "" : "";

        [Fact]
        public void The_contract_readers_read_what_the_offer_gives_and_skip_a_mod_that_fails()
        {
            const string fleetKey = "test.roundtrip.fleet.v1";
            const string routeKey = "test.roundtrip.route.v1";
            Assert.True(SharedLists.Offer(fleetKey, new Func<int, IList<IDictionary<string, object>>>(lot => new List<IDictionary<string, object>>
            {
                SharedLists.Vehicle(7, lot, "ladder", "Ladder truck", "returning", 1.5f, 0f, -2f, 370f, 4f, lot),
            })));
            var failing = (IDictionary<string, Func<int, IList<IDictionary<string, object>>>>)AppDomain.CurrentDomain.GetData(fleetKey);
            failing["another.mod"] = lot => throw new InvalidOperationException("broken");

            Assert.True(SharedLists.Offer(routeKey, new Func<int, int, float[]>((lot, id) => SharedLists.Rest(Line(20), 0))));

            var found = ContractOf(fleetKey, 3);
            Assert.Single(found);
            Assert.Equal(SharedLists.ModId, found[0].Mod);
            IDictionary<string, object> v = found[0].Vehicle;
            Assert.Equal(7, Number(v, "id", -1f));
            Assert.Equal(3, Number(v, "station", -1f));
            Assert.Equal("ladder", Text(v, "type"));
            Assert.Equal("returning", Text(v, "state"));
            Assert.Equal(10f, Number(v, "heading", -1f));
            Assert.Equal(4f, Number(v, "speed", -1f));
            Assert.Equal(-1f, Number(v, "missing", -1f));
            Assert.Equal("", Text(v, "missing"));

            float[] route = ContractRoute(routeKey, SharedLists.ModId, 3, 7);
            Assert.Equal(new float[] { 0, 0, 0, 8, 0, 0, 16, 0, 0, 20, 0, 0 }, route);
        }
    }
}
