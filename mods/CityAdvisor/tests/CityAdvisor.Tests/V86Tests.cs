using System.Linq;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>The vehicle position check ignores agents without a place, needs 5 samples and recovers after a failure.</summary>
    public class V86Tests
    {
        private static readonly RoadShape Road = new(new[] { new MapPoint(100f, 0f, 0f), new MapPoint(1100f, 0f, 0f) }, 6f);

        private static VehicleSnapshot V(int agent, float x, float y, float z, VehicleState state = VehicleState.Moving) =>
            new VehicleSnapshot(agent, FleetKind.Garbage, 260, x, y, z, 0f, state, 5f);

        private static VehicleSnapshot[] OnRoad(int count) =>
            Enumerable.Range(1, count).Select(i => V(i, 150f + (i * 50f), 2f, 1f)).ToArray();

        private static VehicleSnapshot[] OffRoad(int count) =>
            Enumerable.Range(1, count).Select(i => V(i, 150f + (i * 50f), 2f, 500f)).ToArray();

        [Theory]
        [InlineData(0f, 0f, 1f)]
        [InlineData(0f, 0f, 0f)]
        [InlineData(0f, 0f, 2500f)]
        [InlineData(float.NaN, 2f, 5f)]
        [InlineData(5f, float.PositiveInfinity, 5f)]
        [InlineData(5f, 2f, float.NegativeInfinity)]
        public void UnwrittenPlacesAreNotValid(float x, float y, float z)
        {
            Assert.False(VehiclePositionCheck.IsValidPosition(x, y, z));
        }

        [Theory]
        [InlineData(300f, 2f, 1f)]
        [InlineData(0f, 3f, 400f)]
        [InlineData(250f, 0f, 0f)]
        public void WrittenPlacesAreValid(float x, float y, float z)
        {
            Assert.True(VehiclePositionCheck.IsValidPosition(x, y, z));
        }

        [Fact]
        public void TheCheckIgnoresAgentsAtTheOrigin()
        {
            // The log case: agents at (0, 0, 1) far from every road. With them left out, the vehicles on the road pass.
            var vehicles = OnRoad(5).Concat(Enumerable.Range(100, 20).Select(i => V(i, 0f, 0f, 1f))).ToArray();
            Assert.Equal(5, VehiclePositionCheck.Samples(vehicles));
            float? median = VehiclePositionCheck.MedianOffRoad(vehicles, new[] { Road });
            Assert.Equal(0f, median.Value, 2);
            Assert.True(VehiclePositionCheck.Passes(median));
        }

        [Fact]
        public void OnlyAgentsAtTheOriginDecideNothing()
        {
            var vehicles = Enumerable.Range(1, 20).Select(i => V(i, 0f, 0f, 1f)).ToArray();
            Assert.Equal(0, VehiclePositionCheck.Samples(vehicles));
            Assert.Null(VehiclePositionCheck.MedianOffRoad(vehicles, new[] { Road }));
        }

        [Fact]
        public void TheCheckNeedsFiveValidSamples()
        {
            Assert.Null(VehiclePositionCheck.MedianOffRoad(OffRoad(4), new[] { Road }));
            Assert.False(VehiclePositionCheck.Passes(VehiclePositionCheck.MedianOffRoad(OffRoad(5), new[] { Road })));
            // Parked vehicles do not count as samples.
            var parked = OnRoad(4).Append(V(9, 400f, 2f, 1f, VehicleState.Parked)).ToArray();
            Assert.Equal(4, VehiclePositionCheck.Samples(parked));
            Assert.Null(VehiclePositionCheck.MedianOffRoad(parked, new[] { Road }));
        }

        [Fact]
        public void TooFewSamplesDoNotHideTheMarkers()
        {
            var gate = new PositionCheckGate();
            Assert.True(gate.ShowMarkers);
            Assert.False(gate.Take(VehiclePositionCheck.MedianOffRoad(OffRoad(3), new[] { Road }), 1f));
            Assert.Equal(PositionCheckState.Unknown, gate.State);
            Assert.True(gate.ShowMarkers);
            Assert.True(gate.Due(1.25f));   // Tried again at the next read
        }

        [Fact]
        public void APassEndsTheChecks()
        {
            var gate = new PositionCheckGate();
            Assert.True(gate.Take(VehiclePositionCheck.MedianOffRoad(OnRoad(5), new[] { Road }), 1f));
            Assert.Equal(PositionCheckState.Passed, gate.State);
            Assert.True(gate.ShowMarkers);
            Assert.False(gate.Due(1000f));
        }

        [Fact]
        public void AFailureHidesTheMarkersAndRetriesEvery30Seconds()
        {
            var gate = new PositionCheckGate();
            Assert.True(gate.Take(VehiclePositionCheck.MedianOffRoad(OffRoad(6), new[] { Road }), 10f));
            Assert.Equal(PositionCheckState.Failed, gate.State);
            Assert.False(gate.ShowMarkers);
            Assert.False(gate.Due(10.25f));
            Assert.False(gate.Due(39.9f));
            Assert.True(gate.Due(40f));

            // The retry fails again: still hidden, next retry 30 s later, no change to log.
            Assert.False(gate.Take(VehiclePositionCheck.MedianOffRoad(OffRoad(6), new[] { Road }), 40f));
            Assert.False(gate.ShowMarkers);
            Assert.False(gate.Due(60f));
            Assert.True(gate.Due(70f));

            // A retry with too few samples decides nothing and waits for the next retry.
            Assert.False(gate.Take(VehiclePositionCheck.MedianOffRoad(OffRoad(2), new[] { Road }), 70f));
            Assert.False(gate.ShowMarkers);
            Assert.False(gate.Due(80f));

            // The next retry passes: the markers come back.
            Assert.True(gate.Due(100f));
            Assert.True(gate.Take(VehiclePositionCheck.MedianOffRoad(OnRoad(5), new[] { Road }), 100f));
            Assert.Equal(PositionCheckState.Passed, gate.State);
            Assert.True(gate.ShowMarkers);
        }

        [Fact]
        public void AReadErrorIsRetriedToo()
        {
            var gate = new PositionCheckGate();
            Assert.True(gate.Fail(5f));
            Assert.False(gate.ShowMarkers);
            Assert.True(gate.Due(35f));
            Assert.True(gate.Take(VehiclePositionCheck.MedianOffRoad(OnRoad(7), new[] { Road }), 35f));
            Assert.True(gate.ShowMarkers);
        }

        [Fact]
        public void ANewCityIsCheckedAgain()
        {
            var gate = new PositionCheckGate();
            _ = gate.Fail(5f);
            gate.Reset();
            Assert.Equal(PositionCheckState.Unknown, gate.State);
            Assert.True(gate.ShowMarkers);
            Assert.True(gate.Due(6f));
        }
    }
}
