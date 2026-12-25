using System;
using System.Collections.Generic;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>
    /// The free trucks that stand in the garages of our own station building, and the street lamps before those garages, which are not
    /// drawn. Only what is seen: nothing of it is saved, and the units of a station stay those of <see cref="Fleet"/>.
    /// </summary>
    internal sealed class StationFleet
    {
        private const float LookSeconds = 0.5f;
        private const float ViewMetres = 500f;
        private const int MostParked = 12;

        // Height of the floor of a garage above the lot.
        private const float FloorHeight = 0.115f;

        /// <summary>A truck in a garage.</summary>
        internal sealed class Parked
        {
            internal int Station, Built, Id;
            internal int Garage; // the number of the garage in the list of the station
            internal VehicleType Type;
            internal TruckObject Truck;
            internal RoadPoint Place, Direction; // middle of the parked truck, and the way out of the garage
        }

        private readonly Dictionary<(int Station, int Garage), Parked> parked = new Dictionary<(int, int), Parked>();
        private readonly Dictionary<(int Station, int Garage), Parked> taken = new Dictionary<(int, int), Parked>(); // the garage waits
        private readonly Dictionary<(int Station, int Garage), int> ids = new Dictionary<(int, int), int>();
        private readonly List<(int Road, Vector3 Garage)> lamps = new List<(int, Vector3)>(); // garages whose road has its lamps looked at
        private readonly Func<int> nextId;
        private readonly Func<int, bool, int> vehiclesOut; // vehicles of a station on their way: ladders (true) or engines
        private readonly Func<int, bool, int> notYetLeft; // vehicles of a station that are called and still at home
        private float next;

        internal StationFleet(Func<int> nextId, Func<int, bool, int> vehiclesOut, Func<int, bool, int> notYetLeft)
        {
            this.nextId = nextId;
            this.vehiclesOut = vehiclesOut;
            this.notYetLeft = notYetLeft;
        }

        /// <summary>Two times in a second: the trucks in the garages, and the lamps before the garages.</summary>
        internal void Update()
        {
            if (Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + LookSeconds;

            List<LotUnit> stations = BrickStations();
            ModLog.Try("Lamps before the garages", () => ShowLamps(stations));
            ModLog.Try("Trucks in the garages", () => ShowTrucks(stations));
        }

        /// <summary>The truck of a garage leaves with a crew. Null: the station has no truck of this type in a garage.</summary>
        internal Parked Take(int station, VehicleType type)
        {
            Parked best = null;
            foreach (Parked truck in parked.Values)
            {
                if (truck.Station == station && truck.Type == type && (best == null || truck.Garage < best.Garage)) best = truck;
            }
            if (best == null) return null;

            parked.Remove((station, best.Garage));
            taken[(station, best.Garage)] = best;
            return best;
        }

        /// <summary>The crew of this truck is home or gone: its garage can get a truck again.</summary>
        internal void Return(Parked truck)
        {
            if (truck != null && taken.TryGetValue((truck.Station, truck.Garage), out Parked there) && there == truck)
            {
                taken.Remove((truck.Station, truck.Garage));
            }
        }

        /// <summary>The parked trucks of one station, for the lists for other mods.</summary>
        internal IEnumerable<Parked> Of(int station)
        {
            foreach (Parked truck in parked.Values)
            {
                if (truck.Station == station) yield return truck;
            }
        }

        /// <summary>All trips are gone: the parked trucks go, and no garage waits for one.</summary>
        internal void Clear()
        {
            HideParked();
            taken.Clear();
        }

        // The option is off. The trips go on, so their garages keep waiting: no second truck with the same id.
        private void HideParked()
        {
            foreach (Parked truck in parked.Values) truck.Truck.Destroy();
            parked.Clear();
        }

        /// <summary>The city is gone: nothing of it is kept.</summary>
        internal void Forget()
        {
            Clear();
            ids.Clear();
            lamps.Clear();
            StationFront.LampFree.Clear();
        }

        private static List<LotUnit> BrickStations()
        {
            var stations = new List<LotUnit>();
            foreach (LotUnit station in City.Stations)
            {
                // A building that is edited has no garages until it is ready.
                if (station != null && station.finished && station.draft == null && station.original == null && StationFront.IsBrick(station))
                {
                    stations.Add(station);
                }
            }
            return stations;
        }

        // A road places its lamps again when the garages beside it change: the patch of the prop register leaves out the ones before them.
        private void ShowLamps(List<LotUnit> stations)
        {
            var now = new List<(int Road, Vector3 Garage)>();
            StationFront.LampFree.Clear();
            foreach (LotUnit station in stations)
            {
                foreach (Bay bay in StationFront.Bays(station))
                {
                    now.Add((station.data.accessAllRoadsIndex, station.data.grid[bay.X, bay.Z].position));
                    StationFront.LampFree.Add((station, bay));
                }
            }

            var roads = new HashSet<int>();
            foreach (var garage in now)
            {
                if (!lamps.Contains(garage)) roads.Add(garage.Road);
            }
            foreach (var garage in lamps)
            {
                if (!now.Contains(garage)) roads.Add(garage.Road);
            }
            lamps.Clear();
            lamps.AddRange(now);

            foreach (int index in roads)
            {
                // One road that fails does not stop the others. It is tried again at the next look.
                bool done = ModLog.Try("Lamps of a road", () =>
                {
                    SplineComputer road = RoadManager._.GetRoad(index);
                    if (road == null) return;
                    road.UpdateStreetLights(); // it removes the trees of the street too, so they are placed again
                    road.RecordTreePositions();
                });
                if (!done) lamps.RemoveAll(garage => garage.Road == index);
            }
        }

        private void ShowTrucks(List<LotUnit> stations)
        {
            if (!Settings.Current.trucks || !Settings.Current.parkedTrucks)
            {
                HideParked();
                return;
            }

            Vector3 eye = Metropolis_Camera.cam != null ? Metropolis_Camera.cam.transform.position : Vector3.positiveInfinity;
            stations.RemoveAll(s => (s.data.center - eye).sqrMagnitude > ViewMetres * ViewMetres);
            stations.Sort((a, b) => (a.data.center - eye).sqrMagnitude.CompareTo((b.data.center - eye).sqrMagnitude));

            var wanted = new HashSet<(int, int)>();
            int count = 0;
            foreach (LotUnit station in stations) count = ShowTrucksOf(station, count, wanted);

            var gone = new List<(int, int)>();
            foreach (var pair in parked)
            {
                if (!wanted.Contains(pair.Key)) gone.Add(pair.Key);
            }
            foreach (var key in gone)
            {
                parked[key].Truck.Destroy();
                parked.Remove(key);
            }
        }

        // The ladder truck gets the first garage, the engines the next ones. A unit without a garage is not drawn.
        private int ShowTrucksOf(LotUnit station, int count, HashSet<(int, int)> wanted)
        {
            if (!City.IsOpen(station)) return count;

            List<Bay> bays = StationFront.Bays(station);
            int lot = station.data.lotIndex;
            float quality = City.QualityOf(station);
            int ladders = Fleet.Ladders(quality), engines = Fleet.Engines(quality);
            int freeLadders = City.FreeUnits(lot, true, quality, vehiclesOut(lot, true), notYetLeft(lot, true));
            int freeEngines = City.FreeUnits(lot, false, quality, vehiclesOut(lot, false), notYetLeft(lot, false));

            for (int garage = 0; garage < bays.Count && garage < ladders + engines && count < MostParked; garage++)
            {
                bool ladder = garage < ladders;
                var key = (lot, garage);
                if (taken.ContainsKey(key)) continue;
                if (ladder ? freeLadders-- <= 0 : freeEngines-- <= 0) continue;

                VehicleType type = ladder ? Vehicles.Ladder : Vehicles.Engine;
                Pose(station, bays[garage], type, out RoadPoint place, out RoadPoint direction);
                if (parked.TryGetValue(key, out Parked truck) && (truck.Built != station.data.builtMonth || truck.Type != type || (truck.Place - place).Norm > 0.1))
                {
                    truck.Truck.Destroy();
                    parked.Remove(key);
                    truck = null;
                }
                if (truck == null)
                {
                    TruckModel model = TruckModel.Get(type);
                    if (model == null) continue;
                    if (!ids.TryGetValue(key, out int id)) ids[key] = id = nextId();
                    truck = new Parked
                    {
                        Station = lot, Built = station.data.builtMonth, Id = id, Garage = garage, Type = type,
                        Truck = model.Make("Fire truck of station " + lot + " " + type.Id), Place = place, Direction = direction,
                    };
                    parked[key] = truck;
                    Put(truck);
                }
                wanted.Add(key);
                count++;
            }
            return count;
        }

        // The nose stands this far before the wall of the garage, also over the pavement where the garage is at the street.
        private static void Pose(LotUnit station, Bay bay, VehicleType type, out RoadPoint place, out RoadPoint direction)
        {
            // From the lot to the street. lotRotation looks along the street, not to it.
            Vector3 street = -new Vector3(station.data.moveZ.x, 0f, station.data.moveZ.z).normalized;
            Vector3 wall = station.data.grid[bay.X, bay.Z].position + street * (LotManager._.cellSize / 2f);
            Vector3 middle = wall + street * (BayPlan.NoseOutside - (float)type.Length / 2f);
            place = new RoadPoint(middle.x, station.data.height + FloorHeight, middle.z);
            direction = new RoadPoint(street.x, 0.0, street.z);
        }

        private static void Put(Parked truck)
        {
            const double reach = 10.0;
            var path = new RoadPath(new[] { truck.Place - truck.Direction * reach, truck.Place + truck.Direction * reach });
            truck.Truck.Place(path, reach);
            truck.Truck.Light(Beam.Off, Beam.Off);
            truck.Truck.Visible = true;
        }
    }
}
