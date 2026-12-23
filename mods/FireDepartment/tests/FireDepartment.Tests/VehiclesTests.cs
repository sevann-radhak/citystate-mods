using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class VehiclesTests
    {
        private static FireCall Call(int floors)
        {
            return new FireCall(BuildingKind.Home, floors, FireLevels.Engines(FireLevel.Moderate), FireLevels.Ladders(FireLevel.Moderate, floors));
        }

        [Fact]
        public void Six_floors_get_an_engine_and_no_ladder()
        {
            IReadOnlyList<VehicleType> vehicles = Vehicles.For(Call(6));
            Assert.Equal(new[] { "engine" }, vehicles.Select(v => v.Id).ToArray());
        }

        [Fact]
        public void Seven_floors_get_an_engine_and_a_ladder_in_this_order()
        {
            IReadOnlyList<VehicleType> vehicles = Vehicles.For(Call(7));
            Assert.Equal(new[] { "engine", "ladder" }, vehicles.Select(v => v.Id).ToArray());
        }

        [Fact]
        public void Ids_are_unique()
        {
            string[] ids = Vehicles.All.Select(v => v.Id).ToArray();
            Assert.Equal(ids.Length, ids.Distinct().Count());
        }
    }
}
