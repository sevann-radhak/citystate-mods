using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Outcomes;
using System;
using System.Collections.Generic;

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

        /// <summary>Buses that the bus lines need (TrafficManager.linesBusesNeeded). Zero when unknown.</summary>
        public int LinesBusesNeeded { get; init; }

        /// <summary>Buses of all the depots (TrafficManager.depotBuses). Zero when unknown.</summary>
        public int DepotBuses { get; init; }

        /// <summary>
        /// Buses the lines need for each bus of the depots, as the game colours the depot icon
        /// (MainInterface: linesBusesNeeded / max(depotBuses, 1)). Zero without lines.
        /// </summary>
        public float BusFleetLoad => LinesBusesNeeded / (float)System.Math.Max(DepotBuses, 1);

        /// <summary>Months until each utility network reaches the critical mark at its pace (NetworkHistory). Empty when unknown.</summary>
        public IReadOnlyDictionary<Category, int> NetworkMonths { get; set; } = new Dictionary<Category, int>();

        /// <summary>The game's alert counts, index = (int)<see cref="GameAlert"/> (MainInterface.alertCounts). Empty when not read.</summary>
        public IReadOnlyList<int> GameAlerts { get; init; } = Array.Empty<int>();

        /// <summary>The health values of the homes with residents (SPEC v8.3). Empty when not read.</summary>
        public IReadOnlyList<HomeHealthInput> Homes { get; init; } = Array.Empty<HomeHealthInput>();

        /// <summary>Nature near the homes. Empty when not read.</summary>
        public NatureSummary Nature { get; init; } = NatureSummary.Empty;

        /// <summary>
        /// Consumption and capacity of each utility network (PowerWaterWaste), for the capacity the network needs.
        /// Empty when not read.
        /// </summary>
        public IReadOnlyDictionary<Category, (float Consumption, float Capacity)> NetworkUse { get; init; }
            = new Dictionary<Category, (float Consumption, float Capacity)>();

        /// <summary>Finances, goals of the next star and pulse of the city, for the City tab. Null when not read.</summary>
        public CityOverview Overview { get; init; }

        /// <summary>
        /// Average education (0 to 100) of the residents of the homes under the game's security alert. Null when there
        /// are none or it was not read.
        /// </summary>
        public float? SecurityAlertEducation { get; init; }

        /// <summary>Lots with homes in the city (built or not). Zero when unknown.</summary>
        public int ResidentialLots { get; init; }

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
