using System.Collections.Generic;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Nature;
using CityAdvisor.src.Core.Outcomes;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 B13: a park building's distance is measured to its edge, not its centre (PC2 review on B11, lot 909: 261 m to the centre, about 85 m radius).</summary>
    public class V260B13Tests
    {
        private static HomeHealthInput Home(float x, float z, int residents) =>
            new HomeHealthInput { X = x, Z = z, Residents = residents, ParksNature = 0f };

        private static ParkSnapshot Building(float x, float z, float radius) =>
            new ParkSnapshot(909, x, 0f, z, true, 0, 0, 0f, radius);

        [Fact]
        public void TheEdgeOfABuildingWithin250MetresIsNotAGap()
        {
            // The PC2 case: the spot is 261 m from the centre of lot 909, which has about 85 m of radius, so its edge is about 176 m away.
            var homes = new List<HomeHealthInput> { Home(0, 0, 300) };
            Assert.Null(ParkGap.Of(homes, new List<ParkFacts>(), new List<ParkSnapshot> { Building(261f, 0f, 85f) }));
        }

        [Fact]
        public void WithoutARadiusTheCentreIsUsed()
        {
            var homes = new List<HomeHealthInput> { Home(0, 0, 300) };
            Assert.NotNull(ParkGap.Of(homes, new List<ParkFacts>(), new List<ParkSnapshot> { Building(261f, 0f, 0f) }));
        }

        [Fact]
        public void TheEdgeBeyond250MetresStillLeavesAGap()
        {
            // 400 m to the centre, 90 m radius: the edge is 310 m away.
            var homes = new List<HomeHealthInput> { Home(0, 0, 300) };
            Assert.NotNull(ParkGap.Of(homes, new List<ParkFacts>(), new List<ParkSnapshot> { Building(400f, 0f, 90f) }));
        }

        [Fact]
        public void ARadiusLargerThanTheDistanceDoesNotGoNegative()
        {
            // A home inside the building: its edge distance is 0, so it is within reach.
            var homes = new List<HomeHealthInput> { Home(0, 0, 300) };
            Assert.Null(ParkGap.Of(homes, new List<ParkFacts>(), new List<ParkSnapshot> { Building(30f, 0f, 90f) }));
        }

        [Fact]
        public void TheRadiusDefaultsToZero()
        {
            Assert.Equal(0f, new ParkSnapshot(1, 0f, 0f, 0f, true, 0, 0, 0f).Radius);
        }
    }
}
