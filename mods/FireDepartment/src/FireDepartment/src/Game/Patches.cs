using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using FireDepartment.UI;
using HarmonyLib;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>
    /// All changes in the code of the game. Each patch is applied alone and only when the member has the expected
    /// parameters: a game update that changes one of them turns off one feature and not the mod.
    /// </summary>
    internal static class Patches
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        /// <summary>True when each save and each load pass through <see cref="StationSaves"/>. Without it there are no fire stations.</summary>
        internal static bool SavesProtected { get; private set; }

        // Weathering of a building with full damage. The dirtiest building of the game has about 1.
        internal static float DamageWeathering = 2.5f;

        /// <summary>True when the game takes our own value for the fire safety map. Without it there is no map.</summary>
        internal static bool MapReady { get; private set; }

        internal static void Apply(Harmony harmony)
        {
            bool hidden = Add(harmony, typeof(DataConverter), nameof(DataConverter.PackLots), postfix: nameof(AfterPackLots));
            bool restored = Add(harmony, typeof(DataManager), nameof(DataManager.RebuildLots), new[] { typeof(LotData[]) }, prefix: nameof(BeforeRebuildLots));
            SavesProtected = hidden && restored && ModLog.Try("Check of the save protection", StationSaves.Check);
            Add(harmony, typeof(SGModManager), "BuildVanillaIDs", new[] { typeof(SGModScene) }, prefix: nameof(BeforeBuildVanillaIDs));
            Add(harmony, typeof(VPIGCatalog), nameof(VPIGCatalog.Build), new[] { typeof(Assets) }, prefix: nameof(BeforeCatalogBuild));
            Add(harmony, typeof(MainInterface), "ServiceIcon", new[] { typeof(EstateType) }, postfix: nameof(AfterServiceIcon));
            MapReady = Add(harmony, typeof(Overlays), nameof(Overlays.GetBuildingBar),
                new[] { typeof(LotUnit), typeof(Indicator), typeof(float).MakeByRefType(), typeof(int).MakeByRefType() }, prefix: nameof(BeforeGetBuildingBar));
            Add(harmony, typeof(LotUtils), nameof(LotUtils.UpdateRealtimeStats), new[] { typeof(LotUnit), typeof(Color) }, prefix: nameof(BeforeUpdateRealtimeStats));
            Add(harmony, typeof(TrafficManager), nameof(TrafficManager.IsLaneClear),
                new[] { typeof(Vector2Int), typeof(Vector2Int), typeof(float), typeof(float), typeof(float), typeof(int), typeof(bool).MakeByRefType() }, postfix: nameof(AfterIsLaneClear));
            Add(harmony, typeof(Economy), nameof(Economy.DevelopLot), prefix: nameof(BeforeDevelopLot));
            Add(harmony, typeof(VPIGBuildingRecordBuilder), nameof(VPIGBuildingRecordBuilder.ResolveColor), new[] { typeof(LotUnit) }, postfix: nameof(AfterResolveColor));
            Add(harmony, typeof(VPIGBuildingRecordBuilder), nameof(VPIGBuildingRecordBuilder.ResolveWeathering), new[] { typeof(LotUnit) }, postfix: nameof(AfterResolveWeathering));
        }

        private static bool Add(Harmony harmony, Type type, string name, Type[] parameters = null, string prefix = null, string postfix = null)
        {
            string member = type.Name + "." + name;
            return ModLog.Try("Patch of " + member, () =>
            {
                MethodInfo target = type.GetMethods(Declared).FirstOrDefault(m => m.Name == name
                        && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(parameters ?? Type.EmptyTypes))
                    ?? throw new MissingMethodException("this version of the game has no " + member + " with the expected parameters");
                harmony.Patch(target, Own(prefix), Own(postfix));
            });
        }

        private static HarmonyMethod Own(string name) => name == null ? null : new HarmonyMethod(typeof(Patches), name);

        // ---------- saves: a city never needs the mod ----------

        private static void AfterPackLots(AllLotsData __result)
        {
            ModLog.Try("Save protection", () => StationSaves.Hide(__result.lotData));
        }

        private static void BeforeRebuildLots(LotData[] __0)
        {
            ModLog.Try("Stations of the save", () => StationSaves.Restore(__0));
        }

        // ---------- building style of the station: before the game reads the styles ----------

        private static void BeforeBuildVanillaIDs(SGModScene __0)
        {
            ModLog.Try("Station style", () => StationContent.AddFamily(__0.assets));
        }

        private static void BeforeCatalogBuild(Assets __0)
        {
            ModLog.Try("Station style", () => StationContent.AddFamily(__0));
        }

        // ---------- icon of the station on the map ----------

        private static void AfterServiceIcon(EstateType __0, ref Sprite __result)
        {
            if (__0 == EstateType.FIR && __result == null) __result = StationContent.Icon;
        }

        // ---------- fire safety map: the bars of the game for our own indicator value ----------

        private static bool BeforeGetBuildingBar(LotUnit __0, Indicator __1, ref float __2, ref int __3, ref bool __result)
        {
            if (__1 != SafetyMap.MapIndicator) return true; // every other map: the game's own code
            try
            {
                __result = SafetyMap.TryGetBar(__0, out __2, out __3);
            }
            catch (Exception ex)
            {
                ModLog.Error("Fire safety map", ex);
                __result = false;
            }
            return false;
        }

        // ---------- burned lots and burning buildings: no new building ----------

        private static void BeforeDevelopLot()
        {
            ModLog.Try("Burned lots", () => FireRunner.Current?.KeepFree(Economy.toDevelop));
        }

        // ---------- land value after a fire ----------

        // Red of the sample is the land value, 1 = 100 points. The game computes rents from it, so the change is before that.
        // A car that comes out of a lot waits for a fire truck, as for each other car.
        private static void AfterIsLaneClear(Vector2Int __1, float __2, float __3, ref bool __result)
        {
            if (!__result || Traffic.Current == null) return;
            try
            {
                if (Traffic.Current.IsTaken(__1, __2, __3)) __result = false;
            }
            catch (Exception ex)
            {
                ModLog.Error("Cars that leave a lot", ex);
            }
        }

        private static void BeforeUpdateRealtimeStats(LotUnit __0, ref Color __1)
        {
            FireRunner fires = FireRunner.Current;
            if (fires == null) return;
            try
            {
                float points = fires.ValueLossOf(__0);
                if (points > 0f) __1.r = Mathf.Max(0f, __1.r - points / 100f);
            }
            catch (Exception ex)
            {
                ModLog.Error("Land value", ex);
            }
        }

        // ---------- dark walls of a burning building ----------

        private static void AfterResolveColor(LotUnit __0, ref VPIGColorGPU __result)
        {
            float light = 1f - (FireRunner.Current == null ? 0f : FireRunner.Current.SootOf(__0));
            if (light >= 1f) return;
            try
            {
                Darken(ref __result, light);
            }
            catch (Exception ex)
            {
                ModLog.Error("Dark walls", ex);
            }
        }

        // The dirt, the soot marks and the cracks of the game for old buildings: a damaged building has them too.
        private static void AfterResolveWeathering(LotUnit __0, ref float __result)
        {
            if (FireRunner.Current != null) __result += DamageWeathering * FireRunner.Current.DamageOf(__0);
        }

        // A method of its own: the error of a missing game field is then an error in the call, which the caller catches.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Darken(ref VPIGColorGPU color, float light)
        {
            color.wall = Darker(color.wall, light);
            color.accent = Darker(color.accent, light);
            color.roof = Darker(color.roof, light);
        }

        private static Vector4 Darker(Vector4 color, float light) => new Vector4(color.x * light, color.y * light, color.z * light, color.w);
    }
}
