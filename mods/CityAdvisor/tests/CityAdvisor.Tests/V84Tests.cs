using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>SPEC v8.4: vehicles on the map (buses, garbage trucks, open to every fleet).</summary>
    public class V84Tests
    {
        private static VehicleSnapshot V(int agent, FleetKind kind, int lot, VehicleState state = VehicleState.Moving,
            float x = 0f, float z = 0f, int line = -1) =>
            new VehicleSnapshot(agent, kind, lot, x, 0f, z, 0f, state, 10f, line);

        private static FleetLayerSettings Defaults(FleetKind kind) => FleetLayerSettings.Default(kind);

        // ---------- Agent type → fleet ----------

        [Theory]
        [InlineData(18, FleetKind.Bus)]
        [InlineData(19, FleetKind.SchoolBus)]
        [InlineData(20, FleetKind.Ambulance)]
        [InlineData(21, FleetKind.Garbage)]
        [InlineData(22, FleetKind.Police)]
        public void AgentTypesMapToFleets(int agentType, FleetKind kind)
        {
            Assert.Equal(kind, FleetKinds.FromAgentType(agentType));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(17)]
        [InlineData(23)]
        [InlineData(-1)]
        public void UnknownAgentTypesAreIgnored(int agentType)
        {
            Assert.Null(FleetKinds.FromAgentType(agentType));
        }

        [Theory]
        [InlineData(Category.Transport, FleetKind.Bus)]
        [InlineData(Category.Waste, FleetKind.Garbage)]
        [InlineData(Category.Health, FleetKind.Ambulance)]
        [InlineData(Category.Security, FleetKind.Police)]
        [InlineData(Category.Education, FleetKind.SchoolBus)]
        public void EachFilterShowsItsFleet(Category category, FleetKind kind)
        {
            Assert.Equal(kind, FleetKinds.ForCategory(category));
            Assert.Equal(category, FleetKinds.CategoryOf(kind));
        }

        [Theory]
        [InlineData(Category.Energy)]
        [InlineData(Category.Water)]
        [InlineData(Category.Nature)]
        public void CategoriesWithoutVehiclesShowNoFleet(Category category)
        {
            Assert.Null(FleetKinds.ForCategory(category));
        }

        // ---------- Summary ----------

        [Fact]
        public void TheSummaryCountsByState()
        {
            var summary = FleetSummary.Of(new[]
            {
                V(1, FleetKind.Bus, 10),
                V(2, FleetKind.Bus, 10, VehicleState.AtStop),
                V(3, FleetKind.Bus, 10, VehicleState.Waiting),
                V(4, FleetKind.Bus, 10, VehicleState.Parked),
                V(5, FleetKind.Garbage, 20, VehicleState.Parked),
                V(6, FleetKind.Garbage, 20),
            });

            FleetCount depot = summary.OfLot(10).Value;
            Assert.Equal(4, depot.Total);
            Assert.Equal(3, depot.OnRoad);
            Assert.Equal(1, depot.Parked);
            Assert.Equal(2, summary.OfLot(20).Value.Total);
            Assert.Equal(1, summary.OfKind(FleetKind.Garbage).OnRoad);
            Assert.Equal(0, summary.OfKind(FleetKind.Police).Total);
            Assert.Null(summary.OfLot(30));
        }

        [Fact]
        public void SlotsWithoutAVehicleAreIgnored()
        {
            var summary = FleetSummary.Of(new[] { V(-1, FleetKind.Bus, 10), V(-5, FleetKind.Bus, 10), V(7, FleetKind.Bus, 10) });
            Assert.Equal(1, summary.OfLot(10).Value.Total);
        }

        [Fact]
        public void AVehicleIsCountedOnce()
        {
            var summary = FleetSummary.Of(new[] { V(7, FleetKind.Bus, 10), V(7, FleetKind.Bus, 10) });
            Assert.Equal(1, summary.OfKind(FleetKind.Bus).Total);
        }

        [Fact]
        public void TheGameNumberIsShownOnlyWhenItDiffers()
        {
            Assert.False(FleetSummary.Differs(3, new FleetCount(5, 3)));
            Assert.True(FleetSummary.Differs(4, new FleetCount(5, 3)));
        }

        // ---------- Cap and order ----------

        [Fact]
        public void MovingVehiclesComeFirst()
        {
            var picked = VehicleOrder.Pick(new[]
            {
                V(1, FleetKind.Bus, 1, VehicleState.Parked),
                V(2, FleetKind.Bus, 1),
                V(3, FleetKind.Bus, 1, VehicleState.Parked),
                V(4, FleetKind.Bus, 1, VehicleState.AtStop),
            }, 0f, 0f);
            Assert.Equal(new[] { 2, 4, 1, 3 }, picked.Select(v => v.AgentIndex));
        }

        [Fact]
        public void WithACapTheNearestToTheCameraWin()
        {
            var all = Enumerable.Range(0, 10).Select(i => V(i, FleetKind.Garbage, 1, VehicleState.Moving, x: i * 100f)).ToList();
            all.Add(V(99, FleetKind.Garbage, 1, VehicleState.Parked, x: 0f));   // Near, but parked
            var picked = VehicleOrder.Pick(all, 850f, 0f, max: 3);
            Assert.Equal(new[] { 8, 9, 7 }, picked.Select(v => v.AgentIndex));
        }

        [Fact]
        public void TheCapIsSixHundred()
        {
            var many = Enumerable.Range(0, 700).Select(i => V(i, FleetKind.Bus, 1, VehicleState.Moving, x: i)).ToList();
            Assert.Equal(VehicleOrder.MaxMarkers, VehicleOrder.Pick(many, 0f, 0f).Count);
            Assert.Equal(600, VehicleOrder.MaxMarkers);
        }

        [Fact]
        public void PickLeavesOutEmptySlots()
        {
            Assert.Single(VehicleOrder.Pick(new[] { V(-1, FleetKind.Bus, 1), V(2, FleetKind.Bus, 1) }, 0f, 0f));
            Assert.Empty(VehicleOrder.Pick(new[] { V(2, FleetKind.Bus, 1) }, 0f, 0f, max: 0));
        }

        // ---------- Layers and settings ----------

        [Fact]
        public void EveryFleetIsOnByDefault()
        {
            Assert.All(FleetKinds.All, k => Assert.True(Defaults(k).showVehicles));   // v7: school buses, ambulances, police too
            Assert.All(FleetKinds.All, k => Assert.False(Defaults(k).showParked));
            Assert.All(FleetKinds.All, k => Assert.False(Defaults(k).inAllView));
        }

        [Fact]
        public void OldSettingsGetTheDefaults()
        {
            var saved = new List<FleetLayerSettings>();
            Assert.True(FleetLayerSettings.For(saved, FleetKind.Garbage).showVehicles);
            Assert.Single(saved);
            saved[0].showVehicles = false;
            Assert.False(FleetLayerSettings.For(saved, FleetKind.Garbage).showVehicles);
        }

        [Fact]
        public void TheFilterChoosesTheFleets()
        {
            Assert.Equal(new[] { FleetKind.Bus }, FleetLayers.Shown(new[] { Category.Transport }, Defaults));
            Assert.Equal(new[] { FleetKind.Garbage }, FleetLayers.Shown(new[] { Category.Waste }, Defaults));
            Assert.Equal(new[] { FleetKind.Ambulance }, FleetLayers.Shown(new[] { Category.Health }, Defaults));
            Assert.Equal(new[] { FleetKind.SchoolBus }, FleetLayers.Shown(new[] { Category.Education }, Defaults));
            // 1.8.0: the security filter shows police and fire trucks.
            Assert.Equal(new[] { FleetKind.Police, FleetKind.Fire }, FleetLayers.Shown(new[] { Category.Security }, Defaults));
            Assert.Empty(FleetLayers.Shown(new[] { Category.Energy }, Defaults));
        }

        [Fact]
        public void FleetNumbersStayFixed()
        {
            // The setting stores the number: a new fleet goes last.
            Assert.Equal(4, (int)FleetKind.Police);
            Assert.Equal(5, (int)FleetKind.Fire);
        }

        [Fact]
        public void TheViewOfAllShowsOnlyFleetsChosenForIt()
        {
            Assert.Empty(FleetLayers.Shown(new Category[0], Defaults));
            var settings = new List<FleetLayerSettings>();
            FleetLayerSettings.For(settings, FleetKind.Bus).inAllView = true;
            Assert.Equal(new[] { FleetKind.Bus }, FleetLayers.Shown(new Category[0], k => FleetLayerSettings.For(settings, k)));
        }

        [Fact]
        public void ParkedVehiclesAreHiddenByDefault()
        {
            var shown = new[] { FleetKind.Bus };
            Assert.True(FleetLayers.Draws(V(1, FleetKind.Bus, 1), shown, Defaults));
            Assert.False(FleetLayers.Draws(V(1, FleetKind.Bus, 1, VehicleState.Parked), shown, Defaults));
            Assert.False(FleetLayers.Draws(V(1, FleetKind.Garbage, 1), shown, Defaults));
            var settings = new List<FleetLayerSettings>();
            FleetLayerSettings.For(settings, FleetKind.Bus).showParked = true;
            Assert.True(FleetLayers.Draws(V(1, FleetKind.Bus, 1, VehicleState.Parked), shown, k => FleetLayerSettings.For(settings, k)));
        }

        // ---------- Position check ----------

        private static readonly RoadShape Road = new(new[] { new MapPoint(0f, 0f, 0f), new MapPoint(1000f, 0f, 0f) }, 6f);

        [Fact]
        public void VehiclesOnTheRoadPassTheCheck()
        {
            var vehicles = new[]
            {
                V(1, FleetKind.Bus, 1, x: 100f, z: 3f), V(2, FleetKind.Bus, 1, x: 400f, z: -5f), V(3, FleetKind.Bus, 1, x: 700f, z: 9f),
                V(4, FleetKind.Bus, 1, x: 200f, z: 1f), V(5, FleetKind.Bus, 1, x: 800f, z: -2f),
            };
            float? median = VehiclePositionCheck.MedianOffRoad(vehicles, new[] { Road });
            Assert.Equal(0f, median.Value, 2);
            Assert.True(VehiclePositionCheck.Passes(median));
        }

        [Fact]
        public void VehiclesFarFromTheRoadsFailTheCheck()
        {
            var vehicles = new[]
            {
                V(1, FleetKind.Bus, 1, x: 100f, z: 200f), V(2, FleetKind.Bus, 1, x: 400f, z: 300f), V(3, FleetKind.Bus, 1, x: 50f, z: 3f),
                V(4, FleetKind.Bus, 1, x: 300f, z: 250f), V(5, FleetKind.Bus, 1, x: 600f, z: 3f),
            };
            Assert.False(VehiclePositionCheck.Passes(VehiclePositionCheck.MedianOffRoad(vehicles, new[] { Road })));
        }

        [Fact]
        public void ParkedVehiclesAreNotChecked()
        {
            var vehicles = new[] { V(1, FleetKind.Bus, 1, VehicleState.Parked, x: 100f, z: 500f) };
            Assert.Null(VehiclePositionCheck.MedianOffRoad(vehicles, new[] { Road }));
            Assert.Null(VehiclePositionCheck.Passes(null));
        }

        [Fact]
        public void TheCheckWaitsForVehiclesOnTheRoad()
        {
            Assert.False(VehiclePositionCheck.Ready(0));
            Assert.False(VehiclePositionCheck.Ready(VehiclePositionCheck.MinSamples - 1));
            Assert.True(VehiclePositionCheck.Ready(VehiclePositionCheck.MinSamples));
        }

        // ---------- Texts ----------

        [Fact]
        public void EnglishVehicleTextsReadWell()
        {
            var text = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            var fleet = new FleetTexts(text);
            var truck = new VehicleSnapshot(1, FleetKind.Garbage, 5, 0f, 0f, 0f, 0f, VehicleState.Moving, 8.9f);
            Assert.Equal("Garbage truck · Landfill #1 · moving 32 km/h", fleet.Tooltip(truck, "Landfill #1", 0));
            var bus = new VehicleSnapshot(2, FleetKind.Bus, 6, 0f, 0f, 0f, 0f, VehicleState.AtStop, 0f, 40);
            Assert.Equal("Bus · Line 2 · at a stop", fleet.Tooltip(bus, "Bus depot #1", 2));
            Assert.Equal("Vehicles: 5 (3 on the road, 2 parked)", fleet.Row(FleetKind.Bus, new FleetCount(5, 3)));
            Assert.Equal("Garbage trucks: 4 (3 collecting)", fleet.Row(FleetKind.Garbage, new FleetCount(4, 3)));
        }

        [Fact]
        public void SpanishVehicleTextsReadWell()
        {
            var text = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("Spanish.json")));
            var fleet = new FleetTexts(text);
            var truck = new VehicleSnapshot(1, FleetKind.Garbage, 5, 0f, 0f, 0f, 0f, VehicleState.Moving, 8.9f);
            Assert.Equal("Camión de basura · Vertedero #1 · en movimiento 32 km/h", fleet.Tooltip(truck, "Vertedero #1", 0));
            Assert.Equal("Camiones de basura: 4 (3 recogiendo)", fleet.Row(FleetKind.Garbage, new FleetCount(4, 3)));
        }

        [Fact]
        public void EveryFleetHasItsNamesInEveryLanguage()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                var fleet = new FleetTexts(new TextFormatter(new TestData.DictionarySource(LocFiles.Load(file)),
                    key => Assert.Fail(file + " lacks " + key)));
                foreach (FleetKind kind in FleetKinds.All)
                {
                    Assert.False(string.IsNullOrWhiteSpace(fleet.Name(kind)));
                    Assert.False(string.IsNullOrWhiteSpace(fleet.Group(kind)));
                }
            }
        }
    }
}
