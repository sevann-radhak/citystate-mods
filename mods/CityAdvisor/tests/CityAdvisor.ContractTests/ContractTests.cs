using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Robustness;
using Xunit;
using Xunit.Abstractions;

namespace CityAdvisor.ContractTests
{
    /// <summary>
    /// R-06/Q-01: everything City Advisor reads from the game by name, by position or by a copy of its enum is checked against
    /// the installed game (Assembly-CSharp.dll, loaded by path). The public members are also checked by the compiler of the mod, but
    /// only against the DLL it was built with; this test says what an updated game changed. The lists are what Game/*.cs reads.
    /// </summary>
    public class ContractTests
    {
        private readonly ITestOutputHelper output;

        public ContractTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        /// <summary>Runs a check when the game is there; otherwise the test is skipped, with the message.</summary>
        private void WithGame(Action<Assembly> check)
        {
            Assembly game = GameAssembly.Get();
            // B9: without the game the test is SKIPPED (shown as skipped in the run), not passed.
            Skip.If(game == null, GameAssembly.SkipMessage());
            check(game);
        }

        private static Type Need(string name)
        {
            Type type = GameAssembly.TypeOf(name);
            Assert.True(type != null, "The game has no type '" + name + "'");
            return type;
        }

        private static void NeedMembers(string typeName, params string[] members)
        {
            Type type = Need(typeName);
            string[] missing = members.Where(m => !GameAssembly.HasMember(type, m)).ToArray();
            Assert.True(missing.Length == 0, typeName + " has no: " + string.Join(", ", missing));
        }

        /// <summary>The same list and the same search as the check of the mod at a city load.</summary>
        private static void NeedAll(IReadOnlyList<GameMember> members)
        {
            IReadOnlyList<string> missing = GameMembers.Missing(members, GameAssembly.TypeOf);
            Assert.True(missing.Count == 0, "The game does not have: " + string.Join(", ", missing));
        }

        /// <summary>1.6.0 §4.9.10: the mistake of the first play-test. LotUnit.estate is a property; as a field it must fail, with its name.</summary>
        [SkippableFact]
        public void AMemberOfAnotherKindIsMissing()
        {
            WithGame(_ => Assert.Equal("LotUnit.estate (Field expected, Property found)",
                Assert.Single(GameMembers.Missing(new[] { new GameMember("LotUnit", MemberKind.Field, "estate") }, GameAssembly.TypeOf))));
        }

        // ---------- enums the mod copies or reads by name ----------

        [SkippableFact]
        public void LotStateMatchesTheModsLotStatus()
        {
            WithGame(_ =>
            {
                Type game = Need("LotState");
                Assert.Equal(Enum.GetNames(typeof(LotStatus)), Enum.GetNames(game));   // Same names, same order
                foreach (string name in Enum.GetNames(game))
                {
                    Assert.Equal(Convert.ToInt64(Enum.Parse(game, name)), Convert.ToInt64(Enum.Parse(typeof(LotStatus), name)));
                }
            });
        }

        [SkippableFact]
        public void AlertMatchesTheModsGameAlert()
        {
            WithGame(_ =>
            {
                Type game = Need("Alert");
                Assert.Equal(Enum.GetNames(typeof(GameAlert)), Enum.GetNames(game));
            });
        }

        [SkippableFact]
        public void TheAlertArraysOfTheInterfaceExist()
        {
            WithGame(_ =>
            {
                Type ui = Need("MainInterface");
                FieldInfo alerts = GameAssembly.FieldOf(ui, "alerts");
                Assert.True(alerts != null && !alerts.IsPublic, "MainInterface.alerts (private) is read by reflection");
                FieldInfo counts = GameAssembly.FieldOf(ui, "alertCounts");
                Assert.True(counts != null && counts.FieldType.IsArray, "MainInterface.alertCounts is an array");
                NeedMembers("MainInterface", "_", "wasteLoad");
            });
        }

        [SkippableTheory]
        [InlineData("ServiceType", "Elementary,HighSchool,University,Hospital,Police,Fire,Prison,Landfill,Recycling,Gas,Depot,Pump,Park")]
        [InlineData("EstateType", "EDU,HOS,POL,FIR,POW,WAT,WAS,TRA,LEI")]
        [InlineData("RCI", "R,S")]
        public void EnumMembersTheModUsesExist(string typeName, string members)
        {
            WithGame(_ =>
            {
                string[] names = Enum.GetNames(Need(typeName));
                string[] missing = members.Split(',').Where(m => !names.Contains(m)).ToArray();
                Assert.True(missing.Length == 0, typeName + " has no: " + string.Join(", ", missing));
            });
        }

        // ---------- fields and properties ----------

        [SkippableFact]
        public void TheLotTypesHaveTheFieldsTheReaderUses()
        {
            WithGame(_ =>
            {
                NeedMembers("LotUnit", "data", "realtime", "estate", "serviceType", "rci", "subscribersLotIndices", "roadlessPasses",
                    "lostRoadAccess", "floodChecks", "busesInUse", "noRoutePasses",
                    "GetServiceCapacity", "GetServiceExpectedCapacity", "GetServiceUtilization", "ConstructionPrice");
                NeedMembers("LotData", "center", "state", "residents", "service", "jobs", "workers", "floorsReal", "serviceSubTo", "households",
                    "budget", "booleans", "serviceFleet", "estate", "xSize", "zSize", "failedPathfinds", "education", "accessSplinePercent",
                    "accessAllRoadsIndex", "GetServiceCost", "privateSchoolMode");
                NeedMembers("LotManager", "lots", "_", "propAreaData", "GetServiceUsage");
                NeedMembers("LotManager", "ChoosesPrivateSchool");
                NeedMembers("LotUtils", "PrivateSchoolTax", "GetLandTax");
                NeedMembers("Economy", "PrivateSchoolGrows");
                NeedMembers("LotBuilding", "CountInhabitedBlocks");
            });
        }

        [SkippableFact]
        public void TheLotStateAndBudgetFieldsKeepTheirTypes()
        {
            WithGame(_ =>
            {
                Type data = Need("LotData");
                Assert.Equal(typeof(byte), GameAssembly.FieldOf(data, "budget")?.FieldType);   // 0 to 100; the reader copies it as a number
                Assert.Equal(Need("LotState"), GameAssembly.FieldOf(data, "state")?.FieldType);
                Assert.Equal(typeof(bool[]), GameAssembly.FieldOf(data, "booleans")?.FieldType);   // booleans[6] is "open" (LotData.GetServiceCost uses [1] and [6])
                Type unit = Need("LotUnit");
                Assert.Equal(typeof(bool), GameAssembly.FieldOf(unit, "lostRoadAccess")?.FieldType);
                Assert.Equal(typeof(int), GameAssembly.FieldOf(unit, "roadlessPasses")?.FieldType);
                Assert.Equal(typeof(int), GameAssembly.FieldOf(unit, "floodChecks")?.FieldType);
            });
        }

        [SkippableFact]
        public void TheBudgetAndEstateApisExist()
        {
            WithGame(_ =>
            {
                NeedMembers("Budget", "_", "GetGlobalFunding", "balance", "monthlyCashFlow", "WageIndex", "IsBankrupt", "CanAfford", "repayAmount", "investAmount", "withdrawAmount");
                NeedMembers("EstateUtils", "serviceTypeData", "NextFloors", "ServiceMaxFloors", "FloorsToStep", "Occupants", "ServiceCapacityPerWorker",
                    "ServiceWorkersPerBlock", "ServiceCostPerWorker", "ServiceCostLot", "GetEstateLocKey", "GetEstateColor");
                NeedMembers("PowerWaterWaste", "IsUtility", "PeoplePerUnit", "power_Capacity", "power_Consumption", "water_Capacity", "water_Consumption",
                    "waste_Capacity", "waste_Consumption", "trashPileCount");
                NeedMembers("World", "_", "estateManager", "population", "economy");
                NeedMembers("Economy", "unemployment");   // the shown unemployment (1.3.0, C5)
                NeedMembers("Estate", "demand", "maxDemand", "minDemand", "demandForecast", "population", "taxRate");   // demand of each class (1.3.0, C4)
                NeedMembers("EstateManager", "Get");
                NeedMembers("Census", "_", "ShowLotData");
                NeedMembers("Loc", "_", "OnLanguageChanged", "GetIndexForKey");
            });
        }

        /// <summary>P1, P2: what HomeWealthReader and ReadClasses read, and the game rules the mod copies.</summary>
        [SkippableFact]
        public void TheWealthAndClassMembersExist()
        {
            WithGame(_ =>
            {
                NeedMembers("LotRealtime", "productivity", "tax", "propertyRent", "homeValue", "healthcareCost", "commuteSeconds", "wealth",
                    "landValue", "landAffordable", "buildingAffordable", "buildingScore", "livability");
                NeedMembers("LotData", "health", "floorsReal", "households", "residents", "booleans", "Occupants", "center");
                NeedMembers("LotHousehold", "workLotIndex", "members", "GetWorkingMembers");
                NeedMembers("LotUnit", "RequireUndergroundParking", "floodChecks", "roadlessPasses", "lostRoadAccess", "noRoutePasses", "lowLandValuePasses");
                NeedAll(GameMembers.Wealth);
                NeedAll(GameMembers.Classes);
                NeedMembers("World", "cityWarmingUp", "godLoopPasses");
                NeedMembers("Economy", "potentialINF", "potentialLC", "potentialMC", "potentialUC", "toAbandon",
                    "DemandTooLowForThisLot", "CanConvertDown", "GetLotWealthPotential", "GetWealthClassShares");
                NeedMembers("Estate", "demand", "population");

                Type data = Need("LotData");
                Assert.Equal(typeof(byte), GameAssembly.FieldOf(data, "health")?.FieldType);
                Assert.Equal(typeof(byte), GameAssembly.FieldOf(data, "floorsReal")?.FieldType);
                Type realtime = Need("LotRealtime");
                foreach (string name in new[] { "wealth", "healthcareCost", "productivity", "tax" })
                {
                    Assert.Equal(typeof(float), GameAssembly.FieldOf(realtime, name)?.FieldType);
                }

                Type economy = Need("Economy");
                FieldInfo potential = GameAssembly.FieldOf(economy, "potentialMC");
                Assert.True(potential.IsStatic, "Economy.potentialMC is static");
                Assert.Equal(typeof(float), potential.FieldType);
                MethodInfo lotPotential = economy.GetMethods(GameAssembly.Any).Single(m => m.Name == "GetLotWealthPotential");
                Assert.Equal(new[] { data, typeof(float) }, lotPotential.GetParameters().Select(p => p.ParameterType));
            });
        }

        /// <summary>R-01 (1.3.0 audit): numbers the mod copies from the game, and writes in its texts, still have the same value.</summary>
        [SkippableFact]
        public void TheGameNumbersTheModCopiesAreTheSame()
        {
            WithGame(_ =>
            {
                const BindingFlags Statics = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                Type economy = Need("Economy");
                Assert.Equal(30f, (float)economy.GetField("ConstructionDemandMargin", Statics).GetRawConstantValue());   // help.city.demand: "plus 30"
                MethodInfo tooLow = economy.GetMethod("DemandTooLowForThisLot", BindingFlags.Public | BindingFlags.Instance);
                Assert.Equal(60f, (float)tooLow.GetParameters()[1].DefaultValue);   // DemandMath.RiskLimit = -60
                Type budget = Need("Budget");
                Assert.Equal(10000000.0, (double)budget.GetField("RESERVE_MAX", Statics).GetRawConstantValue());   // FinanceSnapshot.ReserveMax
                Assert.Equal(0.005f, (float)budget.GetField("DEBT_MONTHLY_RATE", Statics).GetRawConstantValue());  // FinanceMath.DebtMonthlyInterest
                Assert.Equal(2f, (float)budget.GetField("RESERVE_MAX_ANNUAL_RATE", Statics).GetRawConstantValue()); // "the fund earns up to 2%"
            });
        }

        // ---------- private fields read by reflection (strings in the mod) ----------

        [SkippableFact]
        public void ThePrivateFieldsReadByReflectionExist()
        {
            WithGame(_ =>
            {
                Type loc = Need("Loc");
                Assert.True(GameAssembly.FieldOf(loc, "modTexts") != null, "Loc.modTexts (the mod has a fallback: only a log line)");
                Type dataUi = Need("DataUI");
                Assert.True(GameAssembly.FieldOf(dataUi, "dataPanelOpened") != null, "DataUI.dataPanelOpened");
            });
        }

        [SkippableTheory]
        [InlineData("ambulanceWorkersPerVehicle")]
        [InlineData("policeWorkersPerVehicle")]
        [InlineData("garbageWorkersPerVehicle")]
        [InlineData("schoolBusWorkersPerVehicle")]
        public void TheWorkersPerVehicleFieldsExist(string name)
        {
            WithGame(_ =>
            {
                FieldInfo field = GameAssembly.FieldOf(Need("TrafficManager"), name);
                Assert.True(field != null, "TrafficManager." + name);
                Assert.True(field.FieldType == typeof(int) || field.FieldType == typeof(float), "TrafficManager." + name + " is an int or a float");
            });
        }

        [SkippableFact]
        public void TheBusLaneLinkAndTurnMembersExist()
        {
            WithGame(_ =>
            {
                // 1.6.0 (DESIGN-v1.6.0 §1.9.5): the lane links, the junction of a node, the turn rule and the pathfinder costs of the bus advice.
                NeedMembers("TrafficManager", "_", "TurnRank", "nodeRules", "allNodes", "allNodeCongestion", "junctionSeconds", "junctionLightSeconds", "laneChangeSeconds");
                NeedMembers("NodeRule", "junction", "heading", "commute", "crossingCost", "mergeOnly");
                NeedMembers("RoadIntersection", "laneEdits", "center", "splinesBranch");
                NeedMembers("RoadManager", "allIntersections", "allRoads");
                NeedMembers("SplineComputer", "transitStops");
                NeedMembers("TrafficNode", "Arrives", "exists", "commute", "position");
                NeedMembers("TrafficNetwork", "edgeStart", "edgeTarget", "edgeLength", "roadSpeedLimits");
            });
        }

        /// <summary>1.8.0: what BusTransitSource reads of a line. "costPerCommuter" left the game on 2026-12-24: both builds have "totalCost" and "users".</summary>
        [SkippableFact]
        public void TheBusLineNumbersExist()
        {
            WithGame(_ =>
            {
                NeedMembers("TransitLineData", "allPathIndex", "users", "assignedVehicles", "optimalVehicles", "stopCount", "pathLengthMeters",
                    "averageSpeed", "totalCost", "freeTickets", "Tickets");
                NeedMembers("TrafficManager", "transitBusLines", "transitBusLineData", "allPaths", "agentTypes", "busStopWalkingReach");
                Assert.Equal(typeof(float), GameAssembly.FieldOf(Need("TransitLineData"), "totalCost").FieldType);
                Assert.Equal(typeof(int), GameAssembly.FieldOf(Need("TransitLineData"), "users").FieldType);
            });
        }

        /// <summary>
        /// 1.8.0: every game member that the built mod names is in the installed game, with the same signature. Build the mod in Release
        /// first. The variable CITYADVISOR_DLL checks another file, for example the published one.
        /// </summary>
        [SkippableFact]
        public void EveryGameMemberOfTheBuiltModExists()
        {
            WithGame(_ =>
            {
                string dll = GameAssembly.ModDll;
                if (!File.Exists(dll))
                {
                    output.WriteLine("Skipped: no CityAdvisor.dll in '" + dll + "'. Build the mod in Release first.");
                    return;
                }

                (int count, IReadOnlyList<string> missing) = ModReferences.Check(dll, Path.Combine(GameAssembly.ManagedDir, "Assembly-CSharp.dll"));
                output.WriteLine(count + " game members checked in " + dll);
                Assert.True(count > 100, "Only " + count + " game members found in " + dll);
                Assert.True(missing.Count == 0, "The game does not have: " + string.Join("; ", missing));
            });
        }

        // ---------- design 2.2: the methods the patch watch reads (Game/PatchWatch.cs) ----------

        [SkippableFact]
        public void PatchWatchMethodsExistInTheGame()
        {
            WithGame(_ =>
            {
                NeedMembers("Economy", "GetWealthClassShares", "GetEstateWealthRange", "MoveDemandBetweenClasses", "SectorInvestment", "DemandTooLowForThisLot",
                    "CanConvertDown", "DevelopLot", "FloorsToBuild", "RequiredDemand", "GetLandValueBracketGap",
                    "GetLandValueSupportedFloors", "LandValueIsTooLow", "GetLotWealthPotential");
                NeedMembers("LotUtils", "GetIncomeData", "UpdateRealtimeStats", "UpdateResidentialProductivity", "GetServiceScore");
                NeedMembers("LotManager", "ManageServiceSubscriptions", "GetServiceUsage");
                NeedMembers("LotUnit", "GetServiceCapacity", "GetServiceExpectedCapacity");
                NeedMembers("LotData", "GetServiceCost");
                NeedMembers("MainInterface", "FindLotAlert");
                NeedMembers("Budget", "WageIndex", "GetGlobalFunding");
                NeedMembers("TransitTool", "BuildTransitPath");
                NeedMembers("TrafficNetwork", "UpdateCongestionData");
                NeedMembers("World", "GodLoop");
                NeedMembers("SGCodeMods", "Entries", "ModOf", "ModOfHarmony");
                NeedMembers("SGModAPI", "Keys");
                NeedMembers("SGModKey", "key", "mod");
                NeedMembers("SGCodeModEntry", "mod");
                NeedMembers("SGMod", "Title");
                NeedMembers("PowerWaterWaste", "IsUtility");
                NeedMembers("EstateUtils", "GetEstateLocKey");
                NeedMembers("SGCodeMod", "Mod", "Name");
            });
        }

        [SkippableFact]
        public void PatchWatchTrafficMethodsExistInTheGame()
        {
            WithGame(_ =>
            {
                // Each of these is looked up on TrafficManager, TrafficNetwork or RoadManager (Game/PatchWatch.cs).
                string[] methods = { "GetPathTravelTime", "CountBusRiders", "ConnectTrafficNodesAtIntersection" };
                string[] homes = { "TrafficManager", "TrafficNetwork", "RoadManager" };
                foreach (string method in methods)
                {
                    bool found = homes.Any(h => GameAssembly.TypeOf(h) != null && GameAssembly.HasMember(GameAssembly.TypeOf(h), method));
                    Assert.True(found, "No watched traffic type has the method '" + method + "'");
                }
            });
        }

        // ---------- design 4.1 and 4.5 (1.6.0 part 4A): why a lot is not built, and the self-check ----------

        [SkippableFact]
        public void LotCheckMembersExistInTheGame()
        {
            WithGame(_ =>
            {
                // The mod's own list and search (GameMembers): a property where the mod asks for a field fails here as in the game.
                NeedAll(GameMembers.LotCheck);
                NeedMembers("Economy", "CanLotUpgradeTo");   // Optional in the mod: without it, one self-check less
            });
        }

        /// <summary>1.7.0 C6: what the growth list of a business reads (the game's own functions).</summary>
        [SkippableFact]
        public void GrowthMembersExistInTheGame()
        {
            WithGame(_ => NeedAll(GameMembers.Growth));
        }

        /// <summary>1.7.0 B5.7: what the mod reads to find the buildings in the way of a wider street.</summary>
        [SkippableFact]
        public void WideningMembersExistInTheGame()
        {
            WithGame(_ => NeedAll(GameMembers.Widening));
        }

        /// <summary>2.2.1: what the map icons (wheel zoom) and the right click read.</summary>
        [SkippableFact]
        public void MapInputMembersExistInTheGame()
        {
            WithGame(_ => NeedAll(GameMembers.MapInput));
        }

        /// <summary>2.3.0: what the bus guide reads (lane editor, lane links, stop order). Optional in the mod, checked here.</summary>
        [SkippableFact]
        public void BusGuideMembersExistInTheGame()
        {
            WithGame(_ => NeedAll(GameMembers.BusGuide));
        }

        /// <summary>2.5.0: what the yearly paper reads (the game's monthly history and the name of the year). Optional in the mod, checked here.</summary>
        [SkippableFact]
        public void YearlyPaperMembersExistInTheGame()
        {
            WithGame(_ => NeedAll(GameMembers.YearlyPaper));
        }

        /// <summary>2.6.0 B1: what "where to zone" reads exists in the game (optional: without it, no button).</summary>
        [SkippableFact]
        public void ZoneMapMembersExistInTheGame()
        {
            WithGame(_ => NeedAll(GameMembers.ZoneMap));
        }

        /// <summary>2.6.0 B1: what the park list reads exists in the game (optional: without it, the Nature list stays as in 2.5.0).</summary>
        [SkippableFact]
        public void ParkScoreMembersExistInTheGame()
        {
            WithGame(_ => NeedAll(GameMembers.ParkScores));
        }

        /// <summary>Design 4.9 (P3): the numbers of the build rules that the list takes as they are.</summary>
        [SkippableFact]
        public void TheNumbersOfTheBuildRulesAreTheOnesOfTheList()
        {
            WithGame(_ =>
            {
                Type economy = Need("Economy");
                Assert.Equal(2, Convert.ToInt32(GameAssembly.FieldOf(economy, "LandValueBracketRoll").GetRawConstantValue()));   // The rolls go from -2 to 2
                Assert.Equal(30f, Convert.ToSingle(GameAssembly.FieldOf(economy, "ConstructionDemandMargin").GetRawConstantValue()));

                // CanLotUpgradeTo, GodLoop and DevelopLot leave these arguments out.
                Assert.Equal(10f, DefaultOf(economy, "LandValueIsTooLow", "grace"));
                Assert.Equal(1f, DefaultOf(Need("PowerWaterWaste"), "HasEnoughCapacity", "grace"));
            });
        }

        private static float DefaultOf(Type type, string method, string parameter)
        {
            ParameterInfo found = type.GetMethods(GameAssembly.Any).Single(m => m.Name == method).GetParameters().Single(p => p.Name == parameter);
            return Convert.ToSingle(found.RawDefaultValue);
        }

        // ---------- indices and positions ----------

        [SkippableFact]
        public void TheStatsSnapshotIsAFloatArray()
        {
            WithGame(_ =>
            {
                FieldInfo snapshot = GameAssembly.FieldOf(Need("StatsUI"), "currentSnapshot");
                Assert.True(snapshot != null, "StatsUI.currentSnapshot");
                Assert.Equal(typeof(float[]), snapshot.FieldType);   // The pulse reads it by position: 69 values or more (checked in the game, at the first scan)
            });
        }

        [SkippableFact]
        public void TheModApiEventsExist()
        {
            WithGame(_ =>
            {
                NeedMembers("SGModAPI", "TrafficUpdated", "LotBuilt", "LotRemoved", "RoadNetworkChanged", "PassCompleted", "MonthStarted",
                    "EscapeHandlers", "ActiveTool", "RegisterKey", "LoadSprite", "Notify", "AddToolButton");
                NeedMembers("SGCodeMod", "OnLoad", "OnSceneReady", "OnLoadData", "OnCityReady", "OnSave", "OnSceneUnloading", "OnSettingsUI");
                NeedMembers("SGModSettings", "Load", "Save");
            });
        }

        [SkippableFact]
        public void WhenTheGameIsMissingTheTestsSayWhy()
        {
            // Always passes: it only writes the state to the output.
            output.WriteLine(GameAssembly.Get() == null ? GameAssembly.SkipMessage() : "Game assembly loaded from " + GameAssembly.ManagedDir);
            Assert.NotNull(GameAssembly.ManagedDir);
        }
    }
}
