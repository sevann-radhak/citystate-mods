using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>SPEC v8.8.1: the route ahead of the vehicle, its direction check, and the homes with little nature.</summary>
    public class V881Tests
    {
        private static MapPoint P(float x, float z) => new(x, 0f, z);

        private static List<MapPoint> Line(float x0, float z0, float x1, float z1, int n) =>
            Enumerable.Range(0, n + 1).Select(i => P(x0 + ((x1 - x0) * i / n), z0 + ((z1 - z0) * i / n))).ToList();

        [Fact]
        public void RouteStartsAtTheVehicleAndDropsThePartBehind()
        {
            // The step goes north from z=0 to z=100; the vehicle is at z=42.
            List<MapPoint> route = RouteTrim.FromVehicle(P(0f, 42f), Line(0f, 0f, 0f, 100f, 10), Line(0f, 100f, 50f, 100f, 5));
            Assert.Equal(42f, route[0].Z);
            Assert.True(route.Skip(1).Take(6).All(p => p.Z > 42f));   // Nothing behind the vehicle
            Assert.Equal(50f, route[route.Count - 1].X);
        }

        [Fact]
        public void RouteKeepsTheOrderOfTheSteps()
        {
            List<MapPoint> route = RouteTrim.FromVehicle(P(0f, 5f), Line(0f, 0f, 0f, 100f, 10), Line(0f, 100f, 0f, 200f, 10));
            for (int i = 1; i < route.Count; i++)
            {
                Assert.True(route[i].Z >= route[i - 1].Z);
            }
        }

        [Fact]
        public void RouteWithoutCurrentStepStillStartsAtTheVehicle()
        {
            List<MapPoint> route = RouteTrim.FromVehicle(P(3f, 3f), new List<MapPoint>(), Line(0f, 10f, 0f, 20f, 2));
            Assert.Equal(3f, route[0].X);
            Assert.Equal(4, route.Count);
        }

        [Fact]
        public void AlignmentSaysAheadOrBehind()
        {
            List<MapPoint> north = RouteTrim.FromVehicle(P(0f, 0f), Line(0f, 0f, 0f, 50f, 5), null);
            Assert.True(RouteTrim.Alignment(P(0f, 0f), 0f, north) > 0.9f);      // Heading 0 = +z
            Assert.True(RouteTrim.Alignment(P(0f, 0f), 180f, north) < -0.9f);   // Driving south: the route is behind
            Assert.Null(RouteTrim.Alignment(P(0f, 0f), 0f, new[] { P(0f, 1f) }));
        }

        [Fact]
        public void LengthIsTheGroundLength()
        {
            Assert.Equal(150f, RouteTrim.Length(new[] { P(0f, 0f), P(0f, 100f), P(50f, 100f) }), 3);
        }

        [Fact]
        public void SnapshotKeepsRouteAndStepApart()
        {
            var v = new VehicleSnapshot(1, FleetKind.Garbage, 2, 0f, 0f, 0f, 0f, VehicleState.Moving, 5f, -1, 17, 4);
            Assert.Equal(17, v.PathIndex);
            Assert.Equal(4, v.Step);
        }

        [Fact]
        public void HomeMarksGrowWithTheZoomUpToTheMaximum()
        {
            Assert.Equal(NatureLayer.HomeMeters, NatureLayer.HomeSize(1f));
            Assert.True(NatureLayer.HomeSize(2f) > NatureLayer.HomeSize(1f));
            Assert.Equal(NatureLayer.MaxHomeMeters, NatureLayer.HomeSize(NatureLayer.MaxZoomScale));
        }
    }
}
