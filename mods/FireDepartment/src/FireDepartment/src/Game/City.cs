using System;
using System.Collections.Generic;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>Reads the city: buildings, stations and the forecast of a fire.</summary>
    internal static class City
    {
        private const int FireService = (int)ServiceType.Fire;
        private const int SwitchedOn = 6; // index in LotData.booleans
        private const float LowestQuality = 1f; // percent. 0 means a closed station

        internal static int Month => World._.totalMonths;

        internal static int Day => World._.day;

        /// <summary>All lot indices are below this number. Some have no lot.</summary>
        internal static int LotCount => LotManager._.nextAvailableIndex;

        internal static LotUnit Lot(int index)
        {
            LotUnit[] lots = LotManager.lots;
            return index >= 0 && index < lots.Length ? lots[index] : null;
        }

        /// <summary>True for a private building that is ready. False for services, utilities, parks and free lots.</summary>
        internal static bool CanBurn(LotUnit lot) => lot != null && lot.data.state == LotState.Built && lot.rci != RCI.S;

        internal static BuildingKind KindOf(LotUnit lot)
        {
            switch (lot.rci)
            {
                case RCI.C: return BuildingKind.Shop;
                case RCI.O: return BuildingKind.Office;
                case RCI.I: return BuildingKind.Factory;
                default: return BuildingKind.Home;
            }
        }

        internal static bool IsOccupied(LotUnit lot) => lot.data.residents + lot.data.workers > 0;

        /// <summary>True while the lot has the same building as at the start of a fire.</summary>
        internal static bool IsSameBuilding(LotUnit lot, int builtMonth) => CanBurn(lot) && lot.data.builtMonth == builtMonth;

        /// <summary>All stations that are ready, open or not. The game makes the list in each pass over the city.</summary>
        internal static IReadOnlyList<LotUnit> Stations => LotManager.services?[FireService] ?? (IReadOnlyList<LotUnit>)Array.Empty<LotUnit>();

        internal static bool HasOpenStation
        {
            get
            {
                foreach (LotUnit station in Stations)
                {
                    if (IsOpen(station)) return true;
                }
                return false;
            }
        }

        /// <summary>True for a station with staff and money that is switched on.</summary>
        internal static bool IsOpen(LotUnit station) => station != null && station.data.booleans[SwitchedOn] && station.GetServiceCapacity() > 0f
            && station.data.budget > 0 && Budget._.GetGlobalFunding(EstateType.FIR) > 0;

        /// <summary>What happens in a fire in this building now, and the lot of its station (-1: none).</summary>
        internal static FireForecast Forecast(LotUnit lot, out int stationLot, double limitFactor = 1.0)
        {
            // The game gives each building the best open station: near and not too busy. It looks at a building once in each
            // pass over the city, so a new station has no buildings for some time.
            LotUnit station = Lot(lot.data.serviceSubTo[FireService]);
            if (station == null || station.serviceType != ServiceType.Fire || !IsOpen(station)) station = NearestOpenStation(lot);
            stationLot = station == null ? -1 : station.data.lotIndex;

            NoCover noCover = NoCover.None;
            if (station == null) noCover = Stations.Count > 0 ? NoCover.StationClosed : NoCover.NoStation;
            else if (!HasRoad(lot) || !HasRoad(station)) noCover = NoCover.NoRoad;
            if (noCover != NoCover.None) return FireRules.Forecast(0.0, 0.0, lot.data.floorsReal, 0.0, noCover, limitFactor);

            Vector3 way = station.data.center - lot.data.center;
            way.y = 0f;
            float drive = TrafficNetwork._.EstimateDriveSeconds(station.data, lot.data);
            float quality = Mathf.Max(LowestQuality, LotUtils.GetServiceScore(station)); // the game says 0 for a station with twice the work
            return FireRules.Forecast(way.magnitude, drive, lot.data.floorsReal, quality, NoCover.None, limitFactor);
        }

        private static LotUnit NearestOpenStation(LotUnit lot)
        {
            LotUnit nearest = null;
            float best = float.MaxValue;
            foreach (LotUnit station in Stations)
            {
                if (!IsOpen(station)) continue;
                float distance = (station.data.center - lot.data.center).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = station;
            }
            return nearest;
        }

        // The estimate of the game stops with an error for a lot without a road.
        private static bool HasRoad(LotUnit lot) => !lot.lostRoadAccess && RoadManager._.GetRoad(lot.data.accessAllRoadsIndex) != null;
    }
}
