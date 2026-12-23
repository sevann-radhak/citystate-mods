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

        private sealed class Run
        {
            public ActiveFire Fire;
            public int StationLot;
            public int FireLot;
            public Trip Trip;
            public TruckObject[] Trucks;
            public bool HomeQueued;
            public bool EndLeft; // side of the road where the trucks stand
        }

        private readonly List<Run> runs = new List<Run>();
        private readonly HashSet<ActiveFire> decided = new HashSet<ActiveFire>(); // fires that got a trip, or none
        private readonly Queue<(Run Run, bool Home)> routes = new Queue<(Run, bool)>();
        private readonly List<(TruckObject Truck, float Metres)> nearest = new List<(TruckObject, float)>();

        /// <summary>Each frame, after the fires.</summary>
        private void Update()
        {
            List<ActiveFire> fires = FireRunner.Current?.State.Active;
            if (fires == null || !Settings.Current.trucks)
            {
                RemoveAll();
                return;
            }

            decided.RemoveWhere(fire => !fires.Contains(fire));
            foreach (ActiveFire fire in fires)
            {
                if (decided.Contains(fire)) continue;
                decided.Add(fire);
                ModLog.Try("Fire trucks", () => StartTrip(fire, fires.Count));
            }

            if (runs.Count == 0) return;

            float seconds = Time.deltaTime;
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                Run run = runs[i];
                try
                {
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
            foreach (Run run in new List<Run>(runs))
            {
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

        private void OnDestroy() => RemoveAll();

        // A new trip for a fire with a station and no cover of the game: its vehicles, its place in the row and its route.
        private void StartTrip(ActiveFire fire, int activeFires)
        {
            if (!Settings.Current.trucks || fire.NoCover != NoCover.None || fire.StationLot < 0) return;

            LotUnit station = City.Lot(fire.StationLot);
            if (station == null || TrafficManager.ServiceVehicleAgentType(station) != NoVehicle) return;

            LotUnit lot = City.Lot(fire.LotIndex);
            if (lot == null) return;

            IReadOnlyList<VehicleType> types = Vehicles.For(new FireCall(City.KindOf(lot), lot.data.floorsReal, activeFires, fire.StationLot));
            int room = MaxVehicles - VehicleCount();
            var chosen = new List<VehicleType>();
            for (int k = 0; k < types.Count && chosen.Count < room; k++) chosen.Add(types[k]);
            if (chosen.Count == 0) return;

            var run = new Run
            {
                Fire = fire,
                StationLot = fire.StationLot,
                FireLot = fire.LotIndex,
                Trip = new Trip(chosen, fire.Elapsed, fire.Arrival),
                Trucks = new TruckObject[chosen.Count],
            };
            for (int k = 0; k < chosen.Count; k++)
            {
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
                if (!home)
                {
                    RoadPath there = RouteFinder.Find(station, lot, null, out _, out run.EndLeft);
                    if (there == null) ModLog.Info("Fire trucks: no route from the station to lot " + run.FireLot);
                    run.Trip.SetWayThere(there);
                }
                else
                {
                    // Straight on from the lane where the trucks stand. Only when there is no such way (a dead end): a U-turn.
                    RoadPath back = RouteFinder.Find(lot, station, run.EndLeft, out List<double> speeds, out _)
                                    ?? RouteFinder.Find(lot, station, null, out speeds, out _);
                    if (back == null) ModLog.Info("Fire trucks: no route from lot " + run.FireLot + " to the station");
                    run.Trip.SetWayHome(back, speeds);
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
                TruckObject truck = run.Trucks[k];
                if (truck == null) continue;

                VehicleState state = run.Trip.Vehicle(k);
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
        }
    }
}
