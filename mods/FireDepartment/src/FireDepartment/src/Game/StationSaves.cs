using System;
using System.Reflection;
using FireDepartment.Core;

namespace FireDepartment.Game
{
    /// <summary>
    /// A save never contains a fire station. The game cannot open a city with a building that has no style family, and the
    /// fire family comes from this mod. So the stations are police stations in the file, with a style ID of this mod, and
    /// fire stations again after the load.
    /// </summary>
    internal static class StationSaves
    {
        private static readonly MethodInfo ShallowCopy = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Hides and restores a station that is in no city. An error means that the lots of this version of the game are
        /// different: then there are no stations, because a save could not hide them.
        /// </summary>
        internal static void Check()
        {
            var station = new LotData { service = StationIds.FireService, estate = StationIds.FireEstate, buildingSetID = StationIds.StyleId(0) };
            var saved = new[] { station };
            Hide(saved);
            if (saved[0] == station || StationIds.IsFireLot(saved[0].service, saved[0].estate)) throw new InvalidOperationException("the station is not hidden");
            if (!Restore(saved[0], false) || saved[0].service != station.service || saved[0].estate != station.estate || saved[0].buildingSetID != station.buildingSetID)
            {
                throw new InvalidOperationException("the station does not come back");
            }
        }

        /// <summary>Changes the stations in the list of a save. The list is new for each save, its items are the live lots.</summary>
        internal static void Hide(LotData[] lots)
        {
            if (StationContent.Official) return;
            for (int i = 0; i < lots.Length; i++)
            {
                LotData live = lots[i];
                if (live == null || !StationIds.IsFireLot(live.service, live.estate)) continue;
                try
                {
                    var copy = (LotData)ShallowCopy.Invoke(live, null);
                    Hide(copy);
                    lots[i] = copy;
                }
                catch (Exception ex)
                {
                    // A city that opens without the mod is more important than the station: it is a police station from now on.
                    ModLog.Error("Copy of a station for the save", ex);
                    Hide(live);
                }
            }
        }

        private static void Hide(LotData lot) => StationIds.Hide(ref lot.service, ref lot.estate, ref lot.buildingSetID);

        /// <summary>Changes the hidden stations of a save back, before the game builds the lots.</summary>
        internal static void Restore(LotData[] lots)
        {
            if (!StationContent.Ready) return;
            bool clearStyle = !StationContent.StylesAreOurs;
            int count = 0;
            foreach (LotData lot in lots)
            {
                if (lot != null && Restore(lot, clearStyle)) count++;
            }
            if (count > 0) ModLog.Info("Fire stations in this city: " + count);
        }

        private static bool Restore(LotData lot, bool clearStyle)
        {
            if (!StationIds.Restore(ref lot.service, ref lot.estate, ref lot.buildingSetID, clearStyle)) return false;
            lot.serviceFleet = Array.Empty<LotHousehold>(); // police cars, from a session without the mod
            return true;
        }
    }
}
