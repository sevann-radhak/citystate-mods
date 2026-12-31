using System.Linq;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Nature;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 D: the park pins of the map.</summary>
    public class V260ParkPinTests
    {
        [Fact]
        public void NoSummaryGivesNoPins()
        {
            Assert.Empty(ParkPinModel.Of(null));
        }

        [Fact]
        public void AParkShowsItsScoreAndAGapShowsAPlus()
        {
            var summary = new ParkSummary
            {
                Parks = new[]
                {
                    new ParkCard { Number = 1, Score = 28, Exact = true, Level = Severity.Warning, Park = new ParkFacts { X = 1f, Y = 2f, Z = 3f } },
                },
                Gap = new ParkGap { Residents = 420, X = 4f, Y = 5f, Z = 6f },
            };
            var pins = ParkPinModel.Of(summary).ToList();
            Assert.Equal(2, pins.Count);
            Assert.Equal("28", pins[0].Label);
            Assert.False(pins[0].Gap);
            Assert.Equal("+", pins[1].Label);
            Assert.True(pins[1].Gap);
        }

        [Fact]
        public void ANotExactParkShowsTheDotsAndNoGapMeansNoPin()
        {
            var summary = new ParkSummary
            {
                Parks = new[] { new ParkCard { Number = 2, Score = 0, Exact = false, Park = new ParkFacts() } },
                Gap = new ParkGap { Residents = 0 },
            };
            var pins = ParkPinModel.Of(summary).ToList();
            Assert.Single(pins);
            Assert.Equal("\u2026", pins[0].Label);
        }
    }
}
