using System;
using System.Collections.Generic;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>
    /// The fire trucks: one trip for each fire. The trucks drive from the station to the fire with flashing lights and a siren,
    /// stay until the fire is out and go home. It runs after the fires, in the same game time. Nothing of it is saved: after a
    /// load, each burning fire gets a new trip.
    /// </summary>
    [DefaultExecutionOrder(10)]
    internal sealed class Trucks : MonoBehaviour
    {
        // The most vehicles on the roads at the same time.
        private const int MaxVehicles = 24;

        // Farther away than this from the camera, a truck is not shown.
        private const float ViewMetres = 1250f;

        // Sirens: the nearest trucks on the way to a fire, within this distance, and no more than this many.
        private const float SirenMetres = 750f;
        private const int SirenCount = 2;

        // Flash: a change this many times in a second, in game time.
        private const float FlashPerSecond = 2f;

        // ServiceVehicleAgentType of a station that the game gives no vehicle: the fire trucks come from the mod.
        private const byte NoVehicle = byte.MaxValue;

        // Metres of road for one truck in the row at a fire.
        private const double RowPlace = 11.0;

        private sealed class Run
        {
            public ActiveFire Fire;
            public int StationLot, StationBuilt; // a lot number can get a new building while the trucks are out
            public int FireLot;
            public Trip Trip;
            public double Arrival; // seconds of the drive to the fire
            public double RowStart; // metres at the end of the way for the trucks of earlier crews
            public TruckObject[] Trucks;
            public RoadTruck[] OnRoad;
            public Route There, Home;
            public bool HomeQueued;
        }

        private readonly List<Run> runs = new List<Run>();
        private readonly HashSet<Crew> decided = new HashSet<Crew>(); // crews that got a trip, or none
        private readonly Queue<(Run Run, bool Home)> routes = new Queue<(Run, bool)>();
        private readonly List<(TruckObject Truck, float Metres)> nearest = new List<(TruckObject, float)>();
        private readonly List<RoadTruck> onRoad = new List<RoadTruck>();
        private Traffic traffic;
        private Action updateTraffic;

        /// <summary>The trucks and the cars of the game.</summary>
        internal Traffic Traffic => traffic;

        private void Awake()
        {
            traffic = new Traffic(onRoad);
            Traffic.Current = traffic;
            updateTraffic = traffic.Update;
            SGModAPI.TrafficUpdated += UpdateTraffic;
        }

        private void UpdateTraffic() => ModLog.Try("Traffic", updateTraffic);

        /// <summary>Each frame, after the fires.</summary>
        private void Update()
        {
            List<ActiveFire> fires = FireRunner.Current?.State.Active;
            if (fires == null || !Settings.Current.trucks)
            {
                RemoveAll();
                return;
            }

            if (fires.Count > 0 || decided.Count > 0) Decide(fires);
            if (runs.Count == 0) return;

            float seconds = Time.deltaTime;
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                Run run = runs[i];
                try
                {
                    for (int k = 0; k < run.OnRoad.Length; k++) run.Trip.SetAhead(k, run.OnRoad[k].Ahead, run.OnRoad[k].AheadSpeed);
                    run.Trip.Advance(seconds, fires.Contains(run.Fire));
                    if (!run.HomeQueued && run.Trip.NeedsWayHome)
                    {
                        run.HomeQueued = true;
                        routes.Enqueue((run, true));
                    }
                }
                catch (Exception ex)
                {
                    ModLog.Error("Fire trucks", ex);
                    Remove(run);
                }
            }

            SearchRoute();

            bool leftIsRed = ((int)(Time.time * FlashPerSecond) & 1) == 0;
            ModLog.Try("Fire truck lights", () => TruckModel.Flash(leftIsRed));
            Vector3 eye = Metropolis_Camera.cam != null ? Metropolis_Camera.cam.transform.position : Vector3.positiveInfinity;
            nearest.Clear();
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                Run run = runs[i];
                try
                {
                    Show(run, eye);
                }
                catch (Exception ex)
                {
                    ModLog.Error("Fire trucks", ex);
                    Remove(run);
                }
            }
            ModLog.Try("Fire truck sirens", Sirens);
        }

        private void OnDestroy()
        {
            SGModAPI.TrafficUpdated -= UpdateTraffic;
            Traffic.Current = null;
            RemoveAll();
        }

        // Each crew gets its trip one time, when it leaves its station.
        private void Decide(List<ActiveFire> fires)
        {
            if (fires.Count == 0) decided.Clear();
            foreach (ActiveFire fire in fires)
            {
                double rowStart = 0.0;
                foreach (Crew crew in fire.Crews)
                {
                    if (fire.Elapsed >= crew.Departure && decided.Add(crew)) TryStart(fire, crew, rowStart);
                    rowStart += RowPlace * (crew.Engines + crew.Ladders);
                }
            }
        }

        private void TryStart(ActiveFire fire, Crew crew, double rowStart) => ModLog.Try("Fire trucks", () => StartTrip(fire, crew, rowStart));

        // A new trip for a fire with a station and no cover of the game: its vehicles, its place in the row and its route.
        private void StartTrip(ActiveFire fire, Crew crew, double rowStart)
        {
            if (!Settings.Current.trucks || fire.NoCover != NoCover.None) return;

            LotUnit station = City.Lot(crew.Station);
            if (station == null || TrafficManager.ServiceVehicleAgentType(station) != NoVehicle) return;

            LotUnit lot = City.Lot(fire.LotIndex);
            if (lot == null) return;

            IReadOnlyList<VehicleType> types = Vehicles.For(new FireCall(City.KindOf(lot), lot.data.floorsReal, crew.Engines, crew.Ladders));
            int room = MaxVehicles - VehicleCount();
            var chosen = new List<VehicleType>();
            for (int k = 0; k < types.Count && chosen.Count < room; k++) chosen.Add(types[k]);
            if (chosen.Count == 0) return;

            var run = new Run
            {
                Fire = fire,
                StationLot = crew.Station,
                StationBuilt = station.data.builtMonth,
                FireLot = fire.LotIndex,
                Trip = new Trip(chosen, fire.Elapsed - crew.Departure, crew.Arrival - crew.Departure, rowStart),
                Arrival = crew.Arrival - crew.Departure,
                RowStart = rowStart,
                Trucks = new TruckObject[chosen.Count],
                OnRoad = new RoadTruck[chosen.Count],
            };
            for (int k = 0; k < chosen.Count; k++)
            {
                run.OnRoad[k] = new RoadTruck { Length = chosen[k].Length };
                onRoad.Add(run.OnRoad[k]);
                TruckModel model = TruckModel.Get(chosen[k]);
                if (model != null) run.Trucks[k] = model.Make("Fire truck " + fire.LotIndex + " " + (k + 1) + " " + chosen[k].Id);
            }
            runs.Add(run);
            routes.Enqueue((run, false));
        }

        // Vehicles of all trips, also the ones that are on their way home.
        private int VehicleCount()
        {
            int count = 0;
            foreach (Run run in runs) count += run.Trip.Count;
            return count;
        }

        // The route and the places at the fire: behind the trucks of an earlier crew in the same lane, and not in a junction.
        private double[] FindWayThere(Run run, LotUnit station, LotUnit lot)
        {
            double row = run.Trip.RowLength;
            double[] stops = null;
            for (int pass = 0; pass < 2; pass++)
            {
                run.There = RouteFinder.Find(station, lot, null, Settings.Current.giveWay, row);
                if (run.There == null) return null;

                double start = run.RowStart;
                RouteLeg last = run.There.Legs[run.There.Legs.Count - 1];
                foreach (Run other in runs)
                {
                    if (other == run || other.Fire != run.Fire || other.There == null || other.Trip.IsOver) continue;
                    RouteLeg end = other.There.Legs[other.There.Legs.Count - 1];
                    if (end.Start == last.Start && end.End == last.End) start = Math.Max(start, other.Trip.RowLength + RowPlace);
                }

                var lengths = new List<double>();
                foreach (RoadTruck truck in run.OnRoad) lengths.Add(truck.Length);
                var junctions = new List<(double, double)>();
                foreach (RouteLeg leg in run.There.Legs)
                {
                    if (!leg.OnRoad) junctions.Add((leg.From, leg.To));
                }
                stops = TruckRow.Stops(run.There.Path.Length, start, lengths, junctions);

                // A longer row than planned: the way must be straight in its lane from the last truck on.
                double needed = run.There.Path.Length - stops[stops.Length - 1];
                if (needed <= row + 0.5) break;
                row = needed;
            }
            return stops;
        }

        // One route search each frame, the oldest request first. A trip whose route is not ready stays hidden.
        private void SearchRoute()
        {
            if (routes.Count == 0) return;

            (Run run, bool home) = routes.Dequeue();
            if (!runs.Contains(run)) return;
            try
            {
                LotUnit station = City.Lot(run.StationLot);
                LotUnit lot = City.Lot(run.FireLot);
                if (station != null && station.data.builtMonth != run.StationBuilt) station = null; // the trucks have no home now
                if (!home)
                {
                    double[] stops = FindWayThere(run, station, lot);
                    if (run.There == null) ModLog.Info("Fire trucks: no route from the station to lot " + run.FireLot);
                    run.Trip.SetWayThere(run.There?.Path, stops);
                }
                else
                {
                    // Straight on from the lane where the trucks stand. Only when there is no such way (a dead end): a U-turn.
                    run.Home = RouteFinder.Find(lot, station, run.There.EndLeft, false) ?? RouteFinder.Find(lot, station, null, false);
                    if (run.Home == null) ModLog.Info("Fire trucks: no route from lot " + run.FireLot + " to the station");
                    run.Trip.SetWayHome(run.Home?.Path, run.Home?.Speeds);
                }
            }
            catch (Exception ex)
            {
                ModLog.Error("Fire trucks", ex);
                Remove(run);
            }
        }

        // Pose, wheels, lights and the finished trips of one trip.
        private void Show(Run run, Vector3 eye)
        {
            for (int k = 0; k < run.Trip.Count; k++)
            {
                VehicleState state = run.Trip.Vehicle(k);
                PutInTraffic(run, k, state);
                TruckObject truck = run.Trucks[k];
                if (truck == null) continue;

                if (state.Path == null || state.Phase == VehiclePhase.Waiting || state.Phase == VehiclePhase.Gone)
                {
                    truck.Visible = false;
                    continue;
                }

                truck.Place(state.Path, state.Distance);
                float metres = Vector3.Distance(eye, truck.Root.transform.position);
                truck.Visible = metres <= ViewMetres;
                truck.Flash(state.Phase == VehiclePhase.Driving || state.Phase == VehiclePhase.OnSite);
                if (state.Phase == VehiclePhase.Driving && run.Trip.Vehicle(k).Type.HasSiren && metres <= SirenMetres)
                {
                    nearest.Add((truck, metres));
                }
            }

            if (run.Trip.IsOver) Remove(run);
        }

        // True when truck k and the one behind it have only the normal space between them.
        private static bool Together(Run run, int k) =>
            run.Trip.StopOf(k) - run.Trip.StopOf(k + 1) < (run.OnRoad[k].Length + run.OnRoad[k + 1].Length) / 2.0 + TruckRow.Space + 1.0;

        // The place of a truck in the traffic of the game, on the route that it follows now.
        private static void PutInTraffic(Run run, int index, VehicleState state)
        {
            RoadTruck road = run.OnRoad[index];
            TruckRole role = TruckRole.Hidden;
            if (Settings.Current.giveWay && state.Path != null)
            {
                if (state.Phase == VehiclePhase.Waiting && run.Trip.SecondsToLeave(index) < Traffic.StartSeconds) role = TruckRole.Emergency;
                else if (state.Phase == VehiclePhase.Driving) role = TruckRole.Emergency;
                else if (state.Phase == VehiclePhase.OnSite) role = TruckRole.Standing;
                else if (state.Phase == VehiclePhase.Returning) role = TruckRole.Normal;
            }

            Route route = role == TruckRole.Normal ? run.Home : run.There;
            double place = state.Distance - state.RouteStart;
            float seconds = Time.deltaTime;
            if (seconds > 0f)
            {
                road.Speed = role == road.Role && route == road.Route ? Math.Abs(place - road.Place) / seconds : 0.0;
                road.Standing = role == TruckRole.Standing ? road.Standing + seconds : 0.0;
            }
            if (role != TruckRole.Normal) road.Ahead = double.PositiveInfinity;
            if (role == TruckRole.Emergency || role == TruckRole.Standing)
            {
                // The trucks that stand together: a junction can be between two parts of the row.
                int first = index, last = index;
                while (first > 0 && Together(run, first - 1)) first--;
                while (last + 1 < run.OnRoad.Length && Together(run, last)) last++;
                road.RowFront = run.Trip.StopOf(first) + run.OnRoad[first].Length / 2.0;
                road.RowRear = run.Trip.StopOf(last) - run.OnRoad[last].Length / 2.0;
                road.SecondsLeft = run.Arrival + Trip.Delay(index) - run.Trip.Elapsed;
            }
            road.Leaving = state.Phase == VehiclePhase.Waiting;
            road.Role = role;
            road.Route = route;
            road.Place = place;
        }

        // The sirens of the nearest driving trucks play; the others are silent. Each siren starts at its own point of the sound.
        private void Sirens()
        {
            // The game does not pause the sounds of a paused city.
            bool paused = Time.deltaTime <= 0f;
            foreach (Run run in runs)
            {
                foreach (TruckObject truck in run.Trucks)
                {
                    if (truck?.Siren == null) continue;
                    if (paused) truck.Siren.Pause();
                    else truck.Siren.UnPause();
                }
            }
            if (paused) return;

            nearest.Sort((a, b) => a.Metres.CompareTo(b.Metres));
            bool on = Settings.Current.siren;
            foreach (Run run in runs)
            {
                for (int k = 0; k < run.Trucks.Length; k++)
                {
                    TruckObject truck = run.Trucks[k];
                    if (truck == null || !run.Trip.Vehicle(k).Type.HasSiren) continue;

                    bool play = on && IsNearest(truck, SirenCount);
                    if (truck.Siren == null)
                    {
                        if (!play) continue;
                        truck.Siren = MakeSiren(truck.Root);
                        if (truck.Siren == null) continue;
                    }
                    if (play && !truck.Siren.isPlaying)
                    {
                        AudioClip clip = truck.Siren.clip;
                        truck.Siren.time = clip.length > 0f ? Mathf.Repeat(Mathf.Abs(truck.Root.GetInstanceID()) * 0.37f, clip.length) : 0f;
                        truck.Siren.Play();
                    }
                    else if (!play && truck.Siren.isPlaying)
                    {
                        truck.Siren.Stop();
                    }
                }
            }
        }

        private bool IsNearest(TruckObject truck, int count)
        {
            for (int i = 0; i < nearest.Count && i < count; i++)
            {
                if (nearest[i].Truck == truck) return true;
            }
            return false;
        }

        // The siren of the game with the same clip, mixer group and 3D settings. It is part of the truck and is destroyed with it.
        private static AudioSource MakeSiren(GameObject root)
        {
            AudioSource source = TrafficManager._.siren;
            if (source == null || source.clip == null) return null;

            AudioClip clip = source.clip;
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();

            AudioSource siren = root.AddComponent<AudioSource>();
            siren.playOnAwake = false;
            siren.loop = true;
            siren.clip = clip;
            siren.outputAudioMixerGroup = source.outputAudioMixerGroup;
            siren.spatialBlend = source.spatialBlend;
            siren.rolloffMode = source.rolloffMode;
            if (source.rolloffMode == AudioRolloffMode.Custom)
            {
                siren.SetCustomCurve(AudioSourceCurveType.CustomRolloff, source.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            }
            siren.minDistance = source.minDistance;
            siren.maxDistance = source.maxDistance;
            siren.volume = source.volume;
            siren.pitch = source.pitch;
            siren.priority = source.priority;
            siren.spread = source.spread;
            siren.dopplerLevel = source.dopplerLevel;
            return siren;
        }

        private void Remove(Run run)
        {
            foreach (TruckObject truck in run.Trucks) truck?.Destroy();
            foreach (RoadTruck truck in run.OnRoad) onRoad.Remove(truck);
            runs.Remove(run);
        }

        // The option is off, or the city is gone: all trucks go at once. The fires themselves do not change.
        private void RemoveAll()
        {
            foreach (Run run in runs)
            {
                foreach (TruckObject truck in run.Trucks) truck?.Destroy();
            }
            runs.Clear();
            routes.Clear();
            decided.Clear();
            nearest.Clear();
            onRoad.Clear();
        }
    }
}
