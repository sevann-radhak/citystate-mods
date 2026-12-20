using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;

namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// Plain copy of one service building, read from the game once per scan.
    /// The analysis works only on this type, so it can be tested without the game.
    /// </summary>
    public sealed class BuildingSnapshot
    {
        /// <summary>Index of the lot in the game's lot list. Used to find the building again.</summary>
        public int LotIndex { get; init; }

        /// <summary>Service group of the building.</summary>
        public Category Category { get; init; }

        /// <summary>Building type name as the game shows it (already localized by the game).</summary>
        public string TypeName { get; init; } = string.Empty;

        public bool IsBuilt { get; init; }
        public bool IsOpen { get; init; }
        public bool IsConstructing { get; init; }
        public bool IsUpgrading { get; init; }
        public bool IsVacant { get; init; }

        /// <summary>The game's state of the lot (LotState). Null: unknown (old snapshots and tests). Used for the cause of an abandoned building.</summary>
        public LotStatus? Status { get; init; }

        /// <summary>Residents or users served.</summary>
        public float Users { get; init; }

        /// <summary>Places the building offers.</summary>
        public float Capacity { get; init; }

        /// <summary>Places the building offers with every job filled (GAME-MECHANICS §3).</summary>
        public float ExpectedCapacity { get; init; }

        public float Workers { get; init; }
        public float Jobs { get; init; }

        /// <summary>Budget funding for this estate type, 0 to 100.</summary>
        public float FundingPercent { get; init; } = 100f;

        /// <summary>Budget of this building, 0 to 100 (LotData.budget, set in the inspector). It scales the cost and the quality of the service.</summary>
        public float BuildingBudget { get; init; } = 100f;

        /// <summary>Layout yield multiplier from the building design.</summary>
        public float DesignYield { get; init; }

        public int Floors { get; init; }
        public int MaxFloors { get; init; }

        /// <summary>Game rule (Census.GetExpansion): built and the next size is within the maximum. Null: unknown.</summary>
        public bool? GameCanExpand { get; init; }

        /// <summary>Can expand: the game's answer, else the old rule (Floors below MaxFloors).</summary>
        public bool CanExpand => GameCanExpand ?? Floors < MaxFloors;

        /// <summary>Capacity after EXPAND (game units). 0 when unknown.</summary>
        public float ExpandCapacity { get; init; }

        /// <summary>Price of EXPAND (ConstructionPrice(next) - ConstructionPrice(now)). 0 when unknown.</summary>
        public float ExpandPrice { get; init; }

        /// <summary>Budget.CanAfford(ExpandPrice). True when unknown.</summary>
        public bool CanAffordExpand { get; init; } = true;

        /// <summary>EXPAND costs more than the cash but the game can pay it with an automatic loan.</summary>
        public bool ExpandWithLoan { get; init; }

        /// <summary>1.3.2 F2: monthly cost after EXPAND (LotData.GetServiceCost of the occupants after it). 0 when unknown.</summary>
        public float ExpandMonthlyCost { get; init; }

        /// <summary>1.3.2 F2: capacity after EXPAND divided by the capacity now (the jobs). 0 when unknown.</summary>
        public float ExpandFactor { get; init; }

        /// <summary>1.3.2 F2: price of a new building with the same floors (ConstructionPrice(floors now)). 0 when unknown.</summary>
        public float CopyPrice { get; init; }

        /// <summary>Size step, 1-based (EstateUtils.FloorsToStep + 1). 0 when unknown.</summary>
        public int Level { get; init; }

        public int MaxLevel { get; init; }

        /// <summary>The game's inspector factor (PowerWaterWaste.PeoplePerUnit): 1, except hospitals (residents per patient).</summary>
        public float PeoplePerUnit { get; init; } = 1f;

        public float ShownUsers => Users * PeoplePerUnit;

        public float ShownCapacity => Capacity * PeoplePerUnit;

        /// <summary>One block of the service: ServiceWorkersPerBlock(service) x ServiceCapacityPerWorker(service).</summary>
        public float BlockCapacity { get; init; }

        /// <summary>lu.subscribersLotIndices.Count > 0 (the game's Expenses alert needs it).</summary>
        public bool HasSubscribers { get; init; }

        /// <summary>Checks that found no road access. Five or more means blocked.</summary>
        public int RoadlessPasses { get; init; }

        /// <summary>LotUnit.lostRoadAccess: the lot lost its street. After five checks the game closes it.</summary>
        public bool LostRoadAccess { get; init; }

        /// <summary>LotData.failedPathfinds: path searches of the workers that failed (LotData.cs:95). The game's NoRoute alert needs it.</summary>
        public int FailedPathfinds { get; init; }

        /// <summary>Checks that found flooding. Five or more means flooded.</summary>
        public int FloodChecks { get; init; }

        /// <summary>Service area of the building. Null when it has none (utilities, prisons, parks).</summary>
        public CoverageService? Service { get; init; }

        /// <summary>Native sub-type (chip) of the building. None when the category has no sub-types.</summary>
        public CityAdvisor.src.Core.Domain.ServiceKind Kind { get; init; }

        /// <summary>The game's own service type id (EstateUtils index), used to find its picture. -1 = none.</summary>
        public int NativeType { get; init; } = -1;

        /// <summary>Monthly cost of the service: wages and funding. Zero when closed.</summary>
        public float MonthlyCost { get; init; }

        /// <summary>True for a bus depot. The game never gives a depot workers: it is judged by its buses (World.cs, Census.cs).</summary>
        public bool IsFleet { get; init; }

        /// <summary>Buses of the depot in use on the lines. Depots only.</summary>
        public int FleetInUse { get; init; }

        /// <summary>Buses of the depot. Depots only.</summary>
        public int FleetSize { get; init; }

        /// <summary>Scans in a row with no bus of the depot in use. Set before the analysis.</summary>
        public int IdleScans { get; set; }

        /// <summary>Fill trend from the monthly history. Set by the history before the analysis.</summary>
        public UsageTrend Trend { get; set; } = UsageTrend.Unknown;

        /// <summary>World position, for the map marker and the camera.</summary>
        public float X { get; init; }
        public float Y { get; init; }
        public float Z { get; init; }
    }
}
