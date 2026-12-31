using System.Linq;
using CityAdvisor.src.Core.Nature;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 B12: park numbers follow the game's list, so adding a park does not change the others.</summary>
    public class V260B12Tests
    {
        private static ParkFacts Park(int index, float x, int cells = 30)
        {
            return new ParkFacts { GameIndex = index, X = x, Z = 0f, Cells = cells, Have = new float[6], Wanted = new float[6] };
        }

        [Fact]
        public void AddingAParkDoesNotChangeTheNumbersOfTheOthers()
        {
            // Game order: index 0 at X 500, index 1 at X 100. A new park (index 2) sits at X 0, before both by position.
            ParkSummary before = ParkSummary.Of(new[] { Park(0, 500f), Park(1, 100f) }, null);
            ParkSummary after = ParkSummary.Of(new[] { Park(0, 500f), Park(1, 100f), Park(2, 0f) }, null);

            Assert.Equal(1, before.Parks.Single(c => c.Park.X == 500f).Number);
            Assert.Equal(1, after.Parks.Single(c => c.Park.X == 500f).Number);
            Assert.Equal(2, after.Parks.Single(c => c.Park.X == 100f).Number);
            Assert.Equal(3, after.Parks.Single(c => c.Park.X == 0f).Number);
        }

        [Fact]
        public void TheNumberIsTheGameIndexPlusOne()
        {
            ParkSummary s = ParkSummary.Of(new[] { Park(4, 10f), Park(9, 20f) }, null);
            Assert.Equal(new[] { 5, 10 }, s.Parks.Select(c => c.Number).OrderBy(n => n).ToArray());
        }

        [Fact]
        public void ParksWithoutAnIndexKeepTheOldPositionNumbers()
        {
            ParkSummary s = ParkSummary.Of(new[] { Park(-1, 300f), Park(-1, 100f) }, null);
            Assert.Equal(1, s.Parks.Single(c => c.Park.X == 100f).Number);
            Assert.Equal(2, s.Parks.Single(c => c.Park.X == 300f).Number);
        }

        [Fact]
        public void SmallParksKeepTheirGameNumberEvenWhenNotListed()
        {
            // Index 0 is too small to be listed: the next listed park is still 2, not 1.
            ParkSummary s = ParkSummary.Of(new[] { Park(0, 10f, cells: 5), Park(1, 20f) }, null);
            Assert.Equal(2, Assert.Single(s.Parks).Number);
        }
    }
}
