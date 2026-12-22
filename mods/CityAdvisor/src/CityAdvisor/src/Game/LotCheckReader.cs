using CityAdvisor.src.Core.Zoning;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace CityAdvisor.src.Game
{
    /// <summary>Reads the facts of the list of one lot (design 4.9). Main thread, only for the selected lot. Reads only.</summary>
    public static class LotCheckReader
    {
        private static readonly MethodInfo CanUpgrade = typeof(Economy).GetMethod("CanLotUpgradeTo",
            BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(LotUnit), typeof(EstateType) }, null);

        /// <summary>The list, or null: no list for this lot now (a work in progress, abandoned, a service, not accepted yet, or the game warming up).
        /// ruleAgrees: the comparison with the game's CanLotUpgradeTo; null when there was nothing to compare.</summary>
        public static LotCheckResult Read(LotUnit lu, out bool? ruleAgrees, bool growth = false)
        {
            ruleAgrees = null;
            World world = World._;
            if (lu == null || lu.data == null || world == null || world.economy == null || World.cityWarmingUp || lu.rci == RCI.S)
            {
                return null;
            }
            EstateType[] allowed = EstateUtils.GetAllowedEstates(lu.rci, lu.data.booleans);
            if (lu.data.state == LotState.Vacant)
            {
                List<ClassFacts> classes = new();
                foreach (EstateType estate in allowed)
                {
                    classes.Add(ClassOf(world, lu, estate, out _));
                }
                return LotCheck.ForEmptyLot(new EmptyLotFacts { Missing = MissingOf(lu), Classes = classes });
            }
            if (lu.data.state == LotState.Built && IsSector(lu.estate))
            {
                return growth ? ReadGrowth(world, lu, out ruleAgrees) : null;   // 1.7.0 C2: a business that might grow
            }
            if (lu.data.state != LotState.Built || (lu.estate != EstateType.LC && lu.estate != EstateType.MC))
            {
                return null;
            }

            float wealth = lu.realtime.wealth;
            bool potential = Economy.GetLotWealthPotential(lu.data, wealth) > 0;
            double needed = lu.estate == EstateType.LC ? 41 : 71;
            bool landLow = world.economy.LandValueIsTooLow(lu);   // The building of now, with the game's own margin
            EstateUtils.ZoningFloors(lu.data, lu.estate, out _, out int zoneMax);
            List<ClassFacts> higher = new();
            foreach (EstateType estate in allowed)
            {
                if (estate <= lu.estate)   // LC, MC, UC are 0, 1, 2
                {
                    continue;
                }
                ClassFacts c = ClassOf(world, lu, estate, out int residents);
                bool straight = lu.estate == EstateType.LC && estate == EstateType.UC;
                c.WealthOk = potential && (!straight || wealth >= 70f);
                c.WealthNeeded = straight ? 70 : needed;
                if (landLow)
                {
                    c.LandOk = false;
                    c.LandNeeded = Math.Max(c.LandNeeded, LandOfNow(world, lu));
                }
                c.HalfKept = residents >= lu.data.Occupants() * 0.5f;
                c.HalfLimit = c.HalfKept ? HalfLimit.None : HalfLimitOf(world, lu, estate);
                higher.Add(c);

                if (CanUpgrade != null && ruleAgrees != false)
                {
                    bool mod = c.WealthOk && !landLow && residents >= 0 && c.HalfKept;
                    ruleAgrees = mod == (bool)CanUpgrade.Invoke(world.economy, new object[] { lu, estate });
                }
            }
            return LotCheck.ForUpgrade(new UpgradeFacts
            {
                HasHigherClass = true,
                NextEstate = EstateUtils.GetEstateAbove(lu.estate).ToString(),
                Missing = MissingOf(lu),
                MonthsSinceWork = world.totalMonths - lu.data.builtMonth,
                WealthNow = wealth,
                WealthOk = potential,
                WealthNeeded = needed,
                ZoneTooLow = zoneMax < lu.data.floorsReal,
                Higher = higher,
            });
        }

        /// <summary>1.7.0 C2: the six business sectors. Their list is the growth list (BR, BO, BI, AR, AO, AI).</summary>
        public static bool IsSector(EstateType estate)
        {
            return estate == EstateType.BR || estate == EstateType.BO || estate == EstateType.BI
                || estate == EstateType.AR || estate == EstateType.AO || estate == EstateType.AI;
        }

        /// <summary>
        /// 1.7.0 C2: the facts of a built business that might grow, read from the game's own functions. Reads only.
        /// The target is the first floors of the game's series that reach 1.5 times the floors of now.
        /// </summary>
        private static LotCheckResult ReadGrowth(World world, LotUnit lu, out bool? ruleAgrees)
        {
            EstateType estate = lu.estate;
            EstateUtils.ZoningFloors(lu.data, estate, out int minimum, out int zoneMax);
            int floorsNow = lu.data.floorsReal;
            int target = LotCheck.TargetFloors(floorsNow, minimum, floors => EstateUtils.NextFloors(estate, floors));
            int maxAllowed = LotManager._.estateData[(uint)estate].maxFloorRealAllowed;
            bool maxHeight = target > maxAllowed;

            float land = lu.realtime.landValue;
            bool gameGrows = world.economy.GetLotDensityPotential(lu) > 0 && !world.economy.LandValueIsTooLow(lu);
            // The game asks the sector's minimum for the smallest building of the zone, and LandValueNeeded for a taller one.
            float landNeeded = target <= minimum ? LotManager._.estateData[(uint)estate].minLandValue : Economy.LandValueNeeded(estate, target);
            bool landOk = land >= landNeeded;

            // The game builds the tallest height whose occupants fit in the demand, and accepts it from 1.5 times the floors of now
            // (FloorsToBuild, DevelopLot). So the demand needed is the smallest one of the heights from the target up.
            Estate sector = world.estateManager.Get(estate);
            (int podium, int middle, int top) tiles = LotBuilding.BuildingTilesByLevel(lu);
            int highest = Math.Max(target, world.economy.GetLandValueSupportedFloors(lu.data, estate, land));
            int fewest = int.MaxValue;
            for (int floors = target; floors <= highest; floors = EstateUtils.NextFloors(estate, floors))
            {
                fewest = Math.Min(fewest, LotBuilding.CountInhabitedBlocks(lu, estate, floors, tiles) * EstateUtils.ResidentPerBlock((int)estate, floors));
            }
            int demandNeeded = Math.Max(1, fewest - 30 - lu.data.Occupants());

            ClassFacts fit = ClassOf(world, lu, estate, out _);
            var facts = new GrowthFacts
            {
                Estate = estate.ToString(),
                Missing = MissingOf(lu),
                MonthsSinceWork = world.totalMonths - lu.data.builtMonth,
                MaxHeight = maxHeight,
                ZoneMax = zoneMax,
                Target = target,
                LandNow = land,
                LandNeeded = landNeeded,
                LandOk = landOk,
                Demand = Mathf.RoundToInt(sector.demand),
                DemandNeeded = demandNeeded,
                DemandOk = sector.demand >= demandNeeded,
                ZoneCanRise = zoneMax < maxAllowed,
                FitPer100 = fit.FitPer100,
                FitSide = fit.FitSide,
            };
            LotCheckResult result = LotCheck.ForGrowth(facts);
            ruleAgrees = LotCheckGuard.GrowthRuleAgrees(result, gameGrows);
            return result;
        }

        /// <summary>1.6.0 §4.9.8: the land of the lot fits the class with a roll of 0, and reaches its minimum value.</summary>
        public static bool LandFits(LotUnit lu, EstateType estate)
        {
            float land = lu.realtime.landValue;
            return land >= LotManager._.estateData[(int)estate].minLandValue && World._.economy.GetLandValueBracketGap(lu, estate, land, 0) == 0;
        }

        /// <summary>1.6.0 §4.9.8: what keeps a vacant lot empty, for this class only (the zone may allow others).</summary>
        public static ZoneCause CauseOf(LotUnit lu, EstateType estate)
        {
            return ZoneAdvice.CauseOf(LotCheck.ForEmptyLot(new EmptyLotFacts { Missing = MissingOf(lu), Classes = new[] { ClassOf(World._, lu, estate, out _) } }));
        }

        /// <summary>The lot is in the queue the game made in its last pass.</summary>
        public static bool InQueue(LotUnit lu) => Economy.toDevelop != null && Economy.toDevelop.Exists(e => e.Item1 == lu);

        /// <summary>residents: those of the building the game would build; -1 when it would build none.</summary>
        private static ClassFacts ClassOf(World world, LotUnit lu, EstateType estate, out int residents)
        {
            Economy economy = world.economy;
            Estate data = world.estateManager.Get(estate);
            float land = lu.realtime.landValue, minimum = LotManager._.estateData[(int)estate].minLandValue;
            int required = economy.RequiredDemand(lu, estate);
            int floors = economy.FloorsToBuild(lu, estate, out int reserved);
            residents = floors >= 0 ? reserved : -1;
            bool landOk = land >= minimum;
            bool[] fits = new bool[5];
            for (int i = 0; i < 5; i++)
            {
                fits[i] = economy.GetLandValueBracketGap(lu, estate, land, i - 2) == 0;
            }
            return new ClassFacts
            {
                Estate = estate.ToString(),
                Demand = Mathf.RoundToInt(data.demand),   // As the game shows it (all.cs:14024)
                Required = required,
                DemandOk = data.demand >= 1f && (landOk ? floors >= 0 : data.demand >= required),
                TooLarge = required > data.maxDemand,
                LandNow = land,
                LandNeeded = minimum,
                LandOk = landOk,
                FitPer100 = LotCheck.FitPer100(fits),
                FitSide = Math.Sign(economy.GetLandValueBracketGap(lu, estate, land, 0)),
            };
        }

        private static LotMissing MissingOf(LotUnit lu)
        {
            LotMissing m = LotMissing.None;
            if (lu.lostRoadAccess) { m |= LotMissing.Road; }
            if (lu.floodChecks > 0) { m |= LotMissing.DryLand; }
            if (!PowerWaterWaste.HasEnoughCapacity())
            {
                if (PowerWaterWaste.power_Consumption > PowerWaterWaste.power_Capacity) { m |= LotMissing.Power; }
                if (PowerWaterWaste.water_Consumption > PowerWaterWaste.water_Capacity) { m |= LotMissing.Water; }
            }
            return m;
        }

        /// <summary>The lowest land value at which the building of now is not too tall. The game looks for it the same way (all.cs:13757).</summary>
        private static double LandOfNow(World world, LotUnit lu)
        {
            float value = lu.realtime.landValue;
            while (value < 512f && world.economy.GetLandValueSupportedFloors(lu.data, lu.estate, value + 10f) < lu.data.floorsReal)
            {
                value++;
            }
            return value;
        }

        private static HalfLimit HalfLimitOf(World world, LotUnit lu, EstateType estate)
        {
            int floors = world.economy.FloorsToBuild(lu, estate, out _);
            int land = world.economy.GetLandValueSupportedFloors(lu.data, estate, lu.realtime.landValue);
            EstateUtils.ZoningFloors(lu.data, estate, out _, out int zone);
            return floors < land ? HalfLimit.Demand : land >= zone ? HalfLimit.Zone : HalfLimit.Land;
        }
    }
}
