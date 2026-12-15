using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>SPEC v8.8: route buttons, destination name and the vehicle list of a building.</summary>
    public class V88Tests
    {
        private static TextFormatter English() => new(new TestData.DictionarySource(LocFiles.Load("English.json")));

        private static VehicleSnapshot V(int agent, FleetKind kind, VehicleState state, float speed = 5f, int line = -1) =>
            new(agent, kind, 7, 0f, 0f, 0f, 0f, state, speed, line, 3);

        private static VehicleCardModel Card(VehicleSnapshot v, int lineNumber, float? meters, string name = null)
        {
            TextFormatter text = English();
            return VehicleCardModel.Of(new VehicleCardInput
            {
                Vehicle = v,
                OwnerName = "Depot #1",
                LineNumber = lineNumber,
                DestinationMeters = meters,
                DestinationName = name,
            }, new FleetTexts(text), text);
        }

        [Fact]
        public void BusOnItsLineHasNoRouteButtons()
        {
            Assert.False(Card(V(1, FleetKind.Bus, VehicleState.Moving, line: 4), 1, 500f).ShowsRouteButtons);
        }

        [Fact]
        public void BusGoingBackAndOtherFleetsKeepRouteButtons()
        {
            Assert.True(Card(V(1, FleetKind.Bus, VehicleState.Moving), 0, 500f).ShowsRouteButtons);
            Assert.True(Card(V(2, FleetKind.Garbage, VehicleState.Waiting), 0, 620f).ShowsRouteButtons);
        }

        [Fact]
        public void NoDestinationNoRouteButtons()
        {
            Assert.False(Card(V(2, FleetKind.Garbage, VehicleState.Moving), 0, null).ShowsRouteButtons);
        }

        [Fact]
        public void DestinationRowNamesTheBuilding()
        {
            VehicleCardModel card = Card(V(2, FleetKind.Garbage, VehicleState.Moving), 0, 618f, "Landfill #2");
            CardRow row = card.Rows.Single(r => r.Label == "Destination");
            Assert.StartsWith("Landfill #2 · ", row.Value);
            Assert.Contains("620", row.Value);
        }

        [Fact]
        public void DestinationRowWithoutNameIsTheDistanceOnly()
        {
            VehicleCardModel card = Card(V(2, FleetKind.Garbage, VehicleState.Moving), 0, 618f);
            CardRow row = card.Rows.Single(r => r.Label == "Destination");
            Assert.DoesNotContain("·", row.Value);
            Assert.Contains("620", row.Value);
        }

        [Fact]
        public void ListKeepsOnlyActiveVehiclesOrderedByLine()
        {
            var vehicles = new List<VehicleSnapshot>
            {
                V(10, FleetKind.Bus, VehicleState.Parked, 0f),
                V(11, FleetKind.Bus, VehicleState.Moving, 10f, line: 50),
                V(12, FleetKind.Bus, VehicleState.Waiting, 0f, line: 40),
                V(13, FleetKind.Bus, VehicleState.Moving, 8f),
            };
            var numbers = new Dictionary<int, int> { [40] = 1, [50] = 2 };
            IReadOnlyList<FleetListRow> rows = FleetList.Of(vehicles, v => numbers.TryGetValue(v.LineIndex, out int n) ? n : 0, v => 100f, English());

            Assert.Equal(new[] { 12, 11, 13 }, rows.Select(r => r.AgentIndex).ToArray());
            Assert.Equal(ChipKind.Stopped, rows[0].Chip);
            Assert.Equal(36, rows[1].Kmh);
            Assert.DoesNotContain("100", rows[0].Info);   // A bus row gives its line, not the distance
        }

        [Fact]
        public void ListGivesTheDestinationOfOtherFleets()
        {
            IReadOnlyList<FleetListRow> rows = FleetList.Of(new[] { V(20, FleetKind.Ambulance, VehicleState.Moving) }, null, v => 494f, English());
            Assert.Contains("490", rows.Single().Info);
        }

        [Fact]
        public void ListKeyChangesWithStateNotWithSmallSpeedChanges()
        {
            TextFormatter text = English();
            string a = FleetList.Key(FleetList.Of(new[] { V(1, FleetKind.Garbage, VehicleState.Moving, 5f) }, null, null, text));
            string b = FleetList.Key(FleetList.Of(new[] { V(1, FleetKind.Garbage, VehicleState.Moving, 5.2f) }, null, null, text));
            string c = FleetList.Key(FleetList.Of(new[] { V(1, FleetKind.Garbage, VehicleState.Waiting, 0f) }, null, null, text));
            Assert.Equal(a, b);
            Assert.NotEqual(a, c);
        }
    }
}
