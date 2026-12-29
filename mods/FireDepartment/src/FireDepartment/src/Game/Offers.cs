using System;
using System.Collections.Generic;
using FireDepartment.Core;

namespace FireDepartment.Game
{
    /// <summary>
    /// The lists that other mods read: vehicles, their way, the units of a station and the state of a lot.
    /// Each one answers with an empty result when the mod has no city or fails.
    /// </summary>
    internal static class Offers
    {
        private const string Part = "Lists for other mods";
        private const int Count = 5;
        private static bool newsLogged;

        /// <summary>Offers the five functions one time. Called once, when the mod loads.</summary>
        internal static void Begin()
        {
            int offered = 0;
            if (Offer(SharedLists.Fleet, new Func<int, IList<IDictionary<string, object>>>(Vehicles))) offered++;
            if (Offer(SharedLists.Route, new Func<int, int, float[]>(Route))) offered++;
            if (Offer(SharedLists.Total, new Func<int, int>(Total))) offered++;
            if (Offer(SharedLists.Lot, new Func<int, IDictionary<string, object>>(Lot))) offered++;
            if (Offer(SharedLists.Events, new Func<int, int, IList<IDictionary<string, object>>>(News))) offered++;
            ModLog.Info(Part + ": " + offered + " of " + Count + ".");
        }

        private static bool Offer<T>(string key, T function) where T : Delegate
        {
            if (SharedLists.Offer(key, function)) return true;
            ModLog.Warning(Part + ": the key " + key + " has another type, and it is not offered.");
            return false;
        }

        private static IList<IDictionary<string, object>> Vehicles(int stationLot)
        {
            try
            {
                return FireRunner.Current?.Trucks.FleetOf(stationLot) ?? new List<IDictionary<string, object>>();
            }
            catch (Exception ex)
            {
                ModLog.Error(Part, ex);
                return new List<IDictionary<string, object>>();
            }
        }

        private static float[] Route(int stationLot, int id)
        {
            try
            {
                return FireRunner.Current?.Trucks.RouteOf(stationLot, id) ?? Array.Empty<float>();
            }
            catch (Exception ex)
            {
                ModLog.Error(Part, ex);
                return Array.Empty<float>();
            }
        }

        private static int Total(int stationLot)
        {
            try
            {
                FireRunner runner = FireRunner.Current;
                if (runner == null || !Settings.Current.trucks) return 0;

                int units = City.UnitsOf(City.Lot(stationLot));
                return Math.Max(units, runner.Trucks.OutOf(stationLot));
            }
            catch (Exception ex)
            {
                ModLog.Error(Part, ex);
                return 0;
            }
        }

        private static IList<IDictionary<string, object>> News(int first, int last)
        {
            try
            {
                if (!newsLogged)
                {
                    newsLogged = true;
                    ModLog.Info(Part + ": news asked for months " + first + " to " + last + "; city month " + City.Month + ".");
                }
                FireRunner runner = FireRunner.Current;
                if (runner == null) return new List<IDictionary<string, object>>();
                return NewsEvents.Build(runner.State.History, first, last, City.Month, key => FireDepartment.UI.Texts.Get(key), runner.State.Schedule.StartMonth);
            }
            catch (Exception ex)
            {
                ModLog.Error(Part, ex);
                return new List<IDictionary<string, object>>();
            }
        }

        private static IDictionary<string, object> Lot(int lotIndex)
        {
            try
            {
                return FireRunner.Current?.ReportOf(lotIndex) ?? new Dictionary<string, object>();
            }
            catch (Exception ex)
            {
                ModLog.Error(Part, ex);
                return new Dictionary<string, object>();
            }
        }
    }
}
