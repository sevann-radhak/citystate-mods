using CityAdvisor.src.Core.Planning;
using System;

namespace CityAdvisor.src.Core.Coverage
{
    /// <summary>One new building: its places, workers, blocks and monthly cost.</summary>
    public readonly struct BuildingAdvice
    {
        public BuildingAdvice(int people, int workers, int blocks, float monthlyCost, float shareOfServiceSpend)
        {
            People = people;
            Workers = workers;
            Blocks = blocks;
            MonthlyCost = monthlyCost;
            ShareOfServiceSpend = shareOfServiceSpend;
        }

        /// <summary>Places the building must offer. No growth factor. Never more than its blocks give.</summary>
        public int People { get; }

        /// <summary>Workers of all its blocks. Assumes a layout yield of 1.0.</summary>
        public int Workers { get; }

        /// <summary>Blocks over all floors: the game counts every block of the building, not its floors.</summary>
        public int Blocks { get; }

        /// <summary>Monthly cost: wages and lot cost, at the funding and the wage index.</summary>
        public float MonthlyCost { get; }

        /// <summary>Share of the current monthly service spend, 0 to 1. Zero when there is no spend yet.</summary>
        public float ShareOfServiceSpend { get; }
    }

    /// <summary>Sizes one new building with the game's own numbers (GAME-MECHANICS §3). Pure logic.</summary>
    public static class BuildingAdvisor
    {
        private const double RoundingMargin = 0.0001;   // Float noise must not add a block

        /// <summary>Whole blocks for the needed places. At least one when there is a need; 0 without game numbers.</summary>
        public static int BlocksFor(float needed, ServiceNumbers numbers)
        {
            return needed <= 0f || numbers.BlockCapacity <= 0f
                ? 0
                : Math.Max(1, (int)Math.Ceiling((needed / (double)numbers.BlockCapacity) - RoundingMargin));
        }

        /// <param name="needed">Places missing in the city.</param>
        /// <param name="blocks">Blocks of the building, from <see cref="BlocksFor"/> or fewer.</param>
        /// <param name="numbers">The game's numbers of the service.</param>
        /// <param name="totalServiceCost">Current monthly spend of all services. Zero when unknown.</param>
        public static BuildingAdvice Plan(float needed, int blocks, ServiceNumbers numbers, float totalServiceCost)
        {
            int workers = (int)Math.Ceiling((blocks * (double)numbers.WorkersPerBlock) - RoundingMargin);
            float places = Math.Min(needed, blocks * numbers.BlockCapacity);
            float funding = Math.Max(0f, Math.Min(100f, numbers.FundingPercent)) / 100f;
            float wage = numbers.WageIndex > 0f ? numbers.WageIndex : 1f;
            float cost = ((workers * numbers.CostPerWorker) + numbers.CostPerLot) * funding * wage;
            return new BuildingAdvice((int)Math.Ceiling(places - RoundingMargin), workers, blocks, cost,
                totalServiceCost > 0f ? cost / totalServiceCost : 0f);
        }

        /// <summary>
        /// Monthly cost of a building that is off, when it is switched on with all its jobs filled: wages and lot cost, at the
        /// funding, the wage index and its own budget (the same terms as <see cref="Plan"/>). An off building costs 0 in the game.
        /// </summary>
        public static float SwitchOnCost(float jobs, float buildingBudget, ServiceNumbers numbers)
        {
            float funding = Math.Max(0f, Math.Min(100f, numbers.FundingPercent)) / 100f;
            float wage = numbers.WageIndex > 0f ? numbers.WageIndex : 1f;
            float budget = Math.Max(0f, Math.Min(100f, buildingBudget)) / 100f;
            return ((Math.Max(0f, jobs) * numbers.CostPerWorker) + numbers.CostPerLot) * funding * wage * budget;
        }
    }
}
