using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>
    /// 1.8.0: reads the vehicles that other mods publish through AppDomain slots (Fire Department's fire trucks).
    /// Looked up at each use, so the load order does not matter. Pure logic: no game types.
    /// </summary>
    public sealed class OutsideFleet
    {
        public const string FleetSlot = "citystate.fleet.v1";
        public const string RouteSlot = "citystate.fleet.route.v1";
        public const string TotalSlot = "citystate.fleet.total.v1";
        public const int FirstIndex = 1_000_000_000;
        public const int MaxFailures = 3;

        private readonly Func<string, object> slot;
        private readonly Action<string> log;
        private readonly Dictionary<(string, int), int> numbers = new();
        private readonly Dictionary<(string, int), List<VehicleSnapshot>> lastGood = new();
        private readonly Dictionary<(string, int), int> failures = new();
        private readonly HashSet<string> logged = new();
        private int nextIndex = FirstIndex;

        public OutsideFleet(Func<string, object> slot = null, Action<string> log = null)
        {
            this.slot = slot ?? (name => AppDomain.CurrentDomain.GetData(name));
            this.log = log;
        }

        /// <summary>True when the fleet slot has the right type and at least one mod in it.</summary>
        public bool Published => FleetMods() != null;

        /// <summary>True when the total slot has the right type and at least one mod in it.</summary>
        public bool HasTotals
        {
            get
            {
                try
                {
                    return slot(TotalSlot) is IDictionary<string, Func<int, int>> totals && totals.Count > 0;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>The vehicles of every station, from every mod. Empty when nothing is published.</summary>
        public IReadOnlyList<VehicleSnapshot> Read(IEnumerable<int> stationLots, FleetKind kind)
        {
            var result = new List<VehicleSnapshot>();
            var mods = FleetMods();
            if (mods == null || stationLots == null)
            {
                return result;
            }

            var lots = new List<int>(stationLots);
            var seen = new HashSet<(string, int)>();
            foreach (KeyValuePair<string, Func<int, IList<IDictionary<string, object>>>> mod in mods)
            {
                foreach (int station in lots)
                {
                    var key = (mod.Key, station);
                    List<VehicleSnapshot> parsed;
                    try
                    {
                        IList<IDictionary<string, object>> raw = mod.Value(station);
                        parsed = new List<VehicleSnapshot>();
                        if (raw != null)
                        {
                            foreach (IDictionary<string, object> item in new List<IDictionary<string, object>>(raw))
                            {
                                VehicleSnapshot? v = Parse(mod.Key, kind, item);
                                if (v.HasValue)
                                {
                                    parsed.Add(v.Value);
                                }
                            }
                        }

                        failures[key] = 0;
                        lastGood[key] = parsed;
                    }
                    catch (Exception e)
                    {
                        int count = (failures.TryGetValue(key, out int f) ? f : 0) + 1;
                        failures[key] = count;
                        LogOnce(mod.Key, e);
                        if (count > MaxFailures || !lastGood.TryGetValue(key, out parsed))
                        {
                            continue;
                        }
                    }

                    foreach (VehicleSnapshot v in parsed)
                    {
                        if (seen.Add((v.Outside.ModId, v.Outside.Id)))
                        {
                            result.Add(v);
                        }
                    }
                }
            }

            return result;
        }

        /// <summary>The route of a vehicle of another mod: points in world metres. Empty when there is none or it is broken.</summary>
        public IReadOnlyList<MapPoint> RouteOf(VehicleSnapshot v)
        {
            var empty = new MapPoint[0];
            if (!v.IsOutside)
            {
                return empty;
            }

            try
            {
                if (!(slot(RouteSlot) is IDictionary<string, Func<int, int, float[]>> routes)
                    || !routes.TryGetValue(v.Outside.ModId, out Func<int, int, float[]> route))
                {
                    return empty;
                }

                float[] raw = route(v.OwnerLot, v.Outside.Id);
                if (raw == null || raw.Length % 3 != 0 || raw.Length < 6)
                {
                    return empty;
                }

                for (int i = 0; i < raw.Length; i++)
                {
                    if (float.IsNaN(raw[i]) || float.IsInfinity(raw[i]))
                    {
                        return empty;
                    }
                }

                var points = new MapPoint[raw.Length / 3];
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = new MapPoint(raw[i * 3], raw[(i * 3) + 1], raw[(i * 3) + 2]);
                }

                return points;
            }
            catch (Exception e)
            {
                LogOnce(v.Outside.ModId, e);
                return empty;
            }
        }

        /// <summary>The vehicles a station has, from every mod that publishes totals. A failing mod counts 0.</summary>
        public int TotalOf(int stationLot)
        {
            if (!(slot(TotalSlot) is IDictionary<string, Func<int, int>> totals))
            {
                return 0;
            }

            int sum = 0;
            foreach (KeyValuePair<string, Func<int, int>> mod in new List<KeyValuePair<string, Func<int, int>>>(totals))
            {
                try
                {
                    sum += Math.Max(0, mod.Value(stationLot));
                }
                catch (Exception e)
                {
                    LogOnce(mod.Key, e);
                }
            }

            return sum;
        }

        /// <summary>City load or unload: the numbers, the last reads and the failures start again.</summary>
        public void Reset()
        {
            numbers.Clear();
            lastGood.Clear();
            failures.Clear();
            logged.Clear();
        }

        private IList<KeyValuePair<string, Func<int, IList<IDictionary<string, object>>>>> FleetMods()
        {
            try
            {
                if (!(slot(FleetSlot) is IDictionary<string, Func<int, IList<IDictionary<string, object>>>> mods) || mods.Count == 0)
                {
                    return null;
                }

                return new List<KeyValuePair<string, Func<int, IList<IDictionary<string, object>>>>>(mods);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private VehicleSnapshot? Parse(string modId, FleetKind kind, IDictionary<string, object> d)
        {
            if (d == null
                || !TryInt(Get(d, "id"), out int id)
                || !TryFloat(Get(d, "x"), out float x)
                || !TryFloat(Get(d, "y"), out float y)
                || !TryFloat(Get(d, "z"), out float z)
                || !TryInt(Get(d, "station"), out int station)
                || !VehiclePositionCheck.IsValidPosition(x, y, z))
            {
                return null;
            }

            string name = Get(d, "name") as string ?? string.Empty;
            string stateText = Get(d, "state") as string ?? "driving";
            float heading = TryFloat(Get(d, "heading"), out float h) ? h : 0f;
            float speed = TryFloat(Get(d, "speed"), out float s) ? Math.Max(0f, s) : 0f;
            int destination = TryInt(Get(d, "destination"), out int dest) ? dest : -1;

            (VehicleState state, bool returning) = StateOf(stateText, speed);
            var outside = new OutsideVehicle(modId, id, name, destination, returning);
            return new VehicleSnapshot(IndexOf(modId, id), kind, station, x, y, z, heading, state, speed, -1, -1, 0, outside);
        }

        /// <summary>The state the mod shows (DESIGN 3.1). A speed below 0.1 m/s is "stopped".</summary>
        private static (VehicleState, bool) StateOf(string stateText, float speed)
        {
            bool moving = speed >= VehicleStates.StoppedSpeed;
            switch (stateText)
            {
                case "station": return (VehicleState.Parked, false);
                case "onsite": return (VehicleState.OnScene, false);
                case "returning": return (moving ? VehicleState.Moving : VehicleState.Waiting, true);
                default: return (moving ? VehicleState.Moving : VehicleState.Waiting, false);
            }
        }

        private int IndexOf(string modId, int id)
        {
            var key = (modId, id);
            if (!numbers.TryGetValue(key, out int index))
            {
                index = nextIndex++;
                numbers[key] = index;
            }

            return index;
        }

        private void LogOnce(string modId, Exception e)
        {
            if (log == null || !logged.Add(modId))
            {
                return;
            }

            log("Outside fleet " + modId + ": " + e.GetType().Name + ": " + e.Message);
        }

        private static object Get(IDictionary<string, object> d, string key)
        {
            return d.TryGetValue(key, out object value) ? value : null;
        }

        private static bool TryFloat(object o, out float value)
        {
            value = 0f;
            double d;
            switch (o)
            {
                case int i: d = i; break;
                case long l: d = l; break;
                case float f: d = f; break;
                case double db: d = db; break;
                default: return false;
            }

            if (double.IsNaN(d) || double.IsInfinity(d))
            {
                return false;
            }

            value = (float)d;
            return true;
        }

        private static bool TryInt(object o, out int value)
        {
            value = 0;
            // Never through a float: above 16,777,216 a float mixes up neighbour numbers.
            double d;
            switch (o)
            {
                case int i: value = i; return true;
                case long l: d = l; break;
                case float f: d = f; break;
                case double db: d = db; break;
                default: return false;
            }

            if (double.IsNaN(d) || d != Math.Floor(d) || d > int.MaxValue || d < int.MinValue)
            {
                return false;
            }

            value = (int)d;
            return true;
        }
    }
}
