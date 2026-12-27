using System;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>
    /// After a load, each ready fire station must have a model in the renderer of the game. A station without one gets one
    /// new registration there, which changes nothing in the city or in its save, and one line in the log in each case.
    /// </summary>
    internal static class StationCheck
    {
        internal static void Run()
        {
            if (!StationContent.Ready || LotManager._ == null) return;
            for (int i = 0; i < City.LotCount; i++)
            {
                LotUnit lot = City.Lot(i);
                if (lot?.data == null || !StationIds.IsFireLot(lot.data.service, lot.data.estate)) continue;
                if (lot.data.state != LotState.Built || lot.draft != null || HasModel(lot)) continue;

                string error = null;
                try
                {
                    VPIGBuildingManager.RegisterLot(lot);
                }
                catch (Exception ex)
                {
                    error = ex.GetType().Name + ": " + ex.Message;
                }
                bool repaired = error == null && HasModel(lot);
                string line = StationCheckLine.Of(i, lot.data.buildingSetID, lot.data.floorsReal, repaired, error);
                if (repaired) ModLog.Info(line);
                else ModLog.Warning(line);
            }
        }

        private static bool HasModel(LotUnit lot) =>
            VPIGBuildingManager.TryGetBuildingBounds(lot, out Bounds bounds) && bounds.size.sqrMagnitude > 0f;
    }
}
