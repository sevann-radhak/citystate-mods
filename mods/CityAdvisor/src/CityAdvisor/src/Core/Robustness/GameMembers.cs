using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CityAdvisor.src.Core.Robustness
{
    public enum MemberKind
    {
        Field,
        Property,
        Method,
    }

    /// <summary>One member of a game type that the mod reads, with its kind: GetField does not find a property.</summary>
    public sealed record GameMember(string Type, MemberKind Kind, string Name);

    /// <summary>
    /// The game members the mod needs, by part. One list and one search for the check at a city load (GameContract) and for the
    /// contract tests, which run it on the installed Assembly-CSharp.dll: the two cannot say different things.
    /// </summary>
    public static class GameMembers
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        /// <summary>What the lot list reads (design 4.1, 4.9). CanLotUpgradeTo is not here: it is optional (LotCheckReader calls it by reflection).</summary>
        public static readonly IReadOnlyList<GameMember> LotCheck = Of(
            Methods("Economy", "DevelopLot", "FloorsToBuild", "RequiredDemand", "GetLandValueBracketGap", "GetLandValueSupportedFloors",
                "LandValueIsTooLow", "GetLotWealthPotential"),
            Fields("Economy", "toDevelop", "ConstructionDemandMargin", "LandValueBracketRoll"),
            Methods("EstateUtils", "GetAllowedEstates", "GetEstateAbove", "ZoningFloors"),
            Methods("PowerWaterWaste", "HasEnoughCapacity"),
            Fields("PowerWaterWaste", "power_Consumption", "power_Capacity", "water_Consumption", "water_Capacity"),
            Fields("World", "totalMonths", "economy", "estateManager"),
            Properties("World", "cityWarmingUp"),
            Methods("EstateManager", "Get"),
            Fields("Estate", "demand", "maxDemand"),
            Fields("LotManager", "estateData", "lots"),
            Fields("LotUnit", "data", "realtime", "lostRoadAccess", "floodChecks"),
            Properties("LotUnit", "estate", "rci"),
            Fields("LotRealtime", "wealth", "landValue"),
            Fields("LotData", "builtMonth", "zoningMaxFloors", "floorsReal", "state", "booleans"),
            Methods("LotData", "Occupants"),
            Fields("EstateData", "minLandValue"));

        /// <summary>What HomeWealthReader reads (P1).</summary>
        public static readonly IReadOnlyList<GameMember> Wealth = Of(
            Fields("LotRealtime", "productivity", "tax", "propertyRent", "homeValue", "healthcareCost", "commuteSeconds", "wealth",
                "landValue", "landAffordable", "buildingAffordable", "buildingScore", "livability"),
            Fields("LotData", "health", "floorsReal", "households", "residents", "booleans", "center"),
            Methods("LotData", "Occupants"),
            Fields("LotHousehold", "workLotIndex", "members", "householdType", "transitUse"),
            Methods("LotHousehold", "GetWorkingMembers"),
            Methods("LotUnit", "RequireUndergroundParking"),
            Fields("LotUnit", "floodChecks", "roadlessPasses", "lostRoadAccess", "noRoutePasses", "lowLandValuePasses"));

        /// <summary>What the class outlook reads, and the rules of the game it copies (P2).</summary>
        public static readonly IReadOnlyList<GameMember> Classes = Of(
            Fields("Economy", "potentialINF", "potentialLC", "potentialMC", "potentialUC", "toAbandon"),
            Methods("Economy", "DemandTooLowForThisLot", "CanConvertDown", "GetLotWealthPotential", "GetWealthClassShares"),
            Fields("Estate", "demand", "population"),
            Properties("World", "cityWarmingUp"));

        /// <summary>What the city tab reads for the land tax row (1.9.0 B). Optional: a build without them shows no row.</summary>
        public static readonly IReadOnlyList<GameMember> LandTax = Of(
            Fields("Budget", "landTax", "landTaxIncome"),
            Fields("LotRealtime", "lotTiles"),           // 2.7.0 G1
            Methods("Estate", "TaxRateWithLand"));       // 2.7.0 G5

        /// <summary>What the growth list of a business reads (1.7.0 C6). Read only: the game's own functions, no copies.</summary>
        public static readonly IReadOnlyList<GameMember> Growth = Of(
            Methods("Economy", "GetLotDensityPotential", "LandValueIsTooLow", "GetLandValueSupportedFloors", "LandValueNeeded"),
            Methods("EstateUtils", "NextFloors", "ResidentPerBlock", "ZoningFloors"),
            Methods("LotBuilding", "CountInhabitedBlocks", "BuildingTilesByLevel"),
            Fields("EstateData", "maxFloorRealAllowed", "minLandValue"),
            Fields("LotManager", "estateData"),
            Fields("Estate", "demand"),
            Fields("LotRealtime", "landValue"),
            Fields("LotData", "floorsReal", "builtMonth", "zoningMaxFloors"),
            Methods("LotData", "Occupants"),
            // 1.7.0 C3: the productivity line reads the game's own numbers (Game/BusinessReader)
            Fields("LotRealtime", "workforceEducation", "workforceWageAffordability", "workforceQoL", "cost", "tax", "environment",
                "propertyRent", "security", "deliverySeconds", "utilityMultiplier", "laborSupply", "workforce", "productivityHindrance"),
            Fields("LotData", "workers", "jobs", "productivity"));

        /// <summary>What WideningReader reads (1.7.0 B5.7). Read only: the game's box query and the street's own fields.</summary>
        public static readonly IReadOnlyList<GameMember> Widening = Of(
            Fields("RoadTool", "_", "blockCheckLength", "blockCheckInset"),
            Fields("Raycaster", "_", "roadsOnly", "buildingsOnly", "sidewalksOnly", "propsOnly"),
            Fields("Assets", "_"),
            Fields("RoadMesh", "sidewalkType"),
            Properties("RoadMesh", "OneWay"),
            Fields("RoadData", "halfSize", "tunnelSpan"),
            Methods("RoadData", "RoadMesh"),
            Fields("SplineComputer", "roadData"),
            Properties("SplineComputer", "pointCount"),
            Fields("RoadManager", "allRoads"),
            Fields("TrafficNetwork", "linksVersion"),
            Fields("LotUnit", "data"),
            Properties("LotUnit", "rci"),
            Fields("LotData", "lotIndex", "state"),
            Methods("Raycaster", "PickOwner"),
            Methods("Assets", "RoadMeshes"),
            Methods("Utils", "CalculateBezierLength2DGeminiSample", "SplineToBezierPoints", "GetPositionAlongBezierCurve"));

        /// <summary>What the map icons and the right click read (2.2.1). Optional: without them the wheel and the right click keep their old behaviour.</summary>
        public static readonly IReadOnlyList<GameMember> MapInput = Of(
            Methods("Metropolis_Camera", "HandleScrollWheelZoom"),
            Methods("Raycaster", "GetTerrainHeightAt"),
            Fields("Raycaster", "overUI"),
            Methods("SGInput", "GetSecondaryClick", "Typing"),
            Fields("GrandStateAuto", "active"),
            Fields("FloraMatrix", "oceanLevel"));

        /// <summary>2.3.0: the lane editor, the lane links and the bus line stops of the bus guide. Optional: without them the steps are the plain text.</summary>
        public static readonly IReadOnlyList<GameMember> BusGuide = Of(
            Fields("RoadIntersection", "withSurface", "splinesBranch"),
            Properties("RoadIntersection", "HasHighwayLayout", "IsRoundabout"),
            Methods("RoadIntersection", "GetBranch"),
            Methods("RoadIntersectionLayout", "CarLanes"),
            Fields("RoadEditor", "mode"),
            Fields("ToolManager", "_", "roadEditor", "transitStats", "transportParent", "openMainTool"),
            Methods("ToolManager", "SwitchTool"),
            Fields("TrafficNode", "connections"),
            Properties("TrafficNode", "Arrives"),
            Fields("TrafficManager", "allPaths"),
            Fields("TransitStopData", "stopIndex"),
            Fields("ToolTipTrigger", "locKey"));

        /// <summary>2.5.0: what the yearly paper reads. Optional: without them there is no edition, or the year has its number.</summary>
        public static readonly IReadOnlyList<GameMember> YearlyPaper = Of(
            Fields("StatsUI", "history"),
            Fields("CityStatsHistory", "totalRecordedMonths", "MAX_MONTHS"),
            Methods("CityStatsHistory", "GetValue"),
            Methods("CityTitle", "YearText"),
            Fields("DataUI", "_"),
            Methods("DataUI", "CityName"),
            Fields("EstateUtils", "serviceTypeData"));

        /// <summary>The members the game does not have with that kind, as text for the log. Empty: all are there.</summary>
        public static IReadOnlyList<string> Missing(IEnumerable<GameMember> members, Func<string, Type> typeOf)
        {
            var missing = new List<string>();
            foreach (GameMember m in members)
            {
                Type type = typeOf(m.Type);
                if (type == null)
                {
                    missing.Add(m.Type + "." + m.Name + " (no type " + m.Type + ")");
                }
                else if (!Has(type, m.Kind, m.Name))
                {
                    MemberInfo other = type.GetMember(m.Name, Any).FirstOrDefault();
                    missing.Add(m.Type + "." + m.Name + " (" + m.Kind + " expected, " + (other == null ? "not found" : other.MemberType + " found") + ")");
                }
            }
            return missing;
        }

        private static bool Has(Type type, MemberKind kind, string name)
        {
            switch (kind)
            {
                case MemberKind.Field: return type.GetField(name, Any) != null;
                case MemberKind.Property: return type.GetProperty(name, Any) != null;
                default: return type.GetMethods(Any).Any(m => m.Name == name);   // By name: GetMethod throws on overloads
            }
        }

        /// <summary>2.6.0: what "where to zone" reads. Optional: without them the row has no button and the cards stay as in 2.5.0. NOT VERIFIED IN THE GAME (B1).</summary>
        public static readonly IReadOnlyList<GameMember> ZoneMap = Of(
            Methods("World", "GetAreaDataBilinear", "GetEnvironmentBilinear"),
            Fields("Overlays", "_", "vegetationSweeps"),
            Fields("LotData", "bezierPoints"),
            Fields("RoadData", "halfSize", "tunnelSpan"),
            Methods("TerrainMaskMap", "UnderWater"),
            Fields("EstateData", "minLandValue", "minLandValueBracket", "maxLandValueBracket"),
            Fields("LotData", "areaSample"));   // B10: the land of a lot, read from its area sample (realtime.landValue lags and is 0 on 50 to 58 lots)

        /// <summary>2.6.0: what the park list reads. Optional: without them the Nature service stays as in 2.5.0. NOT VERIFIED IN THE GAME (B1).</summary>
        public static readonly IReadOnlyList<GameMember> ParkScores = Of(
            Fields("Parks", "_", "parks"),
            Methods("Parks", "InBorder"),
            Fields("Parks+Park", "cells", "have", "wanted", "treeShare", "paths", "potential", "score", "entrances", "entrancesWanted",
                "deadEnds", "visits", "visitsWanted", "middle"));

        private static IReadOnlyList<GameMember> Of(params IEnumerable<GameMember>[] parts) => parts.SelectMany(p => p).ToList();

        private static IEnumerable<GameMember> Fields(string type, params string[] names) => names.Select(n => new GameMember(type, MemberKind.Field, n));

        private static IEnumerable<GameMember> Properties(string type, params string[] names) => names.Select(n => new GameMember(type, MemberKind.Property, n));

        private static IEnumerable<GameMember> Methods(string type, params string[] names) => names.Select(n => new GameMember(type, MemberKind.Method, n));
    }
}
