using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.3.0 §6.2: the numbers of the two stops of a detour, found by their streets.</summary>
    public class StopNumbersTests
    {
        [Fact]
        public void TwoStopsThatFollowEachOtherGiveTheirNumbers()
        {
            // Stops on streets 10, 20, 30, 40: the pair 20 to 30 is stops 2 and 3.
            Assert.Equal((2, 3), StopNumbers.Between(new[] { 10, 20, 30, 40 }, 20, 30));
        }

        [Fact]
        public void TheLastToTheFirstStopWrapsAround()
        {
            // The line is a loop: from street 40 back to street 10 is stop 4 to stop 1.
            Assert.Equal((4, 1), StopNumbers.Between(new[] { 10, 20, 30, 40 }, 40, 10));
        }

        [Fact]
        public void NoNumberWhenThePairIsNotOnTheLine()
        {
            Assert.Null(StopNumbers.Between(new[] { 10, 20, 30, 40 }, 20, 40));
        }

        [Fact]
        public void NoNumberWhenTwoPlacesFit()
        {
            // The street pair 20 to 30 appears twice: no number is better than a wrong one.
            Assert.Null(StopNumbers.Between(new[] { 20, 30, 20, 30 }, 20, 30));
        }

        [Fact]
        public void NoNumberForEmptyOrShortLists()
        {
            Assert.Null(StopNumbers.Between(null, 1, 2));
            Assert.Null(StopNumbers.Between(new[] { 10 }, 10, 10));
            Assert.Null(StopNumbers.Between(new int[0], 1, 2));
        }
    }
}
