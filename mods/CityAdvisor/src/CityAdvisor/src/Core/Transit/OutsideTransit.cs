using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Outcomes;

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

        /// <summary>2.5.1: IDictionary&lt;string, Func&lt;int, string&gt;&gt;: mod ID to a function that gives "ferry", "cablecar" or null for a path.</summary>
        public const string HouseholdModeSlot = "citystate.transit.household.v2";

        /// <summary>The ids of these lines on the map. Far from the game's line ids and from the vehicles of <c>OutsideFleet</c>.</summary>
        public const int FirstId = 1_500_000_000;

        /// <summary>Failed reads in a row that keep the last good lines of a mod.</summary>
        public const int MaxFailures = 3;

        /// <summary>2.5.1: the version of this reader's rules for the lines. Raise it only when the lines it accepts change.</summary>
        public const int ReaderVersion = 2;

        public const int MaxLines = 200;
        public const int MaxStops = 50;
        public const int MaxPoints = 5000;
        public const int MaxName = 40;

        /// <summary>2.5.1: the most letters of the reason a line gives.</summary>
        public const int MaxReason = 120;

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

        /// <summary>
        /// 2.5.1: what the last <see cref="Read"/> came from: this reader's version, and for each mod that publishes lines, by its ID, the
        /// build of its function. A new build of the other mod changes it. Null when no mod publishes lines.
        /// </summary>
        public string Source { get; private set; }

        /// <summary>The ferry lines of every mod, by their number. Empty when no mod publishes any.</summary>
        public IReadOnlyList<OutsideLine> Read()
        {
            var result = new List<OutsideLine>();
            Complete = false;
            Source = null;
            List<KeyValuePair<string, Func<IList<IDictionary<string, object>>>>> mods;
            try
            {
                if (!(slot(Slot) is IDictionary<string, Func<IList<IDictionary<string, object>>>> published))
                {
                    return result;
                }
                mods = published.ToList();
                Complete = mods.Count > 0;
                Source = mods.Count > 0 ? SourceOf(mods) : null;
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
        /// 2.5.1: the kind of the trip to work of a household. <paramref name="path"/>: LotHousehold.workPathIndex. Null: no mod says it is
        /// a transit trip of its kind. The v2 answer decides first; the v1 answer (true = a ferry trip) is asked only for a mod that has no
        /// v2 entry, or whose v2 call failed. Called for the one household of the home card, never for the whole city.
        /// </summary>
        public StoryTrip? TripOf(int path, IReadOnlyList<OutsideLine> lines)
        {
            if (path < 0)
            {
                return null;
            }
            var answered = new HashSet<string>();
            var trips = new HashSet<string>();
            try
            {
                if (SafeSlot(HouseholdModeSlot) is IDictionary<string, Func<int, string>> byKind)
                {
                    foreach (KeyValuePair<string, Func<int, string>> mod in byKind.ToList())
                    {
                        if (mod.Value == null)
                        {
                            answered.Add(mod.Key);   // Null v2: says nothing, and its v1 is not asked
                            continue;
                        }
                        try
                        {
                            string kind = mod.Value(path);
                            if (!string.IsNullOrWhiteSpace(kind))
                            {
                                return KindOf(kind);
                            }
                            answered.Add(mod.Key);
                        }
                        catch (Exception e)
                        {
                            LogOnce(HouseholdModeSlot, e);   // This mod's v1 is asked below
                        }
                    }
                }
                if (SafeSlot(HouseholdSlot) is IDictionary<string, Func<int, bool>> byFerry)
                {
                    foreach (KeyValuePair<string, Func<int, bool>> mod in byFerry.ToList())
                    {
                        if (answered.Contains(mod.Key) || mod.Value == null)
                        {
                            continue;
                        }
                        try
                        {
                            if (mod.Value(path))
                            {
                                trips.Add(mod.Key);
                            }
                        }
                        catch (Exception e)
                        {
                            LogOnce(HouseholdSlot, e);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                LogOnce(HouseholdModeSlot, e);   // The dictionaries could not be read: no answer, as in 2.5.0
                return null;
            }
            if (trips.Count == 0)
            {
                return null;
            }
            // The v1 answer does not say which kind: the kinds of the lines of those mods do.
            var kinds = lines == null ? new List<TransitMode>()
                : lines.Where(l => trips.Contains(l.ModId)).Select(l => l.Shape.Mode).Distinct().ToList();
            if (kinds.Count == 0 || kinds.All(k => k == TransitMode.Ferry))
            {
                return StoryTrip.Ferry;
            }
            if (kinds.All(k => k == TransitMode.CableCar))
            {
                return StoryTrip.CableCar;
            }
            return StoryTrip.FerryOrCable;
        }

        private object SafeSlot(string name)
        {
            try
            {
                return slot(name);
            }
            catch (Exception e)
            {
                LogOnce(name, e);
                return null;
            }
        }

        /// <summary>2.5.1: the trip kind of a v2 answer. "ferry" and "cablecar" are known; any other text is an other line.</summary>
        private static StoryTrip KindOf(string kind)
        {
            switch (kind.Trim().ToLowerInvariant())
            {
                case "ferry": return StoryTrip.Ferry;
                case "cablecar": return StoryTrip.CableCar;
                default: return StoryTrip.OtherLine;
            }
        }

        /// <summary>
        /// 2.5.1: the kind of a line, from "kind" first and "mode" without it. Null: neither is given, and the line is left out.
        /// Unknown text is an other line, so it still shows, with neutral words.
        /// </summary>
        public static TransitMode? ModeOf(string kind, string mode)
        {
            string name = string.IsNullOrWhiteSpace(kind) ? mode : kind;
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }
            switch (name.Trim().ToLowerInvariant())
            {
                case "ferry": return TransitMode.Ferry;
                case "cablecar": return TransitMode.CableCar;
                default: return TransitMode.OtherLine;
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

        /// <summary>2.5.1: the reader version, then each mod's ID and the build of its function, by ID. A build that cannot be read gives the ID only.</summary>
        private static string SourceOf(List<KeyValuePair<string, Func<IList<IDictionary<string, object>>>>> mods)
        {
            var parts = new List<string> { "reader" + ReaderVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) };
            foreach (KeyValuePair<string, Func<IList<IDictionary<string, object>>>> mod in mods.OrderBy(m => m.Key, StringComparer.Ordinal))
            {
                string build = null;
                try
                {
                    build = mod.Value?.Method.Module.ModuleVersionId.ToString("N");
                }
                catch (Exception)
                {
                    build = null;   // The ID alone then: the build is not known
                }
                parts.Add(mod.Key + "=" + (build ?? string.Empty));
            }
            return string.Join(";", parts);
        }

        /// <summary>One line, or null when it has no id, it is not a ferry line, or it has no valid stop.</summary>
        private OutsideLine Parse(string modId, IDictionary<string, object> d, int place)
        {
            if (d == null || !(Whole(d, "id") is int id) || ModeOf(Get(d, "kind") as string, Get(d, "mode") as string) is not TransitMode mode)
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
                StyleName = TextOf(d, "styleName", MaxName),
                ReasonText = TextOf(d, "reasonText", MaxReason),
                Shape = new TransitLine
                {
                    Id = shapeId,
                    Mode = mode,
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
                        Waiting = Count(d, "waiting"),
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
        private static string NameOf(IDictionary<string, object> d) => TextOf(d, "name", MaxName);

        /// <summary>2.5.1: one line of text from a key, without tags or controls, at most <paramref name="max"/> letters. Null when nothing is left.</summary>
        private static string TextOf(IDictionary<string, object> d, string key, int max)
        {
            if (!(Get(d, key) is string text))
            {
                return null;
            }
            string line = new string(text.Where(c => c != '<' && c != '>' && c != '\\').Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            return line.Length == 0 ? null : line.Length > max ? line.Substring(0, max - 1) + "…" : line;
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
