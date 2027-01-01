using System.Linq;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    public class LifeLightsTests
    {
        [Fact]
        public void TheNearestWorksTakeTheLightsFirst()
        {
            int[] given = LifeLights.Share(new[] { 300f, 50f, 100f, 200f }, new[] { 14, 14, 8, 8 });
            Assert.Equal(new[] { 0, 14, 8, 2 }, given);
        }

        [Fact]
        public void NeverMoreThanTheMaximum()
        {
            int[] given = LifeLights.Share(Enumerable.Repeat(10f, 12).ToArray(), Enumerable.Repeat(14, 12).ToArray());
            Assert.Equal(LifeLights.MaxLights, given.Sum());
            Assert.True(given.Count(n => n > 0) <= LifeLights.MaxWorks);
        }

        [Fact]
        public void AFarWorkHasNoLight()
        {
            Assert.Equal(new[] { 0 }, LifeLights.Share(new[] { LifeLights.Range + 1f }, new[] { 6 }));
        }
    }
}
