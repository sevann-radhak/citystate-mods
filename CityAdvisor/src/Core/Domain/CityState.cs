namespace CityAdvisor.src.Core.Domain
{
    /// <summary>City-wide values that the diagnosis rules need.</summary>
    public sealed class CityState
    {
        /// <summary>True when the city is bankrupt: the game closes services.</summary>
        public bool IsBankrupt { get; init; }

        /// <summary>True when the city has a built fire station. Fire is ignored otherwise (not in Early Access).</summary>
        public bool HasFireBuildings { get; init; }

        /// <summary>Residents of the city. Null when unknown: then no city stage rule applies.</summary>
        public int? Population { get; init; }

        /// <summary>The game's monthly cash flow: income minus spending. Null when unknown.</summary>
        public float? MonthlyCashFlow { get; init; }

        /// <summary>Power network load, 0 to 1 or more.</summary>
        public float PowerLoad { get; init; }

        /// <summary>Water network load, 0 to 1 or more.</summary>
        public float WaterLoad { get; init; }

        /// <summary>Waste network load, 0 to 1 or more.</summary>
        public float WasteLoad { get; init; }

        /// <summary>Network load of a utility category. Other categories return 0.</summary>
        public float NetworkLoad(Category category)
        {
            return category switch
            {
                Category.Energy => PowerLoad,
                Category.Water => WaterLoad,
                Category.Waste => WasteLoad,
                _ => 0f,
            };
        }
    }
}
