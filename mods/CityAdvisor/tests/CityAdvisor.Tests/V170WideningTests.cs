using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.7.0 B2: the buildings in the way of the wider streets of a bus-lane corridor.</summary>
    public class V170WideningTests
    {
        private static WideningBuilding Service(int id) => new(id, true, 2);
        private static WideningBuilding Home(int id) => new(id, false, 0);

        [Fact]
        public void ABuildingOnTwoStreetsCountsOnce()
        {
            var roads = new List<WideningRoad>
            {
                new(true, false, new[] { Service(7), Home(3) }),
                new(true, false, new[] { Service(7), Home(3) }),
            };
            WideningResult r = WideningReport.Build(roads);
            Assert.Single(r.Services);
            Assert.Equal(7, r.Services[0].Id);
            Assert.Equal(1, r.Others);
        }

        [Fact]
        public void NoServiceInTheWayGivesNoServices()
        {
            var roads = new List<WideningRoad> { new(true, false, new[] { Home(1), Home(2) }) };
            WideningResult r = WideningReport.Build(roads);
            Assert.Empty(r.Services);
            Assert.Equal(2, r.Others);
        }

        [Fact]
        public void ServicesComeInIdOrder()
        {
            var roads = new List<WideningRoad> { new(true, false, new[] { Service(9), Service(4), Service(6) }) };
            WideningResult r = WideningReport.Build(roads);
            Assert.Equal(new[] { 4, 6, 9 }, r.Services.Select(b => b.Id).ToArray());
        }

        [Fact]
        public void AStreetThatCouldNotBeCheckedIsUnknownNotFree()
        {
            var roads = new List<WideningRoad>
            {
                new(false, false, null),
                new(true, false, new[] { Home(1) }),
            };
            WideningResult r = WideningReport.Build(roads);
            Assert.Equal(1, r.Unknown);
            Assert.False(r.AllSameWidth);
        }

        [Fact]
        public void StreetsThatKeepTheirWidthHaveNoBuildingsInTheWay()
        {
            var roads = new List<WideningRoad> { new(true, true, null), new(true, true, null) };
            WideningResult r = WideningReport.Build(roads);
            Assert.True(r.AllSameWidth);
            Assert.Empty(r.Services);
            Assert.Equal(0, r.Others);
            Assert.Equal(0, r.Unknown);
        }

        [Fact]
        public void NoStreetsIsNotAllSameWidth()
        {
            WideningResult r = WideningReport.Build(new List<WideningRoad>());
            Assert.False(r.AllSameWidth);
        }

        [Fact]
        public void AnUnknownStreetDoesNotHideAKnownSameWidthOne()
        {
            var roads = new List<WideningRoad> { new(false, false, null), new(true, true, null) };
            WideningResult r = WideningReport.Build(roads);
            Assert.Equal(1, r.Unknown);
            Assert.False(r.AllSameWidth);
        }
    }
}
