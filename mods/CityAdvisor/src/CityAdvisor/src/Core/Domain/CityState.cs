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

        /// <summary>Residents now minus residents 30 days ago (World.populationByDay): the number of the game's bar. Null when not read.</summary>
        public int? PopulationChange30 { get; init; }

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

        /// <summary>2.6.0 D: the parks of the game (ParkReader), in the game's order. Empty when not read or when the game has no park score.</summary>
        public IReadOnlyList<CityAdvisor.src.Core.Nature.ParkFacts> GameParks { get; init; } = Array.Empty<CityAdvisor.src.Core.Nature.ParkFacts>();

        /// <summary>Wealth values of the homes with residents (P1, P2, P9). Null on a read error.</summary>
        public IReadOnlyList<HomeWealthInput> WealthHomes { get; init; }

        /// <summary>Nature near the homes. Empty when not read.</summary>
        public NatureSummary Nature { get; init; } = NatureSummary.Empty;

        /// <summary>
        /// Consumption and capacity of each utility network (PowerWaterWaste), for the capacity the network needs.
        /// Empty when not read.
        /// </summary>
        public IReadOnlyDictionary<Category, (float Consumption, float Capacity)> NetworkUse { get; init; }
            = new Dictionary<Category, (float Consumption, float Capacity)>();

        /// <summary>Finances, goals of the next star and pulse of the city, for the City tab. Null when not read.</summary>
        public CityOverview Overview { get; set; }   // 2.7.0 rev 1: set after the read (the other mods' money)

        /// <summary>The crime values of the lots near the lots with low security (CrimeOutlook). Empty when not read or none at risk.</summary>
        public IReadOnlyList<CrimeInput> Crime { get; init; } = Array.Empty<CrimeInput>();

        /// <summary>The icons of the game's alerts with the lot each sits on. Empty when the list could not be read.</summary>
        public IReadOnlyList<AlertSpot> AlertSpots { get; init; } = Array.Empty<AlertSpot>();

        /// <summary>The labour market. Null when not read.</summary>
        public JobsSnapshot Jobs { get; init; }

        /// <summary>1.6.0 §4.9.8: what "Ver dónde" needs about the lots, for the sector with the most demand. Null when not read.</summary>
        public CityAdvisor.src.Core.Zoning.ZoneFacts Zone { get; init; }

        /// <summary>The numbers of the lots with a land value, parking or workers alert.</summary>
        public IReadOnlyList<AlertLot> AlertLots { get; init; } = Array.Empty<AlertLot>();

        /// <summary>Resilience of each class and which classes are low and middle income, for the crime steps. Null when not read.</summary>
        public CrimeClasses CrimeClasses { get; init; }

        /// <summary>Which parts of the mod still match the game (version check). All on by default.</summary>
        public CityAdvisor.src.Core.Robustness.ContractState Contract { get; set; } = CityAdvisor.src.Core.Robustness.ContractState.Ok;

        /// <summary>Park lots (ServiceType.Park). They have no users or coverage, so they are not a category.</summary>
        public IReadOnlyList<ParkSnapshot> Parks { get; init; } = Array.Empty<ParkSnapshot>();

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
