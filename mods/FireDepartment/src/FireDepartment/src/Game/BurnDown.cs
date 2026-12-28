using System;
using System.Collections;

namespace FireDepartment.Game
{
    /// <summary>
    /// Removes a burned building and leaves its lot free. These are the steps of the game for a building that the player
    /// redesigns and approves without a new building.
    /// </summary>
    internal static class BurnDown
    {
        /// <summary>The lot that the mod changes now. The game reports it as removed, like a lot that the player demolishes.</summary>
        internal static LotUnit Current { get; private set; }

        /// <summary>Runs in several frames. The result is false when the building changed before the first step.</summary>
        internal static IEnumerator Run(LotUnit lot, int builtMonth, Action<bool> done)
        {
            // The game packs all lots in one frame for a save, and builds them again in a load.
            while (DataManager._.operationActive) yield return null;
            if (!City.IsSameBuilding(lot, builtMonth))
            {
                done(false);
                yield break;
            }

            if (City.IsPublicService(lot))
            {
                done(false); // a public building is damaged, never removed
                yield break;
            }

            if (City.IsKept(lot))
            {
                done(false); // a protected landmark is damaged, never removed (it may have become one while it burned)
                yield break;
            }

            ModLog.Try("Collapse", () => VPIGBuildingManager.DemolishLot(lot)); // when the camera sees it
            IEnumerator steps = LotManager._.DestroyLot(lot, keepForRedesign: true);
            while (Step(lot, steps)) yield return steps.Current;

            // Same frame as the last step: a lot in the state of that step (Provisional) is not in a save. The state is a step
            // of its own, so an error in the rest does not lose the lot.
            bool free = ModLog.Try("Free lot", () => lot.data.state = LotState.Vacant);
            ModLog.Try("Clean lot", () => Clean(lot));
            done(free);
        }

        private static bool Step(LotUnit lot, IEnumerator steps)
        {
            bool more = false;
            Current = lot;
            ModLog.Try("Burned building", () => more = steps.MoveNext());
            Current = null;
            return more;
        }

        private static void Clean(LotUnit lot)
        {
            lot.data.ResetOccupantsLotData();
            lot.ClearLandUseDecals();
            lot.lineRenderer.enabled = false;
            TerrainMaskMap._.WriteLotState(lot);
            LotManager.building.BuildLotFence(lot, definitive: false);
        }
    }
}
