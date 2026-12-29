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
        internal const int MuchTrash = 3; // piles in front of the building
        private const float FarthestNeighbour = 120f; // metres between the middles of two lots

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
        internal static bool IsPrivate(LotUnit lot) => lot != null && lot.data.state == LotState.Built && lot.rci != RCI.S;

        /// <summary>True for a school, hospital or police station. Such a building is public: a fire damages it, but it is never lost.</summary>
        internal static bool IsPublicService(LotUnit lot) => lot != null && lot.rci == RCI.S && IsPublicType(lot.serviceType);

        /// <summary>True for a ready building that can take a fire: a private building or a public service.</summary>
        internal static bool IsBurnable(LotUnit lot) => lot != null && lot.data.state == LotState.Built && (lot.rci != RCI.S || IsPublicService(lot));

        /// <summary>True for a building that can burn now: every burnable building when the player allows public buildings to burn.</summary>
        internal static bool CanBurn(LotUnit lot) => IsBurnable(lot) && (IsPrivate(lot) || Settings.Current.publicBuildings)
            && (Settings.Current.landmarkFires || !IsKept(lot));

        /// <summary>True when another mod offers protected landmarks. Only then the player sees the option for them.</summary>
        internal static bool LandmarkOffers => KeptLots.HasOffers(key => AppDomain.CurrentDomain.GetData(key));

        // City Advisor, the mod whose yearly paper reads the fire news (its id in mod.json).
        private const string AdvisorId = "923bdccd9c6f465c97aee269d51ba38a";

        /// <summary>True when City Advisor 2.5.0 or newer is active. If the game does not give the mods, there is no news card.</summary>
        internal static bool AdvisorPresent
        {
            get
            {
                try
                {
                    foreach (SGMod mod in SGModManager.Mods)
                    {
                        if (mod.manifest == null || mod.manifest.id != AdvisorId || !mod.Active) continue;
                        return System.Version.TryParse(mod.manifest.version, out System.Version version) && version >= new System.Version(2, 5, 0);
                    }
                }
                catch (System.Exception ex)
                {
                    ModLog.Warning("City Advisor check: " + ex.Message);
                }
                return false;
            }
        }

        private static bool keptReported;

        /// <summary>True for a landmark that another mod protects (key citystate.keep.v1): a fire there is never lost.</summary>
        internal static bool IsKept(LotUnit lot) => lot != null && KeptLots.IsKept(lot.data.lotIndex,
            key => AppDomain.CurrentDomain.GetData(key),
            problem =>
            {
                if (keptReported) return;
                keptReported = true; // one line for the whole game
                ModLog.Info("Protected landmarks: " + problem);
            });

        /// <summary>The text key that says why the building has no card on the fire safety map, or null when it can burn now.</summary>
        internal static string WhyNoCard(LotUnit lot) =>
            NoCardRules.Why(StageOf(lot.data.state), lot.rci == RCI.S, IsPublicService(lot), Settings.Current.publicBuildings,
                !Settings.Current.landmarkFires && IsKept(lot));

        private static LotStage StageOf(LotState state)
        {
            switch (state)
            {
                case LotState.Built: return LotStage.Ready;
                case LotState.Constructing:
                case LotState.Upgrading: return LotStage.InWork;
                case LotState.Provisional:
                case LotState.Vacant: return LotStage.Empty;
                default: return LotStage.Abandoned;
            }
        }

        private static bool IsPublicType(ServiceType type)
        {
            switch (type)
            {
                case ServiceType.Elementary:
                case ServiceType.HighSchool:
                case ServiceType.University:
                case ServiceType.Hospital:
                case ServiceType.Police:
                    return true;
                default:
                    return false;
            }
        }

        internal static BuildingKind KindOf(LotUnit lot)
        {
            if (IsPublicService(lot)) return BuildingKind.Public;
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
        internal static bool IsSameBuilding(LotUnit lot, int builtMonth) => IsBurnable(lot) && lot.data.builtMonth == builtMonth;

        /// <summary>All stations that are ready, open or not. The game makes the list in each pass over the city.</summary>
        internal static IReadOnlyList<LotUnit> Stations =>
            Patches.NumbersRight ? LotManager.services?[FireService] ?? (IReadOnlyList<LotUnit>)Array.Empty<LotUnit>() : Array.Empty<LotUnit>(); // other numbers: no station is ours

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

        /// <summary>True while no station is open and a new one waits for its staff.</summary>
        internal static bool StationGettingReady
        {
            get
            {
                if (HasOpenStation) return false;
                foreach (LotUnit station in Stations)
                {
                    if (station != null && FireSchedule.GettingReady(station.data.booleans[SwitchedOn],
                        station.data.budget > 0 && Budget._.GetGlobalFunding(EstateType.FIR) > 0,
                        station.data.IsUnderConstruction(), station.data.builtMonth, Month)) return true;
                }
                return false;
            }
        }

        /// <summary>True for a station with staff and money that is switched on.</summary>
        internal static bool IsOpen(LotUnit station) => station != null && station.data.booleans[SwitchedOn] && station.GetServiceCapacity() > 0f
            && station.data.budget > 0 && Budget._.GetGlobalFunding(EstateType.FIR) > 0;

        /// <summary>Engines and ladders that a station can send now, from its quality. 0 for no open fire station.</summary>
        internal static int UnitsOf(LotUnit station)
        {
            if (station == null || station.serviceType != ServiceType.Fire || !IsOpen(station)) return 0;
            float quality = Quality(station);
            return Fleet.Engines(quality) + Fleet.Ladders(quality);
        }

        /// <summary>Quality of a station in percent, as the choice of the crews reads it.</summary>
        internal static float QualityOf(LotUnit station) => Quality(station);

        /// <summary>Units of a station that stand at home: not busy, and not among the <paramref name="outside"/> trucks that are still on their way.
        /// The <paramref name="waiting"/> units of crews that have not left yet are busy, but still at home.</summary>
        internal static int FreeUnits(int station, bool ladder, float quality, int outside, int waiting)
        {
            FireState state = FireRunner.Current?.State;
            if (state == null) return 0;
            int total = ladder ? Fleet.Ladders(quality) : Fleet.Engines(quality);
            return Math.Min(state.Fleet.Free(station, ladder, quality, state.Clock) + waiting, total - outside);
        }

        /// <summary>What happens in a fire in this building now, and the lot of its station (-1: none).</summary>
        internal static FireForecast Forecast(LotUnit lot, out int stationLot, double limitFactor = 1.0)
        {
            // The game gives each building the best open station: near and not too busy. It looks at a building once in each
            // pass over the city, so a new station has no buildings for some time.
            LotUnit station = IsPublicService(lot) || !Patches.NumbersRight ? null : Lot(lot.data.serviceSubTo[FireService]);
            if (station == null || station.serviceType != ServiceType.Fire || !IsOpen(station)) station = NearestOpenStation(lot);
            stationLot = station == null ? -1 : station.data.lotIndex;
            return ForecastFrom(station, lot, limitFactor);
        }

        /// <summary>The station of a fire as an offer for the choice of the crews.</summary>
        internal static StationOffer Offer(LotUnit station, FireForecast forecast)
            => station == null ? new StationOffer(-1, 0.0, forecast) : new StationOffer(station.data.lotIndex, Quality(station), forecast);

        /// <summary>All other open stations, for a fire that needs more than its own station has.</summary>
        internal static List<StationOffer> OtherStations(LotUnit lot, int own, double limitFactor)
        {
            var offers = new List<StationOffer>();
            foreach (LotUnit station in Stations)
            {
                if (station.data.lotIndex == own || !IsOpen(station)) continue;
                offers.Add(Offer(station, ForecastFrom(station, lot, limitFactor)));
            }
            return offers;
        }

        private static FireForecast ForecastFrom(LotUnit station, LotUnit lot, double limitFactor)
        {
            NoCover noCover = NoCover.None;
            if (station == null) noCover = Stations.Count > 0 ? NoCover.StationClosed : NoCover.NoStation;
            else if (!HasRoad(lot) || !HasRoad(station)) noCover = NoCover.NoRoad;
            if (noCover != NoCover.None) return FireRules.Forecast(0.0, 0.0, lot.data.floorsReal, 0.0, noCover, limitFactor);

            Vector3 way = station.data.center - lot.data.center;
            way.y = 0f;
            float drive = TrafficNetwork._.EstimateDriveSeconds(station.data, lot.data);
            return FireRules.Forecast(way.magnitude, drive, lot.data.floorsReal, Quality(station), NoCover.None, limitFactor);
        }

        /// <summary>Quality of the station on this lot, as the choice of the crews reads it. 0 when there is no station.</summary>
        internal static float QualityOfStation(int stationLot)
        {
            LotUnit station = Lot(stationLot);
            return station == null ? 0f : Quality(station);
        }

        // The game says 0 for a station with twice the work.
        private static float Quality(LotUnit station) => Mathf.Max(LowestQuality, LotUtils.GetServiceScore(station));

        /// <summary>How easily a building starts to burn.</summary>
        internal static double RiskOf(LotUnit lot)
        {
            double heavy = IsHeavyIndustry(lot) ? 1.0 : 0.0;
            return Risk.Weight(KindOf(lot), heavy, lot.data.education, lot.data.trashPileCount >= MuchTrash);
        }

        /// <summary>Heavy industry: basic industry, not advanced.</summary>
        internal static bool IsHeavyIndustry(LotUnit lot) => lot.estate == EstateType.BI;

        /// <summary>Buildings that touch this one or almost touch it.</summary>
        internal static List<Spread.Neighbour> Neighbours(LotUnit lot)
        {
            var near = new List<Spread.Neighbour>();
            for (int i = 0; i < LotCount; i++)
            {
                LotUnit other = Lot(i);
                if (other == null || other == lot || !IsPrivate(other)) continue;
                if ((other.data.center - lot.data.center).sqrMagnitude > FarthestNeighbour * FarthestNeighbour) continue;
                double gap = Gap(lot, other);
                if (gap <= Spread.MaxGap) near.Add(new Spread.Neighbour(i, gap));
            }
            return near;
        }

        // Metres of free ground between the nearest tiles of two buildings.
        private static double Gap(LotUnit a, LotUnit b)
        {
            float nearest = float.MaxValue;
            foreach (LotTile tile in a.data.grid)
            {
                if (!IsBuilding(tile)) continue;
                foreach (LotTile other in b.data.grid)
                {
                    if (!IsBuilding(other)) continue;
                    float dx = tile.position.x - other.position.x, dz = tile.position.z - other.position.z;
                    nearest = Mathf.Min(nearest, dx * dx + dz * dz);
                }
            }
            return nearest == float.MaxValue ? double.MaxValue : Math.Max(0.0, Math.Sqrt(nearest) - LotManager._.cellSize);
        }

        internal static bool IsBuilding(LotTile tile) => tile.exists && tile.type == (byte)TileType.Building;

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
