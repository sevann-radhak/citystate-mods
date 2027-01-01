using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Robustness;
using HarmonyLib;

namespace CityAdvisor.src.Game
{
    /// <summary>What PatchWatch found at a city load: the watched methods with patches from other mods, and the self-tests of the class shares and ranges and of the investment (null: not run).</summary>
    public sealed record PatchRead(IReadOnlyList<PatchHit> Hits, bool? WealthPass, bool? InvestmentPass);

    /// <summary>
    /// Design 2.2: which other mods patch the game methods whose numbers City Advisor copies or reads. Read-only: it reads the
    /// patch list of Harmony and the mod list of the game. It adds no patch and turns nothing off. Once per city load, on the
    /// main thread. A failure gives "no data" and never an error.
    /// </summary>
    public static class PatchWatch
    {
        private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        /// <summary>The game's shares of a wealth, at three fixed values (design 2.3: 30, 55 and 85).</summary>
        private static readonly float[] ShareWealths = { 30f, 55f, 85f };

        /// <summary>Part, its self-test, candidate types, method names (design 2.2). A candidate that declares the name is watched.</summary>
        private static readonly (string Part, PatchGuard Guard, Type[] Types, string[] Methods)[] Watch =
        {
            ("wealth", PatchGuard.Wealth, new[] { typeof(LotUtils) }, new[] { "GetIncomeData", "UpdateRealtimeStats", "UpdateResidentialProductivity", "GetServiceScore" }),
            ("wealth", PatchGuard.Wealth, new[] { typeof(Economy) }, new[] { "GetWealthClassShares", "GetEstateWealthRange" }),
            ("classes", PatchGuard.Investment, new[] { typeof(Economy) }, new[] { "SectorInvestment" }),
            ("classes", PatchGuard.None, new[] { typeof(Economy) }, new[] { "MoveDemandBetweenClasses", "DemandTooLowForThisLot", "CanConvertDown", "GetLotWealthPotential" }),
            ("services", PatchGuard.None, new[] { typeof(LotManager) }, new[] { "ManageServiceSubscriptions", "GetServiceUsage" }),
            ("services", PatchGuard.None, new[] { typeof(LotUnit) }, new[] { "GetServiceCapacity", "GetServiceExpectedCapacity" }),
            ("services", PatchGuard.None, new[] { typeof(LotData) }, new[] { "GetServiceCost" }),
            ("alerts", PatchGuard.None, new[] { typeof(MainInterface) }, new[] { "FindLotAlert" }),
            ("money", PatchGuard.None, new[] { typeof(Budget) }, new[] { "WageIndex", "GetGlobalFunding" }),
            ("buses", PatchGuard.None, new[] { typeof(TransitTool) }, new[] { "BuildTransitPath" }),
            ("buses", PatchGuard.None, new[] { typeof(TrafficManager), typeof(TrafficNetwork), typeof(RoadManager) }, new[] { "GetPathTravelTime", "CountBusRiders", "UpdateCongestionData", "ConnectTrafficNodesAtIntersection" }),
            // 1.6.0 §4.9.6: the mod uses these now (the lot list and its self-checks), so a patch of them is listed.
            ("build", PatchGuard.None, new[] { typeof(Economy) }, new[] { "DevelopLot", "FloorsToBuild", "RequiredDemand", "GetLandValueBracketGap", "GetLandValueSupportedFloors", "LandValueIsTooLow", "CanLotUpgradeTo", "LotValueFits" }),
            ("build", PatchGuard.None, new[] { typeof(World) }, new[] { "GodLoop" }),
        };

        /// <summary>
        /// Reads the watch list once per city load. <paramref name="log"/> gets one line per patched method, with its
        /// mods, and any method that is missing. The self-tests run even when the patch list cannot be read.
        /// </summary>
        public static PatchRead Read(Action<string> log)
        {
            var hits = new List<PatchHit>();
            try
            {
                foreach ((string part, PatchGuard guard, Type[] types, string[] names) in Watch)
                {
                    foreach (MethodBase method in Find(types, names, log))
                    {
                        PatchHit hit = HitOf(part, guard, method);
                        if (hit != null)
                        {
                            hits.Add(hit);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                log?.Invoke("patch watch not run: " + e.Message);
                hits.Clear();
            }

            bool? shares = SelfTest("class shares", SharesPass, log);
            bool? ranges = SelfTest("class ranges", RangesPass, log);
            bool? wealth = shares == false || ranges == false ? false : shares ?? ranges;
            bool? investment = SelfTest("sector investment", InvestmentPass, log);

            foreach (PatchHit hit in hits)
            {
                bool? pass = hit.Guard == PatchGuard.Wealth ? wealth : hit.Guard == PatchGuard.Investment ? investment : null;
                PartNotice notice = PatchReport.Decide(true, hit.Guard is PatchGuard.Wealth or PatchGuard.Investment, pass, hit.Mods.Count > 0);
                log?.Invoke("patch watch: " + hit.Part + ": " + hit.Method + ": " + notice
                    + (hit.Mods.Count > 0 ? " (" + string.Join(", ", hit.Mods) + ")" : string.Empty));
            }

            return new PatchRead(hits, wealth, investment);
        }

        /// <summary>Runs one self-test (P9). A failure to run is null, and logged; a test that does not pass is logged too.</summary>
        private static bool? SelfTest(string name, Func<bool?> test, Action<string> log)
        {
            try
            {
                bool? pass = test();
                if (pass == false)
                {
                    log?.Invoke("self-test failed: " + name + " (the game's values are not the base game's)");
                }
                return pass;
            }
            catch (Exception e)
            {
                log?.Invoke("self-test not run: " + name + ": " + e.Message);
                return null;
            }
        }

        /// <summary>Methods of the candidate types with the names, and their MoveNext when they are coroutines (DevelopLot, GodLoop).</summary>
        private static List<MethodBase> Find(Type[] types, string[] names, Action<string> log)
        {
            var found = new List<MethodBase>();
            foreach (string name in names)
            {
                bool any = false;
                foreach (Type type in types)
                {
                    foreach (MethodInfo method in type.GetMethods(Members).Where(m => m.Name == name))
                    {
                        any = true;
                        AddOnce(found, method);
                        if (typeof(IEnumerator).IsAssignableFrom(method.ReturnType))
                        {
                            AddOnce(found, MoveNextOf(method));
                        }
                    }
                }

                if (!any)
                {
                    log?.Invoke("patch watch: method not found: " + name);
                }
            }
            return found;
        }

        private static void AddOnce(List<MethodBase> list, MethodBase method)
        {
            if (method != null && !list.Contains(method))
            {
                list.Add(method);
            }
        }

        private static MethodBase MoveNextOf(MethodBase coroutine)
        {
            try
            {
                return AccessTools.EnumeratorMoveNext(coroutine);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The hit of one method, or null when it has no patch from another mod.</summary>
        private static PatchHit HitOf(string part, PatchGuard guard, MethodBase method)
        {
            Patches info;
            try
            {
                info = Harmony.GetPatchInfo(method);
            }
            catch (Exception)
            {
                return null;
            }

            if (info == null)
            {
                return null;
            }

            Assembly own = typeof(PatchWatch).Assembly;
            List<Patch> others = info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers)
                .Where(p => p != null && !IsOwn(p, own)
                    && !PatchReport.IsKnownSafe(p.PatchMethod?.DeclaringType?.Assembly?.GetName().Name, method.Name))
                .ToList();
            if (others.Count == 0)
            {
                return null;
            }

            IReadOnlyList<string> names = PatchReport.Names(others.Select(ModNameOf));
            return new PatchHit(part, method.DeclaringType?.Name + "." + method.Name, names, guard);
        }

        /// <summary>City Advisor's own patches: none exist, so this never removes anything in practice. It keeps the list honest.</summary>
        private static bool IsOwn(Patch patch, Assembly own)
        {
            return patch.PatchMethod != null && patch.PatchMethod.DeclaringType != null && patch.PatchMethod.DeclaringType.Assembly == own;
        }

        /// <summary>The mod name of a patch: by its assembly, else by its Harmony owner: the order of the game's own report (SGModConsole.AddPatches). Null when neither names a mod.</summary>
        private static string ModNameOf(Patch patch)
        {
            try
            {
                SGCodeModEntry entry = SGCodeMods.ModOf(patch.PatchMethod?.DeclaringType?.Assembly)
                    ?? (string.IsNullOrEmpty(patch.owner) ? null : SGCodeMods.ModOfHarmony(patch.owner));
                return entry?.mod?.Title;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>P9: the game's class shares at 30, 55 and 85 against the mod's copy (HomeWealth.Shares).</summary>
        private static bool? SharesPass()
        {
            var pairs = new List<(float Game, float Mod)>();
            foreach (float wealth in ShareWealths)
            {
                Economy.GetWealthClassShares(wealth, out float informal, out float low, out float middle, out float high);
                (float Informal, float Low, float Middle, float High) mine = HomeWealth.Shares(wealth, 0);
                pairs.Add((informal, mine.Informal));
                pairs.Add((low, mine.Low));
                pairs.Add((middle, mine.Middle));
                pairs.Add((high, mine.High));
            }
            return PatchReport.SharesMatch(pairs);
        }

        /// <summary>P9: the game's class ranges (LC 10 to 40, MC 40 to 70, UC 70 to 100) against the limits of the home card (HomeWealth.UpAt, DownBelow).</summary>
        private static bool? RangesPass()
        {
            Economy.GetEstateWealthRange(EstateType.LC, out _, out float lowMax);
            Economy.GetEstateWealthRange(EstateType.MC, out float middleMin, out float middleMax);
            Economy.GetEstateWealthRange(EstateType.UC, out float highMin, out _);
            return HomeWealth.RangesMatch(lowMax, middleMin, middleMax, highMin);
        }

        /// <summary>P9: the game's investment of the six business sectors at their tax against the mod's copy. Null when the taxes are not ready.</summary>
        private static bool? InvestmentPass()
        {
            EstateManager estates = World._ != null ? World._.estateManager : null;
            if (estates == null)
            {
                return null;
            }

            bool? result = null;
            foreach (EstateType sector in new[] { EstateType.BR, EstateType.BO, EstateType.BI, EstateType.AR, EstateType.AO, EstateType.AI })
            {
                Estate sectorEstate = estates.Get(sector);
                bool? same = CityAdvisor.src.Core.City.FinanceMath.InvestmentMatches(CityOverviewReader.InvestmentOf(sector), CityOverviewReader.RateWithLandOf(sectorEstate) ?? sectorEstate.taxRate);   // 2.7.0 G5
                if (same == false)
                {
                    return false;
                }
                result = same ?? result;
            }
            return result;
        }
    }
}
