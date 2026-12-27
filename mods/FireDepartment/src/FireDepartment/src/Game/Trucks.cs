using System;
using System.Collections.Generic;
using FireDepartment.Core;
using FireDepartment.UI;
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

        // ServiceVehicleAgentType of a station that the game gives no vehicle: the fire trucks come from the mod.
        private const byte NoVehicle = byte.MaxValue;

        // Metres of road for one truck in the row at a fire.
        private const double RowPlace = 11.0;

        // A crew on its way home that takes a new fire: seconds to turn around, mean speed (metres per second), and how many crews are asked.
        private const double TurnSeconds = 5.0;
        private const double NearSpeed = 14.0;
        private const double MostSpeed = 100.0; // metres per second: no truck drives so fast
        private const int NearCrews = 3;

        private sealed class Run
        {
            public ActiveFire Fire;
            public int StationLot, StationBuilt; // a lot number can get a new building while the trucks are out
            public int FireLot;
            public int[] Ids; // one for each vehicle: the same from its departure to its return
            public Trip Trip;
            public double Arrival; // seconds of the drive to the fire
            public double RowStart; // metres at the end of the way for the trucks of earlier crews
            public TruckObject[] Trucks;
            public RoadTruck[] OnRoad;
            public Route There, Home;
            public IReadOnlyList<(double From, double To)> Junctions; // on the way there: first and last metre of each junction, from FindWayThere
            public bool HomeQueued;
            public RouteLeg FromLeg; // road where the trucks took this fire on their way home; null: they came from the station
            public double FromMetres;
            public RoadPoint FromPlace;
            public StationFleet.Parked[] Garages; // the parked truck that each vehicle was; null: it had no garage
            public bool Out; // its fire is out or gone
            public bool Alarmed; // the alarm lamp of its departure was looked at
            public bool Staying; // its last truck stays on after the fire, and the stay was not ended
        }

        // The front trucks of a crew on its way home, all on one road.
        private struct Front
        {
            public Run Run;
            public int First, Count;
            public RouteLeg Leg;
            public double[] Places; // on the way home
        }

        private readonly List<Run> runs = new List<Run>();
        private readonly HashSet<Crew> decided = new HashSet<Crew>(); // crews that got a trip, or none
        private readonly Queue<(Run Run, bool Home)> routes = new Queue<(Run, bool)>();
        private readonly List<(TruckObject Truck, float Metres)> nearest = new List<(TruckObject, float)>();
        private readonly List<(Vector3 At, float Metres, Beam Lit, Color Colour)> glowing = new List<(Vector3, float, Beam, Color)>(); // trucks with lights on
        private readonly List<RoadTruck> onRoad = new List<RoadTruck>();
        private readonly Dictionary<int, Run> offers = new Dictionary<int, Run>(); // crews of the last question for a new fire
        private readonly WaterJets water = new WaterJets();
        private FireSounds sounds;
        private Action updateSounds, stopSounds;
        private AlarmLamps lamps;
        private Action updateLamps;
        private StationFleet fleet;
        private Action updateFleet;
        private Traffic traffic;
        private Action updateTraffic;
        private TruckGlow glow;
        private double lightClock; // real seconds of the lights: it stands still in pause
        private static int nextId; // the last id of a vehicle, for all trips of the mod

        /// <summary>The trucks and the cars of the game.</summary>
        internal Traffic Traffic => traffic;

        private void Awake()
        {
            fleet = new StationFleet(() => ++nextId, OnTheWay, NotYetLeft);
            updateFleet = fleet.Update;
            traffic = new Traffic(onRoad);
            Traffic.Current = traffic;
            updateTraffic = traffic.Update;
            SGModAPI.TrafficUpdated += UpdateTraffic;
            ModLog.Try("Truck lights", () => glow = TruckGlow.Create(transform));
            lamps = new AlarmLamps(transform);
            updateLamps = lamps.Update;
            sounds = new FireSounds(transform, water);
            updateSounds = sounds.Update;
            stopSounds = sounds.Stop;
            ModLog.Try("Sounds at the fire", FireSounds.Load);
        }

        private void UpdateTraffic() => ModLog.Try("Traffic", updateTraffic);

        /// <summary>Metres from this point to the nearest truck that is on the screen or close to it; infinite without one.</summary>
        internal float NearestMetres(Vector3 eye)
        {
            float nearestMetres = float.PositiveInfinity;
            for (int i = 0; i < runs.Count; i++)
            {
                TruckObject[] trucks = runs[i].Trucks;
                for (int k = 0; k < trucks.Length; k++)
                {
                    if (trucks[k] == null || !trucks[k].Visible) continue;
                    nearestMetres = Mathf.Min(nearestMetres, Vector3.Distance(eye, trucks[k].Root.transform.position));
                }
            }
            return nearestMetres;
        }

        /// <summary>Each frame, after the fires.</summary>
        private void Update()
        {
            if (Time.deltaTime > 0f) lightClock += Time.unscaledDeltaTime;

            List<ActiveFire> fires = FireRunner.Current?.State.Active;
            if (fires == null || !Settings.Current.trucks)
            {
                RemoveAll();
                ModLog.Try("Station trucks", updateFleet);
                return;
            }

            if (fires.Count > 0 || decided.Count > 0) Decide(fires);
            // After the calls of this frame: a truck that leaves now must still be in its garage.
            ModLog.Try("Station trucks", updateFleet);
            ModLog.Try("Station alarm lamp", updateLamps);
            if (runs.Count == 0)
            {
                water.Clear();
                StopSounds();
                ClearGlow();
                return;
            }

            // Before the trips advance: the stay and the gaps must be set when a way home is planned.
            for (int i = 0; i < runs.Count; i++)
            {
                if (!runs[i].Out && !fires.Contains(runs[i].Fire)) FireOut(runs[i].Fire);
            }

            float seconds = Time.deltaTime;
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                Run run = runs[i];
                if (run.Staying) CheckStay(run);
                try
                {
                    for (int k = 0; k < run.OnRoad.Length; k++) run.Trip.SetAhead(k, run.OnRoad[k].Ahead, run.OnRoad[k].AheadSpeed);
                    run.Trip.Advance(seconds, fires.Contains(run.Fire));
                    for (int k = 0; k < run.Garages.Length; k++)
                    {
                        // A truck that is home stands in its garage again, also when the others are still out.
                        if (run.Garages[k] == null || run.Trip.Vehicle(k).Phase != VehiclePhase.Gone) continue;
                        fleet.Return(run.Garages[k]);
                        run.Garages[k] = null;
                    }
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

            Vector3 eye = Metropolis_Camera.cam != null ? Metropolis_Camera.cam.transform.position : Vector3.positiveInfinity;
            nearest.Clear();
            glowing.Clear();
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
            ModLog.Try("Truck lights", ShowGlow);
            ModLog.Try("Fire truck sirens", Sirens);
            water.Draw();
            ModLog.Try("Sounds at the fire", updateSounds); // after the water: it says where trucks spray
        }

        private void StopSounds() => ModLog.Try("Sounds at the fire", stopSounds);

        private void OnDestroy()
        {
            SGModAPI.TrafficUpdated -= UpdateTraffic;
            Traffic.Current = null;
            RemoveAll();
            fleet.Forget();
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

        private void TryStart(ActiveFire fire, Crew crew, double rowStart) => ModLog.Try("Fire trucks", () =>
        {
            if (crew.Near >= 0 && TakeFire(fire, crew, rowStart)) return;

            int engines = crew.Engines, ladders = crew.Ladders;
            double start = rowStart;
            if (crew.Near < 0)
            {
                ModLog.Try("Staying truck", () => TakeStayers(fire, crew, rowStart, ref engines, ref ladders, ref start));
            }
            StartTrip(fire, crew, start, engines, ladders);
        });

        // ---------- after the fire ----------

        // The fire of these trips is out or gone. After a saved fire the last truck of the rearmost crew stays a while, and all
        // trucks leave further apart. Only the picture: the units of the station are free as before.
        private void FireOut(ActiveFire fire)
        {
            foreach (Run run in runs)
            {
                if (run.Fire == fire) run.Out = true;
            }
            ModLog.Try("After the fire", () =>
            {
                // A fire that is removed for another reason than being put out has no aftermath.
                bool lost = fire.Phase != FirePhase.Saved;
                bool applies = Aftermath.Applies(fire.Level, lost, fire.Drill, false);
                var crews = new List<Run>();
                var rowStarts = new List<double>();
                foreach (Run run in runs)
                {
                    if (run.Fire != fire) continue;
                    run.Trip.DepartureGapSeconds = Aftermath.DepartureGapSeconds(applies);
                    if (run.Trip.Count == 0 || run.Trip.Vehicle(run.Trip.Count - 1).Phase == VehiclePhase.Gone) continue;
                    crews.Add(run);
                    rowStarts.Add(run.RowStart);
                }
                int stayer = Aftermath.StayerCrew(rowStarts);
                double extra = Aftermath.ExtraStaySeconds(fire.Level, lost, fire.Drill, false);
                if (stayer < 0 || extra <= 0.0) return;
                crews[stayer].Trip.ExtraStaySeconds = extra;
                crews[stayer].Staying = true;
            });
        }

        // The stay ends when the building or the station of the truck is gone.
        private void CheckStay(Run run)
        {
            try
            {
                if (City.IsSameBuilding(City.Lot(run.FireLot), run.Fire.BuiltMonth) && StationStands(run, run.StationLot)) return;
                run.Staying = false;
                run.Trip.EndExtraStay();
            }
            catch (Exception ex)
            {
                run.Staying = false;
                ModLog.Error("Staying truck", ex);
            }
        }

        // The fastest that a truck that stayed drives to its next fire (108 km/h). Farther than this, it would jump.
        private const double StayerMetresPerSecond = 30.0;

        // A new alert for a station whose truck still stays at an old fire: that truck goes on to the new fire, so it is not seen
        // twice. When it cannot (no road where it stands, or no route), the new crew is drawn without it.
        private void TakeStayers(ActiveFire fire, Crew crew, double rowStart, ref int engines, ref int ladders, ref double start)
        {
            if (!Settings.Current.trucks || fire.NoCover != NoCover.None) return;
            LotUnit lot = City.Lot(fire.LotIndex);
            if (lot == null) return;

            // Trips that are added here are at the end of the list: they are not looked at.
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                Run old = runs[i];
                if (!old.Out || old.Fire == fire || old.Trip.ExtraStaySeconds <= 0.0 || old.There == null) continue;
                if (!StationStands(old, crew.Station)) continue;
                int k = old.Trip.Count - 1;
                VehicleState state = old.Trip.Vehicle(k);
                if (state.Phase != VehiclePhase.OnSite) continue;
                bool ladder = Vehicles.IsLadder(state.Type);
                if ((ladder ? ladders : engines) <= 0) continue;
                TruckObject staying = old.Trucks[k];
                bool down = staying == null || staying.LadderDown;

                double place = state.Distance - state.RouteStart;
                RouteLeg leg = old.There.Legs.Find(l => l.OnRoad && place > l.From && place < l.To);
                // A ladder that is still up, or a way that is too long for the time: the truck does not take the fire.
                bool taken = down && leg != null && Transfer(fire, crew, start, lot, old, k, leg, old.There.Path, new[] { place }, StayerMetresPerSecond);
                if (taken)
                {
                    old.Staying = false;
                    start += RowPlace;
                    ModLog.Info("Fire trucks: a truck that stayed after its fire goes on to the fire in lot " + fire.LotIndex);
                }
                else ModLog.Info("Fire trucks: a truck stays at its old fire, the crew for lot " + fire.LotIndex + " is drawn without it");
                if (ladder) ladders--;
                else engines--;
            }
        }

        // ---------- the vehicles for other mods ----------

        /// <summary>The trucks of a station that are on their way: place, heading, speed and destination. Empty when the trucks are off.</summary>
        internal List<IDictionary<string, object>> FleetOf(int stationLot)
        {
            var list = new List<IDictionary<string, object>>();
            if (!Settings.Current.trucks) return list;

            foreach (Run run in runs)
            {
                if (!StationStands(run, stationLot)) continue;
                for (int k = 0; k < run.Trip.Count; k++)
                {
                    VehicleState state = run.Trip.Vehicle(k);
                    if (!Listed(state)) continue;

                    bool waits = state.Phase == VehiclePhase.Ready;
                    RoadPoint at = state.Path.At(state.Distance);
                    RoadPoint direction = state.Path.At(state.Distance + 2.0) - state.Path.At(state.Distance - 2.0);
                    double speed = state.Phase == VehiclePhase.OnSite || waits ? 0.0 : run.OnRoad[k].Speed;
                    int destination = waits ? -1 : state.Phase == VehiclePhase.Returning ? stationLot : run.FireLot;
                    list.Add(SharedLists.Vehicle(run.Ids[k], stationLot, state.Type.Id, Texts.Get("fd_vehicle_" + state.Type.Id),
                        SharedLists.StateOf(state.Phase), (float)at.X, (float)at.Y, (float)at.Z,
                        SharedLists.Heading(direction.X, direction.Z), (float)speed, destination));
                }
            }
            foreach (StationFleet.Parked truck in fleet.Of(stationLot))
            {
                list.Add(SharedLists.Vehicle(truck.Id, stationLot, truck.Type.Id, Texts.Get("fd_vehicle_" + truck.Type.Id),
                    SharedLists.StateOf(VehiclePhase.Ready), (float)truck.Place.X, (float)truck.Place.Y, (float)truck.Place.Z,
                    SharedLists.Heading(truck.Direction.X, truck.Direction.Z), 0f, -1));
            }
            return list;
        }

        /// <summary>The rest of the way of a truck that drives to its fire, or on its way home. Empty when it stands at the fire, or is unknown.</summary>
        internal float[] RouteOf(int stationLot, int id)
        {
            if (!Settings.Current.trucks) return Array.Empty<float>();

            foreach (Run run in runs)
            {
                if (!StationStands(run, stationLot)) continue;
                for (int k = 0; k < run.Trip.Count; k++)
                {
                    if (run.Ids[k] != id) continue;

                    VehicleState state = run.Trip.Vehicle(k);
                    if (!Listed(state)) continue; // an older run: the same truck can be out again in a newer one
                    if (state.Phase == VehiclePhase.Driving)
                    {
                        // A trip from the station stops each truck at its place. A trip from the road: the end of the way.
                        double stop = run.FromLeg == null ? run.Trip.StopOf(k) + state.RouteStart : double.PositiveInfinity;
                        return SharedLists.Rest(state.Path, state.Distance, stop);
                    }
                    return state.Phase == VehiclePhase.Returning ? SharedLists.Rest(state.Path, state.Distance) : Array.Empty<float>();
                }
            }
            return Array.Empty<float>();
        }

        /// <summary>How many vehicles <see cref="FleetOf"/> gives for this station, without making them.</summary>
        internal int OutOf(int stationLot)
        {
            if (!Settings.Current.trucks) return 0;

            int count = 0;
            foreach (Run run in runs)
            {
                if (!StationStands(run, stationLot)) continue;
                for (int k = 0; k < run.Trip.Count; k++)
                {
                    VehicleState state = run.Trip.Vehicle(k);
                    if (Listed(state) && state.Phase != VehiclePhase.Ready) count++;
                }
            }
            return count;
        }

        // Vehicles of one kind of a station that are not home yet: those still in their garage count too.
        private int OnTheWay(int stationLot, bool ladder)
        {
            int count = 0;
            foreach (Run run in runs)
            {
                if (run.StationLot != stationLot) continue;
                for (int k = 0; k < run.Trip.Count; k++)
                {
                    VehicleState state = run.Trip.Vehicle(k);
                    if (state.Phase != VehiclePhase.Gone && Vehicles.IsLadder(state.Type) == ladder) count++;
                }
            }
            return count;
        }

        // Vehicles of one kind of crews of a station that are called but have not left: they are busy, and still in their garages.
        private int NotYetLeft(int stationLot, bool ladder)
        {
            List<ActiveFire> fires = FireRunner.Current?.State.Active;
            if (fires == null) return 0;

            int count = 0;
            foreach (ActiveFire fire in fires)
            {
                foreach (Crew crew in fire.Crews)
                {
                    if (crew.Station == stationLot && crew.Near < 0 && !decided.Contains(crew)) count += ladder ? crew.Ladders : crew.Engines;
                }
            }
            return count;
        }

        // The station of a trip is still the same building: its trucks are listed.
        private static bool StationStands(Run run, int stationLot)
        {
            if (run.StationLot != stationLot) return false;
            LotUnit station = City.Lot(stationLot);
            return station != null && station.serviceType == ServiceType.Fire && station.data.builtMonth == run.StationBuilt;
        }

        // A vehicle in the list has a state of the contract and a path.
        private static bool Listed(VehicleState state) => SharedLists.StateOf(state.Phase) != null && state.Path != null;

        // ---------- a new fire near a crew that drives home ----------

        /// <summary>The crews that drive home now, with the seconds that they need to a new fire. The nearest ones only: each one needs a route.</summary>
        internal IReadOnlyList<NearOffer> Near(LotUnit lot)
        {
            offers.Clear();
            if (!Settings.Current.trucks || runs.Count == 0) return null;

            Vector3 centre = lot.data.center;
            var fronts = new List<(Front Front, double Metres)>();
            foreach (Run run in runs)
            {
                if (!TryFront(run, out Front front)) continue;
                RoadPoint at = run.Home.Path.At(front.Places[0]);
                double x = at.X - centre.x, z = at.Z - centre.z;
                fronts.Add((front, Math.Sqrt(x * x + z * z)));
            }
            fronts.Sort((a, b) => a.Metres.CompareTo(b.Metres));

            var result = new List<NearOffer>();
            for (int i = 0; i < fronts.Count && i < NearCrews; i++)
            {
                Front front = fronts[i].Front;
                int last = front.Count - 1, ladders = 0;
                Route route = RouteFinder.FindFrom(front.Leg, front.Places[last], front.Run.Home.Path.At(front.Places[last]), lot, false, 0.0);
                if (route == null) continue;
                for (int k = 0; k < front.Count; k++)
                {
                    if (Vehicles.IsLadder(front.Run.Trip.Vehicle(front.First + k).Type)) ladders++;
                }
                double metres = Math.Max(0.0, route.Path.Length - (front.Places[0] - front.Places[last]));
                offers[i] = front.Run;
                result.Add(new NearOffer(i, front.Run.StationLot, front.Count - ladders, ladders, TurnSeconds + metres / NearSpeed));
            }
            return result;
        }

        // The first trucks of a crew, when they are on their way home on one road.
        private static bool TryFront(Run run, out Front front)
        {
            front = default;
            if (run.Home == null) return false;
            int first = 0;
            while (first < run.Trip.Count && run.Trip.Vehicle(first).Phase == VehiclePhase.Gone) first++;

            var places = new List<double>();
            RouteLeg leg = null;
            for (int k = first; k < run.Trip.Count; k++)
            {
                VehicleState state = run.Trip.Vehicle(k);
                if (state.Phase != VehiclePhase.Returning) break;
                double place = state.Distance - state.RouteStart; // negative: still in the curve to the way home
                if (leg == null) leg = run.Home.Legs.Find(l => l.OnRoad && place > l.From && place < l.To);
                if (leg == null || place <= leg.From || place >= leg.To) break;
                places.Add(place);
            }
            if (places.Count == 0) return false;
            front = new Front { Run = run, First = first, Count = places.Count, Leg = leg, Places = places.ToArray() };
            return true;
        }

        // The trucks leave their old trip and drive to the new fire from the place where they are. False: they cannot.
        private bool TakeFire(ActiveFire fire, Crew crew, double rowStart)
        {
            if (!offers.TryGetValue(crew.Near, out Run old) || !runs.Contains(old) || !TryFront(old, out Front front)) return false;
            LotUnit lot = City.Lot(fire.LotIndex);
            if (lot == null) return false;

            int count = Math.Min(front.Count, crew.Engines + crew.Ladders);
            var places = new double[count];
            Array.Copy(front.Places, places, count);
            if (!Transfer(fire, crew, rowStart, lot, old, front.First, front.Leg, old.Home.Path, places)) return false;
            ModLog.Info("Fire trucks: " + count + " on their way home take the fire in lot " + fire.LotIndex);
            return true;
        }

        // Vehicles of an old trip, from the number "first" on, start a new trip from where they are on a road. "places" are their
        // metres on "path", the first vehicle the furthest. False: no route, the old trip is not changed.
        private bool Transfer(ActiveFire fire, Crew crew, double rowStart, LotUnit lot, Run old, int first, RouteLeg leg, RoadPath path,
            double[] places, double mostMetresPerSecond = double.PositiveInfinity)
        {
            int count = places.Length;
            double rear = places[count - 1];
            var types = new List<VehicleType>();
            var behind = new List<double>();
            for (int k = 0; k < count; k++)
            {
                types.Add(old.Trip.Vehicle(first + k).Type);
                behind.Add(places[k] - rear);
            }
            double drive = crew.Arrival - fire.Elapsed;
            var run = new Run
            {
                Fire = fire,
                StationLot = old.StationLot,
                StationBuilt = old.StationBuilt,
                FireLot = fire.LotIndex,
                Ids = new int[count],
                Trip = new Trip(types, 0.0, drive, rowStart),
                Arrival = drive,
                RowStart = rowStart,
                Trucks = new TruckObject[count],
                Garages = new StationFleet.Parked[count],
                OnRoad = new RoadTruck[count],
                FromLeg = leg,
                FromMetres = rear,
                FromPlace = path.At(rear),
            };
            for (int k = 0; k < count; k++) run.OnRoad[k] = new RoadTruck { Length = types[k].Length };

            double[] stops = FindWayThere(run, null, lot);
            if (run.There == null) return false;
            if (run.There.Path.Length - rowStart - behind[0] > mostMetresPerSecond * drive) return false;
            run.Trip.StartOnRoad(behind);
            run.Trip.SetWayThere(run.There.Path, stops, run.Junctions);

            for (int k = 0; k < count; k++)
            {
                int from = first + k;
                run.Ids[k] = old.Ids[from];
                run.Trucks[k] = old.Trucks[from];
                run.Garages[k] = old.Garages[from];
                old.Trucks[from] = null;
                old.Garages[from] = null;
                onRoad.Remove(old.OnRoad[from]);
                old.OnRoad[from] = new RoadTruck { Length = types[k].Length }; // hidden
                onRoad.Add(run.OnRoad[k]);
                old.Trip.Release(from);
            }
            runs.Add(run);
            return true;
        }

        // A new trip for a fire with a station and no cover of the game: its vehicles, its place in the row and its route.
        private void StartTrip(ActiveFire fire, Crew crew, double rowStart, int engines, int ladders)
        {
            if (!Settings.Current.trucks || fire.NoCover != NoCover.None) return;

            LotUnit station = City.Lot(crew.Station);
            if (station == null || TrafficManager.ServiceVehicleAgentType(station) != NoVehicle) return;

            LotUnit lot = City.Lot(fire.LotIndex);
            if (lot == null) return;

            IReadOnlyList<VehicleType> types = Vehicles.For(new FireCall(City.KindOf(lot), lot.data.floorsReal, engines, ladders));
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
                Ids = new int[chosen.Count],
                Trip = new Trip(chosen, fire.Elapsed - crew.Departure, crew.Arrival - crew.Departure, rowStart),
                Arrival = crew.Arrival - crew.Departure,
                RowStart = rowStart,
                Trucks = new TruckObject[chosen.Count],
                Garages = new StationFleet.Parked[chosen.Count],
                OnRoad = new RoadTruck[chosen.Count],
            };
            for (int k = 0; k < chosen.Count; k++)
            {
                run.OnRoad[k] = new RoadTruck { Length = chosen[k].Length };
                onRoad.Add(run.OnRoad[k]);
                StationFleet.Parked parked = fleet.Take(crew.Station, chosen[k]);
                if (parked != null)
                {
                    // The same truck drives out of its garage.
                    run.Garages[k] = parked;
                    run.Ids[k] = parked.Id;
                    run.Trucks[k] = parked.Truck;
                    run.Trip.SetGarage(k, parked.Place, parked.Direction);
                    continue;
                }
                run.Ids[k] = ++nextId;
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
                run.There = run.FromLeg != null
                    ? RouteFinder.FindFrom(run.FromLeg, run.FromMetres, run.FromPlace, lot, Settings.Current.giveWay, row)
                    : RouteFinder.Find(station, lot, null, Settings.Current.giveWay, row);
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
                run.Junctions = junctions;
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
                    run.Trip.SetWayThere(run.There?.Path, stops, run.Junctions);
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

                // In its garage, before the route is known: it stays where it stands.
                if (state.Phase == VehiclePhase.Ready && state.Path == null) continue;

                if (state.Path == null || state.Phase == VehiclePhase.Waiting || state.Phase == VehiclePhase.Gone)
                {
                    truck.Visible = false;
                    continue;
                }

                truck.Place(state.Path, state.Distance);
                if (!run.Alarmed && state.Phase == VehiclePhase.Driving && run.Garages[k] != null && run.Trip.HasGarageWay(k))
                {
                    Alarm(run, run.Garages[k], truck);
                }
                float metres = Vector3.Distance(eye, truck.Root.transform.position);
                truck.Visible = metres <= ViewMetres;
                if (truck.Visible) Light(truck, state.Phase, metres);
                if (state.Phase == VehiclePhase.Driving && run.Trip.Vehicle(k).Type.HasSiren && metres <= SirenMetres)
                {
                    nearest.Add((truck, metres));
                }
                if (state.Phase == VehiclePhase.OnSite) AtFire(run, k, truck, metres);
                else truck.StowLadder(); // it drives: the ladder is never up on the road
            }

            if (run.Trip.IsOver) Remove(run);
        }

        // The first truck of a crew drives out of a garage: the lamp above that door, one for each departure.
        private void Alarm(Run run, StationFleet.Parked garage, TruckObject truck)
        {
            // A trip that starts far from the garage (a loaded city) has left already.
            Vector3 place = new Vector3((float)garage.Place.X, (float)garage.Place.Y, (float)garage.Place.Z);
            if ((truck.Root.transform.position - place).sqrMagnitude > AlarmLamp.DoorMetres * AlarmLamp.DoorMetres) return;
            run.Alarmed = true;
            ShowAlarm(garage);
        }

        // A method of its own: its lambda costs memory only here.
        private void ShowAlarm(StationFleet.Parked garage) => ModLog.Try("Station alarm lamp", () => lamps.Add(garage));

        // A truck at its fire: its ladder, when it has one, and its water. A ladder gives water only when it is up.
        private void AtFire(Run run, int k, TruckObject truck, float metres)
        {
            int number = k + (int)(run.RowStart / RowPlace);
            LadderWater from = truck.HasLadder ? WorkLadder(run, truck, number, metres) : LadderWater.Roof;
            if (from == LadderWater.None || !truck.Visible
                || !FireRunner.Current.TryGetTarget(run.Fire, truck.Root.transform.position, number, out Vector3 target)) return;
            if (from == LadderWater.Tip) water.Want(truck, truck.LadderTip, target, metres, 0f); // the crew was ready while it rose
            else if (truck.HasLadder && truck.WaterGoesOn) water.Want(truck, truck.Nozzle, target, metres, 0f);
            else water.Want(truck, truck.Nozzle, target, metres);
        }

        // One frame of the ladder. An error takes the ladder of this truck out of work: it stays stowed, the water comes from the roof.
        private LadderWater WorkLadder(Run run, TruckObject truck, int number, float metres)
        {
            try
            {
                if (truck.NeedsWall && !run.Out
                    && FireRunner.Current.TryGetTarget(run.Fire, truck.Root.transform.position, number, out Vector3 wall)
                    && FireRunner.Current.TryGetHeight(run.Fire, out float height))
                {
                    truck.SetWall(wall, height);
                }
                return truck.WorkLadder(Time.deltaTime, run.Out, LadderPose.IsFar(metres, EffectsRules.LadderFarMetres(Settings.Current.effectsQuality)));
            }
            catch (Exception ex)
            {
                ModLog.Error("Ladder", ex);
                ModLog.Try("Ladder", truck.DropLadder);
                return LadderWater.Roof;
            }
        }

        // The beams of a visible truck: its own flash cycle on the road and at the fire, both off in the other phases.
        private void Light(TruckObject truck, VehiclePhase phase, float metres)
        {
            if (phase != VehiclePhase.Ready && phase != VehiclePhase.Driving && phase != VehiclePhase.OnSite)
            {
                truck.Light(Beam.Off, Beam.Off);
                return;
            }

            LightBar.At(lightClock + truck.LightPhase, phase == VehiclePhase.OnSite, out Beam left, out Beam right);
            truck.Light(left, right);
            Beam lit = left != Beam.Off ? left : right;
            glowing.Add((truck.Root.transform.TransformPoint(truck.LightAt), metres, lit, truck.ColourOf(lit)));
        }

        // The glow of the nearest trucks with lights on. Sorted by distance: the glow takes the first ones.
        private void ShowGlow()
        {
            glowing.Sort((a, b) => a.Metres.CompareTo(b.Metres));
            glow?.Show(glowing);
        }

        private void ClearGlow() => ModLog.Try("Truck lights", () => glow?.Clear());

        /// <summary>Truck lights switched on in the last frame: they count against the light budget of the fires.</summary>
        internal int LitTruckLights => glow == null ? 0 : glow.Switched;

        // True when truck k and the one behind it have only the normal space between them.
        private static bool Together(Run run, int k) =>
            run.Trip.StopOf(k) - run.Trip.StopOf(k + 1) < (run.OnRoad[k].Length + run.OnRoad[k + 1].Length) / 2.0 + TruckRow.Space + 1.0;

        private static double ClearSeconds(Run run) =>
            run.There.Path.Length <= Traffic.NearMetres ? Traffic.NearStartSeconds : Traffic.StartSeconds;

        // Not on the road yet: it waits for its turn, or its crew gets ready in the garage.
        private static bool StillHome(VehicleState state) => state.Phase == VehiclePhase.Waiting || state.Phase == VehiclePhase.Ready;

        // The place of a truck in the traffic of the game, on the route that it follows now.
        private static void PutInTraffic(Run run, int index, VehicleState state)
        {
            RoadTruck road = run.OnRoad[index];
            TruckRole role = TruckRole.Hidden;
            if (Settings.Current.giveWay && state.Path != null)
            {
                if (StillHome(state) && run.Trip.SecondsToLeave(index) < ClearSeconds(run)) role = TruckRole.Emergency;
                else if (state.Phase == VehiclePhase.Driving) role = TruckRole.Emergency;
                else if (state.Phase == VehiclePhase.OnSite) role = TruckRole.Standing;
                else if (state.Phase == VehiclePhase.Returning) role = TruckRole.Normal;
            }

            Route route = role == TruckRole.Normal ? run.Home : run.There;
            double place = state.Distance - state.RouteStart;
            if (state.Phase == VehiclePhase.Ready) place = Math.Max(0.0, place);
            float seconds = Time.deltaTime;
            if (seconds > 0f)
            {
                road.Speed = role == road.Role && route == road.Route ? Math.Abs(place - road.Place) / seconds : 0.0;
                if (road.Speed > MostSpeed) road.Speed = 0.0; // put there by the load of a city, not driven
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
            road.Leaving = StillHome(state);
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
            foreach (StationFleet.Parked garage in run.Garages) fleet.Return(garage);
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
            water.Clear();
            StopSounds();
            lamps.Clear();
            ClearGlow();
            fleet.Clear();
            runs.Clear();
            offers.Clear();
            routes.Clear();
            decided.Clear();
            nearest.Clear();
            glowing.Clear();
            onRoad.Clear();
        }
    }
}
