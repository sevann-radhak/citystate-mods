using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Robustness;
using CityAdvisor.src.Game.Fleet;
using System;
using System.Linq;
using System.Reflection;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// The checks of the game version (R-01), once per city load: the things the mod reads by name or by position must
    /// still be there. Every test has its own try/catch; a test that throws counts as failed. Nothing is logged when
    /// all pass. The self-checks that need the game's own numbers (wasted money, school quality) run at the scans.
    /// </summary>
    public static class GameContract
    {
        private const BindingFlags AnyField = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        /// <summary>The state of Alerts, Fleet, Menus, Wealth and Classes. The other parts start on; the scans can turn them off.</summary>
        public static ContractState Check(Action<string> log)
        {
            bool alerts = Run("game alerts", log, AlertsMatch);
            bool fleet = Run("service vehicle fields", log, FleetStaffReader.AllFieldsPresent);
            bool menus = Run("data menu field", log, () => typeof(DataUI).GetField("dataPanelOpened", AnyField) != null);

            // Loc.modTexts has a fallback (the files of the mod): only a log line.
            _ = Run("Loc.modTexts", log, () => typeof(Loc).GetField("modTexts", AnyField) != null);

            bool wealth = Run("wealth fields", log, WealthMembersExist);
            bool classes = Run("class demand fields", log, ClassMembersExist);
            bool lotCheck = Run("lot check members", log, LotCheckMembersExist);

            return new ContractState { Alerts = alerts, Fleet = fleet, Menus = menus, Wealth = wealth, Classes = classes, LotCheck = lotCheck };
        }

        /// <summary>What the lot list reads (design 4.1, 4.9). CanLotUpgradeTo is private and optional: LotCheckReader calls it by reflection.</summary>
        private static bool LotCheckMembersExist()
        {
            return HasMethods(typeof(Economy), "DevelopLot", "FloorsToBuild", "RequiredDemand", "GetLandValueBracketGap", "GetLandValueSupportedFloors",
                    "LandValueIsTooLow", "GetLotWealthPotential")
                && HasFields(typeof(Economy), "toDevelop", "ConstructionDemandMargin", "LandValueBracketRoll")
                && HasMethods(typeof(EstateUtils), "GetAllowedEstates", "GetEstateAbove", "ZoningFloors")
                && HasMethods(typeof(PowerWaterWaste), "HasEnoughCapacity")
                && HasFields(typeof(PowerWaterWaste), "power_Consumption", "power_Capacity", "water_Consumption", "water_Capacity")
                && HasFields(typeof(World), "totalMonths")
                && typeof(World).GetProperty("cityWarmingUp", AnyField) != null
                && HasFields(typeof(Estate), "demand", "maxDemand")
                && HasFields(typeof(LotManager), "estateData")
                && HasFields(typeof(LotUnit), "lostRoadAccess", "floodChecks", "estate")
                && HasFields(typeof(LotData), "builtMonth", "zoningMaxFloors", "floorsReal", "state", "booleans")
                && HasMethods(typeof(LotData), "Occupants")
                && HasFields(typeof(EstateData), "minLandValue");
        }

        /// <summary>What HomeWealthReader reads (P1).</summary>
        private static bool WealthMembersExist()
        {
            return HasFields(typeof(LotRealtime), "productivity", "tax", "propertyRent", "homeValue", "healthcareCost", "commuteSeconds", "wealth",
                    "landValue", "landAffordable", "buildingAffordable", "buildingScore", "livability")
                && HasFields(typeof(LotData), "health", "floorsReal", "households", "residents", "booleans")
                && typeof(LotData).GetField("health", AnyField).FieldType == typeof(byte)
                && HasMethods(typeof(LotData), "Occupants")
                && HasFields(typeof(LotHousehold), "workLotIndex", "members", "householdType", "transitUse")
                && HasMethods(typeof(LotHousehold), "GetWorkingMembers")
                && HasMethods(typeof(LotUnit), "RequireUndergroundParking")
                && HasFields(typeof(LotUnit), "floodChecks", "roadlessPasses", "lostRoadAccess", "noRoutePasses", "lowLandValuePasses")
                && HasFields(typeof(LotData), "center");
        }

        /// <summary>What the class outlook reads, and the rules of the game it copies (P2).</summary>
        private static bool ClassMembersExist()
        {
            return HasFields(typeof(Economy), "potentialINF", "potentialLC", "potentialMC", "potentialUC", "toAbandon")
                && HasMethods(typeof(Economy), "DemandTooLowForThisLot", "CanConvertDown", "GetLotWealthPotential", "GetWealthClassShares")
                && HasFields(typeof(Estate), "demand", "population")
                && typeof(World).GetProperty("cityWarmingUp", AnyField) != null;
        }

        private static bool HasFields(Type type, params string[] names)
        {
            return names.All(n => type.GetField(n, AnyField) != null);
        }

        private static bool HasMethods(Type type, params string[] names)
        {
            return names.All(n => type.GetMethods(AnyField).Any(m => m.Name == n));   // By name: GetMethod throws on overloads
        }

        /// <summary>The pulse reads the snapshot of the stats by position (69 values or more). Tested at the first scan that has it.</summary>
        public static bool? PulseMatches()
        {
            try
            {
                float[] snapshot = StatsUI._?.currentSnapshot;
                return snapshot == null ? null : snapshot.Length >= 69;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool AlertsMatch()
        {
            string[] game = Enum.GetNames(typeof(Alert));
            string[] mod = Enum.GetNames(typeof(GameAlert));
            if (!ContractCheck.SameNames(game, mod))
            {
                return false;
            }

            MainInterface ui = MainInterface._;
            return ui != null && ui.alertCounts != null && ui.alertCounts.Length == game.Length
                && typeof(MainInterface).GetField("alerts", BindingFlags.NonPublic | BindingFlags.Instance) != null;
        }

        private static bool Run(string name, Action<string> log, Func<bool> test)
        {
            bool ok;
            try
            {
                ok = test();
            }
            catch (Exception)
            {
                ok = false;
            }

            if (!ok)
            {
                log?.Invoke("Game check failed: " + name);
            }
            return ok;
        }
    }
}
