using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// Reads the transit lines that other mods publish (the ferry lines of City Transit), key "citystate.transit.v1" of the application
    /// domain: mod ID to a function that returns one dictionary for each line. Only .NET types. Looked up at each read, so the load
    /// order does not matter. Without the key the result is empty and the mod shows nothing about ferries. Never throws. No game types.
    /// </summary>
    public sealed class OutsideTransit
    {
        public const string Slot = "citystate.transit.v1";
        public const string HouseholdSlot = "citystate.transit.household.v1";

        /// <summary>The ids of these lines on the map. Far from the game's line ids and from the vehicles of <c>OutsideFleet</c>.</summary>
        public const int FirstId = 1_500_000_000;

        /// <summary>Failed reads in a row that keep the last good lines of a mod.</summary>
        public const int MaxFailures = 3;

        public const int MaxLines = 200;
        public const int MaxStops = 50;
        public const int MaxPoints = 5000;
        public const int MaxName = 40;

        private const float FarthestMeters = 1_000_000f;

        private readonly Func<string, object> slot;
        private readonly Action<string> log;
        private readonly Dictionary<string, int> ids = new();
        private readonly Dictionary<string, List<OutsideLine>> lastGood = new();
        private readonly Dictionary<string, int> failures = new();
        private readonly HashSet<string> logged = new();
        private int nextId = FirstId;

        public OutsideTransit(Func<string, object> slot = null, Action<string> log = null)
        {
            this.slot = slot ?? (name => AppDomain.CurrentDomain.GetData(name));
            this.log = log;
        }

        /// <summary>True when the last <see cref="Read"/> found a mod that publishes lines, and every one of them answered.</summary>
        public bool Complete { get; private set; }

        /// <summary>The ferry lines of every mod, by their number. Empty when no mod publishes any.</summary>
        public IReadOnlyList<OutsideLine> Read()
        {
            var result = new List<OutsideLine>();
            Complete = false;
            List<KeyValuePair<string, Func<IList<IDictionary<string, object>>>>> mods;
            try
            {
                if (!(slot(Slot) is IDictionary<string, Func<IList<IDictionary<string, object>>>> published))
                {
                    return result;
                }
                mods = published.ToList();
                Complete = mods.Count > 0;
            }
            catch (Exception e)
            {
                LogOnce(Slot, e);
                return result;
            }

            foreach (KeyValuePair<string, Func<IList<IDictionary<string, object>>>> mod in mods)
            {
                try
                {
                    var lines = new List<OutsideLine>();
                    var seen = new HashSet<string>();
                    foreach (IDictionary<string, object> raw in (mod.Value() ?? new List<IDictionary<string, object>>()).Take(MaxLines))
                    {
                        OutsideLine line = Parse(mod.Key, raw, lines.Count + 1);
                        if (line != null && seen.Add(line.Key))
                        {
                            lines.Add(line);
                        }
                    }
                    failures[mod.Key] = 0;
                    lastGood[mod.Key] = lines;
                    result.AddRange(lines);
                }
                catch (Exception e)
                {
                    Complete = false;
                    int count = (failures.TryGetValue(mod.Key, out int before) ? before : 0) + 1;
                    failures[mod.Key] = count;
                    LogOnce(mod.Key, e);
                    if (count <= MaxFailures && lastGood.TryGetValue(mod.Key, out List<OutsideLine> kept))
                    {
                        result.AddRange(kept);
                    }
                }
            }
            return result.OrderBy(l => l.Shape.Number).ToList();
        }

        /// <summary>
        /// True when the trip to work of a household is by ferry. <paramref name="path"/>: LotHousehold.workPathIndex. The game counts these
        /// households as bus riders. Called for the one household of the home card, never for the whole city.
        /// </summary>
        public bool IsFerryTrip(int path)
        {
            try
            {
                if (path < 0 || !(slot(HouseholdSlot) is IDictionary<string, Func<int, bool>> mods))
                {
                    return false;
                }
                return mods.Values.ToList().Any(byFerry => byFerry != null && byFerry(path));
            }
            catch (Exception e)
            {
                LogOnce(HouseholdSlot, e);
                return false;
            }
        }

        /// <summary>A city loads or unloads: the ids, the last reads and the failures start again.</summary>
        public void Reset()
        {
            ids.Clear();
            lastGood.Clear();
            failures.Clear();
            logged.Clear();
        }

        /// <summary>One line, or null when it has no id, it is not a ferry line, or it has no valid stop.</summary>
        private OutsideLine Parse(string modId, IDictionary<string, object> d, int place)
        {
            if (d == null || !(Whole(d, "id") is int id) || !string.Equals(Get(d, "mode") as string, "ferry", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            List<OutsideStop> stops = StopsOf(Get(d, "stops"));
            if (stops.Count == 0)
            {
                return null;
            }

            string key = modId + ":" + id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!ids.TryGetValue(key, out int shapeId))
            {
                shapeId = nextId++;
                ids[key] = shapeId;
            }

            OutsideLineState state = StateOf(Get(d, "state") as string);
            List<MapPoint> route = RouteOf(Get(d, "route"));
            List<MapPoint> places = stops.Select(s => s.At).ToList();
            (float R, float G, float B) colour = Number(d, "r") is double r && Number(d, "g") is double g && Number(d, "b") is double b
                ? (Part(r), Part(g), Part(b))
                : (0.10f, 0.55f, 0.75f);
            return new OutsideLine
            {
                Key = key,
                ModId = modId,
                State = state,
                Name = NameOf(d),
                Shape = new TransitLine
                {
                    Id = shapeId,
                    Mode = TransitMode.Ferry,
                    Number = Whole(d, "number") is int number && number > 0 ? number : place,
                    R = colour.R,
                    G = colour.G,
                    B = colour.B,
                    Points = route,   // Without a route no line is drawn: a straight line could cross land
                    Stops = places,
                    ShapeStamp = StampOf(route, places, colour),
                },
                Stops = stops,
                Closing = Get(d, "closing") is bool closing && closing,
                Riders = Count(d, "riders"),
                Waiting = Count(d, "waiting"),
                OnBoard = Count(d, "onBoard"),
                Vehicles = Count(d, "vehicles"),
                Capacity = Count(d, "capacity"),
                Cost = Positive(d, "cost"),
                Income = Positive(d, "income"),
                Free = Get(d, "free") is bool free && free,
                IntervalSeconds = Positive(d, "intervalSeconds"),
                LengthMeters = Positive(d, "lengthMeters"),
            };
        }

        private static OutsideLineState StateOf(string text)
        {
            switch (text)
            {
                case "running": return OutsideLineState.Running;
                case "noRoute": return OutsideLineState.NoRoute;
                default: return OutsideLineState.Paused;
            }
        }

        private static List<OutsideStop> StopsOf(object raw)
        {
            var stops = new List<OutsideStop>();
            if (!(raw is IEnumerable<IDictionary<string, object>> list))
            {
                return stops;
            }
            foreach (IDictionary<string, object> d in list.Take(MaxStops))
            {
                if (d != null && Whole(d, "id") is int id && Number(d, "x") is double x && Number(d, "y") is double y && Number(d, "z") is double z
                    && Place(x, y, z, out MapPoint at))
                {
                    stops.Add(new OutsideStop
                    {
                        Id = id,
                        Name = NameOf(d),
                        At = at,
                        Connected = Get(d, "connected") is bool connected ? connected : (bool?)null,
                        Open = Get(d, "open") is bool open ? open : (bool?)null,
                    });
                }
            }
            return stops;
        }

        /// <summary>x, y, z of each point. Empty when one number is wrong: half a route would be a wrong line.</summary>
        private static List<MapPoint> RouteOf(object raw)
        {
            var points = new List<MapPoint>();
            if (!(raw is float[] numbers) || numbers.Length < 6 || numbers.Length % 3 != 0 || numbers.Length > MaxPoints * 3)
            {
                return points;
            }
            for (int i = 0; i < numbers.Length; i += 3)
            {
                if (!Place(numbers[i], numbers[i + 1], numbers[i + 2], out MapPoint at))
                {
                    return new List<MapPoint>();
                }
                points.Add(at);
            }
            return points;
        }

        private static bool Place(double x, double y, double z, out MapPoint at)
        {
            bool valid = Math.Abs(x) < FarthestMeters && Math.Abs(y) < FarthestMeters && Math.Abs(z) < FarthestMeters;   // NaN is never smaller
            at = valid ? new MapPoint((float)x, (float)y, (float)z) : default;
            return valid;
        }

        /// <summary>Changes when a point, a stop or the colour changes: the map draws the line again only then. Never 0.</summary>
        private static int StampOf(List<MapPoint> route, List<MapPoint> stops, (float R, float G, float B) colour)
        {
            unchecked
            {
                int hash = (17 * 31) + colour.GetHashCode();
                foreach (MapPoint p in route.Concat(stops))
                {
                    hash = (((hash * 31) + p.X.GetHashCode()) * 31) + p.Z.GetHashCode();
                    hash = (hash * 31) + p.Y.GetHashCode();
                }
                return hash == 0 ? 1 : hash;
            }
        }

        /// <summary>One line without tags, at most <see cref="MaxName"/> letters. Null when nothing is left.</summary>
        private static string NameOf(IDictionary<string, object> d)
        {
            if (!(Get(d, "name") is string text))
            {
                return null;
            }
            string name = new string(text.Where(c => c != '<' && c != '>').Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            return name.Length == 0 ? null : name.Length > MaxName ? name.Substring(0, MaxName - 1) + "…" : name;
        }

        private static float Part(double value) => (float)Math.Max(0.0, Math.Min(1.0, value));

        private static object Get(IDictionary<string, object> d, string key) => d.TryGetValue(key, out object value) ? value : null;

        private static double? Number(IDictionary<string, object> d, string key)
        {
            double value;
            switch (Get(d, key))
            {
                case int i: value = i; break;
                case long l: value = l; break;
                case float f: value = f; break;
                case double db: value = db; break;
                default: return null;
            }
            return double.IsNaN(value) || double.IsInfinity(value) ? (double?)null : value;
        }

        private static double? Positive(IDictionary<string, object> d, string key) => Number(d, key) is double value && value >= 0.0 ? value : (double?)null;

        private static int? Whole(IDictionary<string, object> d, string key) =>
            Number(d, key) is double value && value == Math.Floor(value) && value >= int.MinValue && value <= int.MaxValue ? (int)value : (int?)null;

        private static int? Count(IDictionary<string, object> d, string key) =>
            Positive(d, key) is double value && value <= int.MaxValue ? (int)Math.Round(value) : (int?)null;

        private void LogOnce(string modId, Exception e)
        {
            if (logged.Add(modId))
            {
                log?.Invoke("Outside transit " + modId + ": " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
