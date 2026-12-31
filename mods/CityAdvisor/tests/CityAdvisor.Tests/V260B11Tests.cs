using System.Collections.Generic;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Nature;
using CityAdvisor.src.Core.Outcomes;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 B11: a park building counts for the "where is a park missing" search (round 3 on PC2, Puerto Claro).</summary>
    public class V260B11Tests
    {
        private static HomeHealthInput Home(float x, float z, int residents) =>
            new HomeHealthInput { X = x, Z = z, Residents = residents, ParksNature = 0f };

        private static ParkSnapshot Building(float x, float z, bool built) =>
            new ParkSnapshot(573, x, 0f, z, built, 0, 0, 0f);

        [Fact]
        public void AParkBuildingWithin250MetresIsNotAGap()
        {
            // The round 3 case: a spot 41 m from a park building. Its homes are within reach of the building.
            var homes = new List<HomeHealthInput> { Home(0, 0, 300) };
            Assert.NotNull(ParkGap.Of(homes, new List<ParkFacts>(), null));
            Assert.Null(ParkGap.Of(homes, new List<ParkFacts>(), new List<ParkSnapshot> { Building(41f, 0f, built: true) }));
        }

        [Fact]
        public void AParkBuildingBeyond250MetresStillLeavesAGap()
        {
            var homes = new List<HomeHealthInput> { Home(0, 0, 300) };
            Assert.NotNull(ParkGap.Of(homes, new List<ParkFacts>(), new List<ParkSnapshot> { Building(400f, 0f, built: true) }));
        }

        [Fact]
        public void AnUnbuiltParkBuildingDoesNotCount()
        {
            var homes = new List<HomeHealthInput> { Home(0, 0, 300) };
            Assert.NotNull(ParkGap.Of(homes, new List<ParkFacts>(), new List<ParkSnapshot> { Building(41f, 0f, built: false) }));
        }

        [Fact]
        public void ParkSummaryUsesTheBuildingsForTheGapOnly()
        {
            var homes = new List<HomeHealthInput> { Home(0, 0, 300) };
            ParkSummary summary = ParkSummary.Of(new List<ParkFacts>(), homes, new List<ParkSnapshot> { Building(41f, 0f, built: true) });
            Assert.Null(summary.Gap);
            Assert.Empty(summary.Parks);
        }
    }
}
