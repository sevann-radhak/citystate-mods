using System;
using CityAdvisor.src.Core.Nature;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 D: the text keys of the park list. Every improvement has its name key.</summary>
    public class V260ParkUiTests
    {
        [Fact]
        public void EveryImprovementHasAKeyInTheList()
        {
            foreach (ParkWork work in Enum.GetValues(typeof(ParkWork)))
            {
                Assert.Contains(ParkKeys.WorkKey(work), ParkKeys.Keys);
            }
        }

        [Fact]
        public void TheParkKeysAreUnique()
        {
            Assert.Equal(ParkKeys.Keys.Length, System.Linq.Enumerable.Count(System.Linq.Enumerable.Distinct(ParkKeys.Keys)));
        }

        [Fact]
        public void AParkIsNeverAProblem()
        {
            var card = new ParkCard { Number = 1, Score = 5, Exact = true };
            Assert.False(ParkListModel.CountsAsProblem(card));
        }
    }
}
