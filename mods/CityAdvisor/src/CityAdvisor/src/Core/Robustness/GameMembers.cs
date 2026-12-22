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

        private static IReadOnlyList<GameMember> Of(params IEnumerable<GameMember>[] parts) => parts.SelectMany(p => p).ToList();

        private static IEnumerable<GameMember> Fields(string type, params string[] names) => names.Select(n => new GameMember(type, MemberKind.Field, n));

        private static IEnumerable<GameMember> Properties(string type, params string[] names) => names.Select(n => new GameMember(type, MemberKind.Property, n));

        private static IEnumerable<GameMember> Methods(string type, params string[] names) => names.Select(n => new GameMember(type, MemberKind.Method, n));
    }
}
