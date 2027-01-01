using System;
using System.Collections.Generic;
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
            Hide(saved, log: false);
            if (saved[0] == station || StationIds.IsFireLot(saved[0].service, saved[0].estate)) throw new InvalidOperationException("the station is not hidden");
            if (!Restore(saved[0], false) || saved[0].service != station.service || saved[0].estate != station.estate || saved[0].buildingSetID != station.buildingSetID)
            {
                throw new InvalidOperationException("the station does not come back");
            }
        }

        // Stations of this mod that another owner of the fire service got at the last load, with the style ID they had in the
        // file. The restore clears that ID, so the save could not know them without this list.
        private static readonly Dictionary<LotData, string> handedOver = new Dictionary<LotData, string>();

        /// <summary>
        /// The game's police and fire numbers must be the ones of this mod. A game with other numbers could give them to other
        /// buildings: then the mod checks nothing and changes no lot. An error means so.
        /// </summary>
        internal static void CheckNumbers()
        {
            string service8 = ((ServiceType)StationIds.PoliceService).ToString();
            string service9 = ((ServiceType)StationIds.FireService).ToString();
            string estate11 = ((EstateType)StationIds.PoliceEstate).ToString();
            string estate12 = ((EstateType)StationIds.FireEstate).ToString();
            if (!StationIds.NumbersAreRight(service8, service9, estate11, estate12))
            {
                throw new InvalidOperationException("the game has other numbers for police and fire: "
                    + string.Join(", ", service8, service9, estate11, estate12));
            }
        }

        /// <summary>Changes the stations in the list of a save. The list is new for each save, its items are the live lots.</summary>
        internal static void Hide(LotData[] lots, bool log = true)
        {
            if (!Patches.NumbersRight) return;
            int hidden = 0, open = 0;
            for (int i = 0; i < lots.Length; i++)
            {
                LotData live = lots[i];
                if (live == null || !StationIds.IsFireLot(live.service, live.estate)) continue;
                handedOver.TryGetValue(live, out string style);
                if (!StationIds.MustHide(StationContent.Official, StationContent.GameStations, style != null, live.buildingSetID))
                {
                    open++;
                    continue;
                }
                hidden++;
                try
                {
                    var copy = (LotData)ShallowCopy.Invoke(live, null);
                    if (style != null) copy.buildingSetID = style;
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
            if (hidden > 0 && log) ModLog.Info("Fire stations hidden for the save: " + hidden);
            if (open > 0 && log) ModLog.Info("Fire stations saved as they are, the fire service is not from this mod: " + open);
        }

        private static void Hide(LotData lot) => StationIds.Hide(ref lot.service, ref lot.estate, ref lot.buildingSetID);

        /// <summary>Hidden stations of the last loaded city that stay police stations, because this mod is not ready. 0: none.</summary>
        internal static int NotRestored { get; set; }

        // Brick stations of the load that runs now. The game reads them before our state of the city is read.
        private static readonly List<BrickStation> pendingBricks = new List<BrickStation>();

        /// <summary>Returns the brick stations of the last load and forgets them.</summary>
        internal static List<BrickStation> TakeBrickStations()
        {
            var taken = new List<BrickStation>(pendingBricks);
            pendingBricks.Clear();
            return taken;
        }

        /// <summary>Changes the hidden stations of a save back, before the game builds the lots.</summary>
        internal static void Restore(LotData[] lots)
        {
            NotRestored = 0;
            pendingBricks.Clear();
            handedOver.Clear();
            restoreError = null;
            restoreRan = true;
            reported = null;
            MakeReady();
            if (!StationContent.Ready)
            {
                restoreError = StationContent.NotReadyReason;
                Report(Array.FindAll(lots, lot => lot != null && IsHidden(lot.service, lot.buildingSetID)).Length);
                return;
            }
            bool clearStyle = !StationContent.StylesAreOurs;
            int count = 0;
            foreach (LotData lot in lots)
            {
                if (lot == null) continue;
                try
                {
                    if (clearStyle)
                    {
                        RememberBrick(lot);
                        if (IsHidden(lot.service, lot.buildingSetID)) handedOver[lot] = lot.buildingSetID;
                    }
                    if (Restore(lot, clearStyle)) count++;
                }
                catch (Exception ex)
                {
                    restoreError = "an error at lot " + lot.lotIndex + ", " + StationReport.Short(ex); // the other stations go on
                    ModLog.Error("Station of the save", ex);
                }
            }
            if (count > 0) ModLog.Info("Fire stations in this city: " + count);
        }

        // Why a station of the last load was not changed back, and whether the load asked us at all.
        private static string restoreError;
        private static bool restoreRan;
        private static string reported; // the last warning of this load

        /// <summary>A new scene: what is known of the load of an earlier city does not count any more.</summary>
        internal static void NewScene()
        {
            NotRestored = 0;
            restoreError = null;
            restoreRan = false;
            reported = null;
        }

        // The second try: the start of the scene could not make the stations ready.
        private static void MakeReady()
        {
            if (StationContent.Ready) return;
            string first = StationContent.NotReadyReason;
            StationContent.Prepare();
            if (StationContent.Ready) ModLog.Info(StationReport.ReadyLate(first));
        }

        // The style of our brick building is cleared below: the record keeps the lot and the month it was built.
        private static void RememberBrick(LotData lot)
        {
            if (IsHidden(lot.service, lot.buildingSetID) && lot.buildingSetID == StationIds.BrickStyle)
            {
                pendingBricks.Add(new BrickStation(lot.lotIndex, lot.builtMonth));
            }
        }

        /// <summary>
        /// The city is loaded: counts the stations that are still hidden in it. There are none after a good load. Some stay
        /// when <see cref="Restore(LotData[])"/> did not run or stopped with an error: the player then gets the notice.
        /// </summary>
        internal static void CountHidden()
        {
            if (LotManager._ == null) return;
            int count = 0;
            for (int i = 0; i < City.LotCount; i++)
            {
                LotUnit unit = City.Lot(i);
                if (unit?.data != null && IsHidden(unit.data.service, unit.data.buildingSetID)) count++;
            }
            Report(count);
        }

        // Our stations are counted with any number while the stations are not ready: the number may be the game's own.
        private static bool IsHidden(byte service, string styleId) =>
            StationIds.IsOurs(styleId) && (service == StationIds.PoliceService || !StationContent.Ready);

        private static void Report(int count)
        {
            NotRestored = count;
            if (count == 0) return;
            string line = StationReport.Stay(count, restoreRan ? restoreError ?? "not known, no step of the load failed" : null);
            if (line == reported) return; // the count before and after the load is the same news
            reported = line;
            ModLog.Warning(line);
        }

        private static bool Restore(LotData lot, bool clearStyle)
        {
            if (!StationIds.Restore(ref lot.service, ref lot.estate, ref lot.buildingSetID, clearStyle)) return false;
            lot.serviceFleet = Array.Empty<LotHousehold>(); // police cars, from a session without the mod
            return true;
        }
    }
}
