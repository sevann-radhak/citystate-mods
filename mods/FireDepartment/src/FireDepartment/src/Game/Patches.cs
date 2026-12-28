using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using FireDepartment.UI;
using HarmonyLib;
using Unity.Collections;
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

        /// <summary>True when the game takes our style, our garages and our gaps in the fence. Without one of them our own building is off.</summary>
        internal static bool OwnBuildingReady { get; private set; }

        /// <summary>True when the game's police and fire numbers are the ones this mod expects. Otherwise no lot is changed.</summary>
        internal static bool NumbersRight { get; private set; }

        internal static void Apply(Harmony harmony)
        {
            NumbersRight = ModLog.Try("Numbers of the fire service", StationSaves.CheckNumbers);
            bool hidden = Add(harmony, typeof(DataConverter), nameof(DataConverter.PackLots), postfix: nameof(AfterPackLots));
            bool restored = Add(harmony, typeof(DataManager), nameof(DataManager.RebuildLots), new[] { typeof(LotData[]) }, prefix: nameof(BeforeRebuildLots));
            SavesProtected = NumbersRight && hidden && restored && ModLog.Try("Check of the save protection", StationSaves.Check);
            Add(harmony, typeof(SGModManager), "BuildVanillaIDs", new[] { typeof(SGModScene) }, prefix: nameof(BeforeBuildVanillaIDs));
            Add(harmony, typeof(VPIGCatalog), nameof(VPIGCatalog.Build), new[] { typeof(Assets) }, prefix: nameof(BeforeCatalogBuild));
            Add(harmony, typeof(MainInterface), "ServiceIcon", new[] { typeof(EstateType) }, postfix: nameof(AfterServiceIcon));
            MapReady = Add(harmony, typeof(Overlays), nameof(Overlays.GetBuildingBar),
                new[] { typeof(LotUnit), typeof(Indicator), typeof(float).MakeByRefType(), typeof(int).MakeByRefType() }, prefix: nameof(BeforeGetBuildingBar));
            Add(harmony, typeof(LotUtils), nameof(LotUtils.UpdateRealtimeStats), new[] { typeof(LotUnit), typeof(Color) }, prefix: nameof(BeforeUpdateRealtimeStats));
            Add(harmony, typeof(TrafficManager), nameof(TrafficManager.IsLaneClear),
                new[] { typeof(Vector2Int), typeof(Vector2Int), typeof(float), typeof(float), typeof(float), typeof(int), typeof(bool).MakeByRefType() }, postfix: nameof(AfterIsLaneClear));
            // The wheel and the right drag of the camera work with the pointer on a fire icon. Its click stays a click on the icon.
            Add(harmony, typeof(Metropolis_Camera), "HandleScrollWheelZoom", prefix: nameof(BeforeWheelZoom), postfix: nameof(AfterCameraInput));
            Add(harmony, typeof(Metropolis_Camera), "HandlePan", prefix: nameof(BeforePan), postfix: nameof(AfterCameraInput));
            Add(harmony, typeof(Economy), nameof(Economy.DevelopLot), prefix: nameof(BeforeDevelopLot));
            Add(harmony, typeof(VPIGBuildingRecordBuilder), nameof(VPIGBuildingRecordBuilder.ResolveColor), new[] { typeof(LotUnit) }, postfix: nameof(AfterResolveColor));
            Add(harmony, typeof(VPIGBuildingRecordBuilder), nameof(VPIGBuildingRecordBuilder.ResolveWeathering), new[] { typeof(LotUnit) }, postfix: nameof(AfterResolveWeathering));

            bool style = Add(harmony, typeof(LotBuilding), nameof(LotBuilding.PickStyles), new[] { typeof(LotUnit), typeof(Vector2Int) }, postfix: nameof(AfterPickStyles));
            bool garages = Add(harmony, typeof(LotBuilding), nameof(LotBuilding.GetSubSet), new[] { typeof(LotUnit), typeof(int), typeof(BlockData) }, postfix: nameof(AfterGetSubSet));
            bool fence = Add(harmony, typeof(LotBuilding), nameof(LotBuilding.BuildParkingFence), new[] { typeof(LotUnit) },
                prefix: nameof(BeforeBuildParkingFence), postfix: nameof(AfterBuildParkingFence));
            bool carPark = Add(harmony, typeof(LotParking), nameof(LotParking.ReadParkingTiles), new[] { typeof(LotUnit), typeof(NativeArray<byte>), typeof(int) },
                postfix: nameof(AfterReadParkingTiles));
            bool parking = Add(harmony, typeof(LotParking), nameof(LotParking.DesignSurfaceParking), new[] { typeof(LotUnit) },
                postfix: nameof(AfterDesignSurfaceParking));
            bool props = Add(harmony, typeof(VPIGPropManager), nameof(VPIGPropManager.Register), new[] { typeof(object), typeof(GameObject), typeof(Matrix4x4), typeof(int) },
                prefix: nameof(BeforeRegisterProp));
            OwnBuildingReady = style && garages && fence && carPark && parking && props;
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

        // ---------- our own station building: style, garages and the fence before them ----------

        private static void AfterPickStyles(LotUnit __0)
        {
            ModLog.Try("Style of a new station", () => StationContent.PickStyle(__0.data));
        }

        // The game asks this for each block of each building: only the ground floor of our own building goes on.
        private static void AfterGetSubSet(LotUnit __0, int __1, BlockData __2, ref byte __result)
        {
            if (__1 != 0 || !StationFront.IsBrick(__0)) return;
            try
            {
                __result = StationFront.RowOf(__0, __2, __result);
            }
            catch (Exception ex)
            {
                ModLog.Error("Garages of a station", ex);
            }
        }

        private static void BeforeBuildParkingFence(LotUnit __0, out int __state) => __state = __0.propAtlas.Count;

        private static void AfterBuildParkingFence(LotUnit __0, int __state)
        {
            if (StationFront.IsBrick(__0)) ModLog.Try("Fence before the garages", () => StationFront.OpenFence(__0, __state));
        }

        // The way of the trucks before the garages: the car park is planned around it, then the tiles are walk.
        private static void AfterReadParkingTiles(LotUnit __0, NativeArray<byte> __1, int __2)
        {
            ModLog.Try("Way before the garages (car park)", () => StationFront.KeepWayFreeOfCarPark(__0, __1, __2));
        }

        private static void AfterDesignSurfaceParking(LotParking __instance, LotUnit __0)
        {
            ModLog.Try("Way before the garages (walk)", () => StationFront.KeepWayFreeOfParking(__instance, __0));
        }

        // Lamps, planters and cabinets of the lot are not placed where a garage needs the way, and no lamp of the street before it.
        // Only the drawing changes: the game places the props again from the lot and the road. Other owners pass.
        private static bool BeforeRegisterProp(object __0, Matrix4x4 __2)
        {
            if (!(__0 is LotUnit) && !(__0 is SplineComputer)) return true;
            try
            {
                Vector3 at = __2.MultiplyPoint3x4(Vector3.zero);
                return __0 is LotUnit lot ? !StationFront.BlocksAnyGarage(lot, at) : !StationFront.HidesRoadLamp((SplineComputer)__0, at);
            }
            catch (Exception ex)
            {
                ModLog.Error("Props before the garages", ex);
                return true;
            }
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

        // ---------- camera: a fire icon does not stop the wheel and the right drag ----------

        // The camera does neither while the pointer is on the screen parts, and a fire icon is one of them.
        // Only these two camera methods see the pointer as on the city: the clicks of the game do not change.
        private static void BeforeWheelZoom(out bool __state)
        {
            __state = false;
            try
            {
                if (Raycaster.overUI && Input.mouseScrollDelta.y != 0f) __state = LetThrough();
            }
            catch (Exception ex)
            {
                ModLog.Error("Zoom on a fire icon", ex);
            }
        }

        private static void BeforePan(out bool __state)
        {
            __state = false;
            try
            {
                if (Raycaster.overUI && SGInput._.GetAction(PlayerInputAction.SecondaryAction)) __state = LetThrough();
            }
            catch (Exception ex)
            {
                ModLog.Error("Camera drag on a fire icon", ex);
            }
        }

        private static bool LetThrough()
        {
            if (!FireIcons.UnderPointer()) return false;
            Raycaster.overUI = false;
            return true;
        }

        private static void AfterCameraInput(bool __state)
        {
            if (__state) Raycaster.overUI = true;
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
