using ServiceFinder.src.Core.Coverage;
using Xunit;

namespace ServiceFinder.Tests
{
    /// <summary>Fractional workers per block: the game gives float values, which must not be truncated.</summary>
    public class V7FractionTests
    {
        [Fact]
        public void HalfWorkerPerBlockDoublesTheBlocks()
        {
            // 125 people at 5 per worker = 25 workers; 0.5 workers per block = 50 blocks (truncation gave 0).
            BuildingAdvice a = BuildingAdvisor.Plan(100f, true, 5f, 0.5f, 100, 0f, 0f, 100f, 1f, 0f);
            Assert.Equal(25, a.Workers);
            Assert.Equal(50, a.Blocks);
        }

        [Fact]
        public void TwoAndAHalfWorkersPerBlockRoundsBlocksUp()
        {
            // 25 workers / 2.5 = 10 blocks exactly.
            BuildingAdvice exact = BuildingAdvisor.Plan(100f, true, 5f, 2.5f, 100, 0f, 0f, 100f, 1f, 0f);
            Assert.Equal(10, exact.Blocks);

            // 25 workers / 2.4 = 10.4, so 11 blocks.
            BuildingAdvice up = BuildingAdvisor.Plan(100f, true, 5f, 2.4f, 100, 0f, 0f, 100f, 1f, 0f);
            Assert.Equal(11, up.Blocks);
        }

        [Fact]
        public void ZeroWorkersPerBlockGivesNoBlocks()
        {
            BuildingAdvice a = BuildingAdvisor.Plan(100f, true, 5f, 0f, 100, 0f, 0f, 100f, 1f, 0f);
            Assert.Equal(0, a.Blocks);
        }
    }
}
