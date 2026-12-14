using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Planning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Fractional workers per block: the game gives float values, which must not be truncated.</summary>
    public class V7FractionTests
    {
        [Theory]
        [InlineData(0.5f, 50)]   // 125 people at 2.5 per block (truncation gave 0)
        [InlineData(2.5f, 10)]   // exact
        [InlineData(2.4f, 11)]   // 10.4 blocks
        [InlineData(0f, 0)]
        public void FractionalWorkersPerBlockAreKept(float workersPerBlock, int blocks)
        {
            var numbers = new ServiceNumbers { CapacityPerWorker = 5f, WorkersPerBlock = workersPerBlock };

            Assert.Equal(blocks, BuildingAdvisor.BlocksFor(125f, numbers));
        }

        [Fact]
        public void HalfAWorkerPerBlockGivesHalfTheWorkers()
        {
            var numbers = new ServiceNumbers { CapacityPerWorker = 5f, WorkersPerBlock = 0.5f };

            Assert.Equal(25, BuildingAdvisor.Plan(125f, 50, numbers, 0f).Workers);
        }
    }
}
