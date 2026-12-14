namespace CityAdvisor.src.Core.Planning
{
    /// <summary>The game's numbers for one service type (GAME-MECHANICS §3). Read from the game once per scan.</summary>
    public sealed class ServiceNumbers
    {
        /// <summary>Places served per worker. 0.5 is a real value (hospital).</summary>
        public float CapacityPerWorker { get; init; }

        public float WorkersPerBlock { get; init; }

        public float CostPerWorker { get; init; }

        public float CostPerLot { get; init; }

        /// <summary>Budget funding of the service, 0 to 100.</summary>
        public float FundingPercent { get; init; } = 100f;

        /// <summary>The game's wage index. 1 when unknown.</summary>
        public float WageIndex { get; init; } = 1f;

        /// <summary>Capacity of one block: workers per block times capacity per worker (§6).</summary>
        public float BlockCapacity => WorkersPerBlock * CapacityPerWorker;
    }
}
