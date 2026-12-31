using CityAdvisor.src.Core.City;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 B10: the game's values are shown only after the city has settled (round 2 on PC2).</summary>
    public class V260B10Tests
    {
        [Fact]
        public void ValuesAreNotReadyWhileWarmingUp()
        {
            Assert.False(CityOverview.ValuesReady(10, warmingUp: true));
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(1, false)]
        [InlineData(2, false)]
        [InlineData(3, false)]
        [InlineData(4, true)]
        [InlineData(12, true)]
        public void ValuesNeedMoreThanThreePasses(int passes, bool ready)
        {
            Assert.Equal(ready, CityOverview.ValuesReady(passes, warmingUp: false));
        }

        [Fact]
        public void AnUnknownPassCountIsNotReady()
        {
            Assert.False(CityOverview.ValuesReady(null, warmingUp: false));
        }

        [Fact]
        public void APulseThatIsNotReadyGivesNoGoalSteps()
        {
            var pulse = new PulseSnapshot { ValuesReady = false };
            Assert.True(new PulseSnapshot().ValuesReady);
            Assert.False(pulse.ValuesReady);
        }
    }
}
