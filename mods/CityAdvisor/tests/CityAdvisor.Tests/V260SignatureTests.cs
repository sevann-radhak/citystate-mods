using System.Collections.Generic;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 E: a new name, stop name or connection of another mod's line changes the panel signature.</summary>
    public class V260SignatureTests
    {
        private static OutsideLine Line(string name, string stop, bool? connected = true) => new OutsideLine
        {
            Name = name,
            Shape = new TransitLine { Id = 7, Number = 1 },
            Stops = new List<OutsideStop> { new OutsideStop { Name = stop, Connected = connected } },
        };

        [Fact]
        public void TheSameLinesGiveTheSameSignature()
        {
            Assert.Equal(OutsideSignature.Of(new[] { Line("A", "X") }), OutsideSignature.Of(new[] { Line("A", "X") }));
            Assert.Equal(OutsideSignature.Of(null), OutsideSignature.Of(new List<OutsideLine>()));
        }

        [Fact]
        public void ARenamedLineChangesTheSignature()
        {
            Assert.NotEqual(OutsideSignature.Of(new[] { Line("A", "X") }), OutsideSignature.Of(new[] { Line("B", "X") }));
        }

        [Fact]
        public void ARenamedStopChangesTheSignature()
        {
            Assert.NotEqual(OutsideSignature.Of(new[] { Line("A", "X") }), OutsideSignature.Of(new[] { Line("A", "Y") }));
        }

        [Fact]
        public void AStopThatLosesItsStreetChangesTheSignature()
        {
            Assert.NotEqual(OutsideSignature.Of(new[] { Line("A", "X", true) }), OutsideSignature.Of(new[] { Line("A", "X", false) }));
        }

        [Fact]
        public void AChangeOfRidersDoesNotStartAScan()
        {
            // CD3j: the 2 s check compares only the names. The riders wait for the scan.
            OutsideLine few = Line("A", "X") with { Riders = 10 };
            OutsideLine many = Line("A", "X") with { Riders = 20 };
            Assert.NotEqual(OutsideSignature.Of(new[] { few }), OutsideSignature.Of(new[] { many }));
            Assert.Equal(OutsideSignature.Names(new[] { few }), OutsideSignature.Names(new[] { many }));
        }

        [Fact]
        public void ARenamedLineStartsAScan()
        {
            Assert.NotEqual(OutsideSignature.Names(new[] { Line("A", "X") }), OutsideSignature.Names(new[] { Line("B", "X") }));
        }

        [Fact]
        public void ARenamedStopStartsAScan()
        {
            Assert.NotEqual(OutsideSignature.Names(new[] { Line("A", "X") }), OutsideSignature.Names(new[] { Line("A", "Y") }));
        }
    }
}
