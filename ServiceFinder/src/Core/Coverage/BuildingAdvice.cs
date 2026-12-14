using System;

namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>What to build for a gap: how many people, workers, blocks, buildings and what it costs per month.</summary>
    public readonly struct BuildingAdvice
    {
        public BuildingAdvice(int neededPeople, int workers, int blocks, int buildings, int blocksPerBuilding,
            int neededPeoplePerBuilding, float monthlyCost, float shareOfServiceSpend, float growth)
        {
            NeededPeople = neededPeople;
            Workers = workers;
            Blocks = blocks;
            Buildings = buildings;
            BlocksPerBuilding = blocksPerBuilding;
            NeededPeoplePerBuilding = neededPeoplePerBuilding;
            MonthlyCost = monthlyCost;
            ShareOfServiceSpend = shareOfServiceSpend;
            Growth = growth;
        }

        /// <summary>Capacity the new service must reach: covered demand times growth.</summary>
        public int NeededPeople { get; }

        /// <summary>Workers the buildings need in total. Assumes a layout yield of 1.0.</summary>
        public int Workers { get; }

        /// <summary>Blocks in total. Each block holds a fixed number of workers.</summary>
        public int Blocks { get; }

        /// <summary>One building when it fits the floors of a normal lot, else more.</summary>
        public int Buildings { get; }

        public int BlocksPerBuilding { get; }

        /// <summary>Capacity of each building when there is more than one.</summary>
        public int NeededPeoplePerBuilding { get; }

        /// <summary>Monthly cost of all buildings: wages and lot costs, at the funding and the wage index.</summary>
        public float MonthlyCost { get; }

        /// <summary>Share of the current monthly service spend, 0 to 1. Zero when there is no spend yet.</summary>
        public float ShareOfServiceSpend { get; }

        /// <summary>Growth factor used: 1.25 when rising or unknown, 1.10 when flat or falling.</summary>
        public float Growth { get; }
    }

    /// <summary>
    /// Sizes a new service from the demand it would cover. Uses the game's own formulas (passed in), so the
    /// numbers match the game's inspector. Pure logic, so the tests cover it.
    /// </summary>
    public static class BuildingAdvisor
    {
        public const float RisingGrowth = 1.25f;
        public const float FlatGrowth = 1.10f;

        /// <param name="coveredDemand">People (or jobs) the new building would serve.</param>
        /// <param name="trendRisingOrUnknown">True when the category fills up or the trend is unknown.</param>
        /// <param name="capacityPerWorker">Places served per worker (game formula).</param>
        /// <param name="workersPerBlock">Workers per block (game formula). A float: 0.5 and 2.5 are real values.</param>
        /// <param name="maxFloors">Floors a normal lot allows (game formula). Blocks above it need a second building.</param>
        /// <param name="costPerWorker">Monthly wage cost per worker (game formula).</param>
        /// <param name="costLot">Monthly cost per lot (game formula).</param>
        /// <param name="fundingPercent">Budget funding of the service, 0 to 100.</param>
        /// <param name="wageIndex">The game's wage index. 1 when unknown.</param>
        /// <param name="totalServiceCost">Current monthly spend of all services of the city. Zero when unknown.</param>
        public static BuildingAdvice Plan(float coveredDemand, bool trendRisingOrUnknown, float capacityPerWorker,
            float workersPerBlock, int maxFloors, float costPerWorker, float costLot, float fundingPercent,
            float wageIndex, float totalServiceCost)
        {
            float growth = trendRisingOrUnknown ? RisingGrowth : FlatGrowth;
            int needed = (int)Math.Ceiling(Math.Max(0f, coveredDemand) * growth);
            int workers = capacityPerWorker > 0f ? (int)Math.Ceiling(needed / capacityPerWorker) : 0;
            int blocks = workersPerBlock > 0f ? (int)Math.Ceiling(workers / (double)workersPerBlock) : 0;

            // More blocks than the lot allows floors: split the same numbers over more buildings.
            int buildings = maxFloors > 0 && blocks > maxFloors ? (int)Math.Ceiling(blocks / (double)maxFloors) : 1;
            int blocksEach = buildings > 0 ? (int)Math.Ceiling(blocks / (double)buildings) : blocks;
            int neededEach = buildings > 0 ? (int)Math.Ceiling(needed / (double)buildings) : needed;

            float funding = Math.Max(0f, Math.Min(100f, fundingPercent)) / 100f;
            float wage = wageIndex > 0f ? wageIndex : 1f;
            float cost = (workers * costPerWorker + buildings * costLot) * funding * wage;
            float share = totalServiceCost > 0f ? cost / totalServiceCost : 0f;

            return new BuildingAdvice(needed, workers, blocks, buildings, blocksEach, neededEach, cost, share, growth);
        }
    }
}
