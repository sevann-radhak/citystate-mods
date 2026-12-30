using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CityChallenges.Core
{
    /// <summary>A world wonder of the city: its id, and the city month it was started in (-1 when not known).</summary>
    public sealed class WonderRecord
    {
        /// <summary>The id of the wonder (a <see cref="WonderDefinition"/> id).</summary>
        public string Id { get; set; }

        /// <summary>The city month of the start. -1 when the wonder was complete before the mod saw it.</summary>
        public int StartMonth { get; set; }

        /// <summary>The lot of a real landmark, or null (every other wonder, and a landmark that is not built on a real building).</summary>
        public LandmarkLot Lot { get; set; }
    }

    /// <summary>
    /// The path state of one city (city-rewards.json): the highest mayor level, the chosen path and the last paid month.
    /// The medal file does not hold any of it.
    /// </summary>
    public sealed class RewardsState
    {
        /// <summary>The highest mayor level the city reached. The benefits use the higher of this and the medals.</summary>
        public int HighestLevel { get; set; }

        /// <summary>
        /// The game month each mayor level was reached in (level number to month). A level the city had at its first
        /// load has no month. Empty at the start.
        /// </summary>
        public Dictionary<int, int> LevelMonths { get; } = new Dictionary<int, int>();

        /// <summary>The chosen path (a <see cref="PathIds"/> id), or null when the city has none yet.</summary>
        public string Path { get; set; }

        /// <summary>The city month of the last path choice. -1 when there was none.</summary>
        public int PathMonth { get; set; } = -1;

        /// <summary>The "choose your path" notice was shown in this city.</summary>
        public bool AskedPath { get; set; }

        /// <summary>1.7: what was paid in each of the last 36 months (path with interest, monuments). Optional in the save.</summary>
        public List<PaymentRecord> Payments { get; } = new List<PaymentRecord>();

        /// <summary>1.7: each path choice, with its month. Optional in the save.</summary>
        public List<PathChoice> PathMonths { get; } = new List<PathChoice>();

        /// <summary>The last city month that was paid. -1 when none. A month that is not higher is not paid again.</summary>
        public int LastPaidMonth { get; set; } = -1;

        /// <summary>The path benefit paid in the last paid month.</summary>
        public double LastPath { get; set; }

        /// <summary>The interest return paid in the last paid month.</summary>
        public double LastInterest { get; set; }

        /// <summary>The residential demand the festival of the last paid month added (not money).</summary>
        public double LastFestival { get; set; }

        /// <summary>The income from monuments paid in the last paid month. 0 at the start.</summary>
        public double LastMonuments { get; set; }

        /// <summary>The world wonders of the city. Empty at the start.</summary>
        public List<WonderRecord> Wonders { get; set; } = new List<WonderRecord>();

        /// <summary>The wonders whose "you can build" notice was shown. Empty at the start.</summary>
        public List<string> AskedWonders { get; set; } = new List<string>();

        /// <summary>
        /// The wonders due for a card that the player has not opened the Monuments window for yet (1.7).
        /// Cleared when that window opens. Written only once <see cref="NewWondersKnown"/> is true.
        /// </summary>
        public List<string> NewWonders { get; set; } = new List<string>();

        /// <summary>
        /// True when the save has the "newWonders" field, or the first monthly step has run. A file of 1.6 or older
        /// or no file has it false: its first step gives one card only, the one of the highest level.
        /// </summary>
        public bool NewWondersKnown { get; set; }

        /// <summary>A part of the file that was ignored on load (1.7). Null when the file was read whole. Shown once.</summary>
        public string ReadWarning { get; set; }

        /// <summary>The text of a file that could not be read or is from a newer version. It is written back unchanged.</summary>
        public string Unreadable { get; set; }

        /// <summary>The file could not be opened at all. Nothing is written, and the previous file is copied.</summary>
        public bool NotOpened { get; set; }

        /// <summary>True when the paths can be used and saved: the file was read, or there is no file yet.</summary>
        public bool Usable
        {
            get { return Unreadable == null && !NotOpened; }
        }
    }

    /// <summary>Reads and writes city-rewards.json. Own format, same safe rules as city-challenges.json.</summary>
    public static class RewardsSave
    {
        /// <summary>
        /// The highest version that is read. Version 3 adds the lot of a real landmark.
        /// A file with a lot is version 3, a file with a wonder version 2, and any other version 1, so an older mod can read it.
        /// </summary>
        public const int Version = 3;

        public const string FileName = "city-rewards.json";
        private const string Format = "city-rewards";

        /// <summary>
        /// The text of the file. Null when nothing may be written. A file that was refused comes back with its own text.
        /// </summary>
        public static string Write(RewardsState state)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (state.NotOpened) return null;
            if (state.Unreadable != null) return state.Unreadable;

            var root = new Dictionary<string, object>();
            root["format"] = Format;
            bool anyLot = state.Wonders.Exists(w => w.Lot != null);
            root["version"] = anyLot ? Version : (state.Wonders.Count > 0 ? 2 : 1);
            root["highestLevel"] = state.HighestLevel;
            if (state.LevelMonths.Count > 0) root["levelMonths"] = LevelMonthsObject(state.LevelMonths);
            root["path"] = state.Path;
            root["pathMonth"] = state.PathMonth;
            root["askedPath"] = state.AskedPath;
            root["lastPaidMonth"] = state.LastPaidMonth;
            root["lastPath"] = Finite(state.LastPath);
            root["lastInterest"] = Finite(state.LastInterest);
            root["lastFestival"] = Finite(state.LastFestival);
            root["lastMonuments"] = Finite(state.LastMonuments);
            if (state.Wonders.Count > 0) root["wonders"] = WonderList(state.Wonders);
            if (state.AskedWonders.Count > 0) root["askedWonders"] = new List<object>(state.AskedWonders);
            // 1.7: once known, always written, also when empty. Older readers ignore it; the version stays.
            if (state.NewWondersKnown) root["newWonders"] = new List<object>(state.NewWonders);
            // 1.7: optional. A 1.6 reader ignores both; the version stays.
            if (state.Payments.Count > 0)
            {
                var payments = new List<object>();
                foreach (PaymentRecord record in state.Payments)
                {
                    var item = new Dictionary<string, object>();
                    item["month"] = record.Month;
                    item["path"] = Finite(record.Path);
                    item["monuments"] = Finite(record.Monuments);
                    payments.Add(item);
                }
                root["payments"] = payments;
            }
            if (state.PathMonths.Count > 0)
            {
                var choices = new List<object>();
                foreach (PathChoice choice in state.PathMonths)
                {
                    var item = new Dictionary<string, object>();
                    item["path"] = choice.Path;
                    item["month"] = choice.Month;
                    choices.Add(item);
                }
                root["pathMonths"] = choices;
            }
            return Json.Write(root);
        }

        /// <summary>
        /// Reads the file. A text that is not valid, has a wrong value, or is from a newer version is refused:
        /// the state then holds the raw text in <see cref="RewardsState.Unreadable"/>, and it is kept as it is.
        /// </summary>
        public static bool TryRead(string text, out RewardsState state, out string error)
        {
            string raw = text ?? string.Empty;
            var result = new RewardsState();
            error = ReadInto(raw, result);
            if (error == null)
            {
                state = result;
                return true;
            }

            state = new RewardsState { Unreadable = raw };
            return false;
        }

        /// <summary>"levelMonths": level number (as text) to month, in level order.</summary>
        private static Dictionary<string, object> LevelMonthsObject(Dictionary<int, int> months)
        {
            var map = new Dictionary<string, object>();
            foreach (KeyValuePair<int, int> pair in months.OrderBy(p => p.Key))
                map[pair.Key.ToString(CultureInfo.InvariantCulture)] = pair.Value;
            return map;
        }

        /// <summary>Reads "levelMonths". Returns the problem, or null.</summary>
        private static string ReadLevelMonths(object raw, RewardsState result)
        {
            var map = raw as Dictionary<string, object>;
            if (map == null) return "'levelMonths' must be an object";
            foreach (KeyValuePair<string, object> pair in map)
            {
                int level;
                if (!int.TryParse(pair.Key, NumberStyles.None, CultureInfo.InvariantCulture, out level) || level < 1)
                    return "'levelMonths' must hold level numbers of 1 or more";
                int month;
                if (!TryWhole(pair.Value, 0, out month))
                    return "'levelMonths' of level " + pair.Key + " must be a whole month of 0 or more";
                result.LevelMonths[level] = month;
            }
            return null;
        }

        private static List<object> WonderList(List<WonderRecord> wonders)
        {
            var list = new List<object>();
            foreach (WonderRecord wonder in wonders)
            {
                var entry = new Dictionary<string, object>();
                entry["id"] = wonder.Id;
                entry["startMonth"] = wonder.StartMonth;
                if (wonder.Lot != null) entry["lot"] = LotObject(wonder.Lot);
                list.Add(entry);
            }
            return list;
        }

        private static Dictionary<string, object> LotObject(LandmarkLot lot)
        {
            var entry = new Dictionary<string, object>();
            entry["index"] = lot.Index;
            entry["x"] = (double)lot.X;
            entry["z"] = (double)lot.Z;
            entry["kind"] = lot.Kind;
            entry["minFloors"] = lot.MinFloors;
            entry["maxFloors"] = lot.MaxFloors;
            entry["low"] = lot.Low;
            entry["high"] = lot.High;
            entry["closed"] = lot.Closed;
            return entry;
        }

        /// <summary>Reads the lot of a landmark record. Every value is needed. Returns the problem, or null.</summary>
        private static string ReadLot(object raw, string id, out LandmarkLot lot)
        {
            lot = null;
            var obj = raw as Dictionary<string, object>;
            if (obj == null) return "'lot' of wonder '" + id + "' must be an object";
            object value;
            int index, minFloors, maxFloors;
            if (!obj.TryGetValue("index", out value) || !TryWhole(value, 0, out index)) return "'index' of the lot of wonder '" + id + "' must be a whole number of 0 or more";
            double x, z;
            if (!obj.TryGetValue("x", out value) || !(value is double) || double.IsNaN((double)value) || double.IsInfinity((double)value)) return "'x' of the lot of wonder '" + id + "' must be a number";
            x = (double)value;
            if (!obj.TryGetValue("z", out value) || !(value is double) || double.IsNaN((double)value) || double.IsInfinity((double)value)) return "'z' of the lot of wonder '" + id + "' must be a number";
            z = (double)value;
            string kind = obj.TryGetValue("kind", out value) ? value as string : null;
            if (string.IsNullOrEmpty(kind)) return "'kind' of the lot of wonder '" + id + "' must be a text";
            if (!obj.TryGetValue("minFloors", out value) || !TryWhole(value, 0, out minFloors) || minFloors > 255) return "'minFloors' of the lot of wonder '" + id + "' must be 0 to 255";
            if (!obj.TryGetValue("maxFloors", out value) || !TryWhole(value, 0, out maxFloors) || maxFloors > 255) return "'maxFloors' of the lot of wonder '" + id + "' must be 0 to 255";
            if (minFloors > maxFloors) return "'minFloors' of the lot of wonder '" + id + "' is above 'maxFloors'";
            bool low, high, closed;
            if (!obj.TryGetValue("low", out value) || !(value is bool)) return "'low' of the lot of wonder '" + id + "' must be true or false";
            low = (bool)value;
            if (!obj.TryGetValue("high", out value) || !(value is bool)) return "'high' of the lot of wonder '" + id + "' must be true or false";
            high = (bool)value;
            if (!obj.TryGetValue("closed", out value) || !(value is bool)) return "'closed' of the lot of wonder '" + id + "' must be true or false";
            closed = (bool)value;
            lot = new LandmarkLot { Index = index, X = (float)x, Z = (float)z, Kind = kind, MinFloors = minFloors, MaxFloors = maxFloors, Low = low, High = high, Closed = closed };
            return null;
        }

        private static string ReadInto(string text, RewardsState result)
        {
            object root;
            try
            {
                root = Json.Parse(text);
            }
            catch (FormatException e)
            {
                return "not readable JSON: " + e.Message;
            }

            var obj = root as Dictionary<string, object>;
            if (obj == null || Get<string>(obj, "format") != Format) return "not a City Challenges paths file";

            object raw;
            int version;
            if (!obj.TryGetValue("version", out raw) || !TryWhole(raw, 1, out version))
                return "no valid version";
            if (version > Version) return "the file is from a newer version of the mod (" + version + ")";

            int level;
            if (obj.TryGetValue("highestLevel", out raw))
            {
                if (!TryWhole(raw, 0, out level)) return "'highestLevel' must be a whole number";
                result.HighestLevel = level;
            }

            // Optional (1.6): absent in older files, and ignored by older readers.
            if (obj.TryGetValue("levelMonths", out raw))
            {
                string levelProblem = ReadLevelMonths(raw, result);
                if (levelProblem != null) return levelProblem;
            }

            if (obj.TryGetValue("path", out raw) && raw != null)
            {
                string path = raw as string;
                if (!PathIds.IsKnown(path)) return "'path' is not a known path";
                result.Path = path;
            }

            if (obj.TryGetValue("pathMonth", out raw))
            {
                if (!TryWhole(raw, -1, out level)) return "'pathMonth' must be a whole number";
                result.PathMonth = level;
            }

            if (obj.TryGetValue("askedPath", out raw))
            {
                if (!(raw is bool)) return "'askedPath' must be true or false";
                result.AskedPath = (bool)raw;
            }

            if (obj.TryGetValue("lastPaidMonth", out raw))
            {
                if (!TryWhole(raw, -1, out level)) return "'lastPaidMonth' must be a whole number";
                result.LastPaidMonth = level;
            }

            string wonderProblem = ReadWonders(obj, result);
            if (wonderProblem != null) return wonderProblem;

            string amountProblem = null;
            result.LastPath = Amount(obj, "lastPath", ref amountProblem);
            result.LastInterest = Amount(obj, "lastInterest", ref amountProblem);
            result.LastFestival = Amount(obj, "lastFestival", ref amountProblem);
            result.LastMonuments = Amount(obj, "lastMonuments", ref amountProblem);
            ReadHistory(obj, result);
            return amountProblem;
        }

        /// <summary>
        /// 1.7: "payments" and "pathMonths", both optional. A wrong list is left out whole and the rest of the save loads;
        /// no error is given for them, as a 1.6 save has neither.
        /// </summary>
        private static void ReadHistory(Dictionary<string, object> obj, RewardsState result)
        {
            object raw;
            if (obj.TryGetValue("payments", out raw))
            {
                var list = raw as List<object>;
                var payments = new List<PaymentRecord>();
                bool good = list != null;
                if (good)
                {
                    foreach (object item in list)
                    {
                        var map = item as Dictionary<string, object>;
                        object monthRaw, pathRaw, monumentsRaw;
                        int month;
                        double path, monuments;
                        if (map == null || !map.TryGetValue("month", out monthRaw) || !TryWhole(monthRaw, 0, out month)
                            || !map.TryGetValue("path", out pathRaw) || !TryDouble(pathRaw, out path)
                            || !map.TryGetValue("monuments", out monumentsRaw) || !TryDouble(monumentsRaw, out monuments))
                        {
                            good = false;
                            break;
                        }
                        payments.Add(new PaymentRecord { Month = month, Path = path, Monuments = monuments });
                    }
                }
                if (good) result.Payments.AddRange(payments);
            }
            if (obj.TryGetValue("pathMonths", out raw))
            {
                var list = raw as List<object>;
                var choices = new List<PathChoice>();
                bool good = list != null;
                if (good)
                {
                    foreach (object item in list)
                    {
                        var map = item as Dictionary<string, object>;
                        object pathRaw, monthRaw;
                        int month;
                        if (map == null || !map.TryGetValue("path", out pathRaw) || !PathIds.IsKnown(pathRaw as string)
                            || !map.TryGetValue("month", out monthRaw) || !TryWhole(monthRaw, -1, out month))
                        {
                            good = false;
                            break;
                        }
                        choices.Add(new PathChoice { Path = (string)pathRaw, Month = month });
                    }
                }
                if (good) result.PathMonths.AddRange(choices);
            }
        }

        private static bool TryDouble(object raw, out double value)
        {
            value = 0;
            if (raw is double) value = (double)raw;
            else if (raw is int) value = (int)raw;
            else if (raw is long) value = (long)raw;
            else return false;
            return !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0;
        }

        /// <summary>Reads "wonders" and "askedWonders". Absent means empty. Returns the problem, or null.</summary>
        private static string ReadWonders(Dictionary<string, object> obj, RewardsState result)
        {
            object raw;
            if (obj.TryGetValue("wonders", out raw))
            {
                var list = raw as List<object>;
                if (list == null) return "'wonders' must be a list";
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (object item in list)
                {
                    var entry = item as Dictionary<string, object>;
                    if (entry == null) return "each wonder must be an object";
                    string id = entry.TryGetValue("id", out raw) ? raw as string : null;
                    if (string.IsNullOrEmpty(id)) return "a wonder has no id";
                    if (!ids.Add(id)) return "wonder '" + id + "' is given twice";
                    int start;
                    if (!entry.TryGetValue("startMonth", out raw) || !TryWhole(raw, -1, out start))
                        return "'startMonth' of wonder '" + id + "' must be a whole number of -1 or more";
                    var record = new WonderRecord { Id = id, StartMonth = start };
                    if (entry.TryGetValue("lot", out raw))
                    {
                        LandmarkLot lot;
                        string lotProblem = ReadLot(raw, id, out lot);
                        if (lotProblem != null) return lotProblem;
                        record.Lot = lot;
                    }
                    result.Wonders.Add(record);
                }
            }

            if (obj.TryGetValue("askedWonders", out raw))
            {
                var asked = raw as List<object>;
                if (asked == null) return "'askedWonders' must be a list";
                foreach (object item in asked)
                {
                    string id = item as string;
                    if (string.IsNullOrEmpty(id)) return "'askedWonders' must hold wonder ids";
                    result.AskedWonders.Add(id);
                }
            }

            if (obj.TryGetValue("newWonders", out raw))
            {
                // 1.7: a wrong list is ignored alone; the rest of the file loads and the city gets its cards as if it were missing.
                var list = raw as List<object>;
                var ids = new List<string>();
                bool wrong = list == null;
                if (list != null)
                {
                    foreach (object item in list)
                    {
                        string id = item as string;
                        if (string.IsNullOrEmpty(id)) { wrong = true; break; }
                        if (!ids.Contains(id)) ids.Add(id);
                    }
                }
                if (wrong) result.ReadWarning = "'newWonders' is not a list of wonder ids. It is ignored.";
                else
                {
                    result.NewWonders.AddRange(ids);
                    result.NewWondersKnown = true;
                }
            }
            return null;
        }

        /// <summary>An amount to write: a finite number of zero or more. Anything else is written as zero.</summary>
        private static double Finite(double value)
        {
            return double.IsNaN(value) || double.IsInfinity(value) || value < 0 ? 0 : value;
        }

        /// <summary>An amount of money or demand: a finite number, zero or more. Absent means 0.</summary>
        private static double Amount(Dictionary<string, object> obj, string key, ref string problem)
        {
            object raw;
            if (!obj.TryGetValue(key, out raw)) return 0;
            double value = raw is double ? (double)raw : double.NaN;
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0)
            {
                if (problem == null) problem = "'" + key + "' must be a number of zero or more";
                return 0;
            }
            return value;
        }

        /// <summary>A JSON number that is a whole number from min to int.MaxValue.</summary>
        private static bool TryWhole(object raw, int min, out int value)
        {
            value = 0;
            if (!(raw is double)) return false;
            double d = (double)raw;
            if (Math.Floor(d) != d || d < min || d > int.MaxValue) return false;
            value = (int)d;
            return true;
        }

        private static T Get<T>(Dictionary<string, object> d, string key) where T : class
        {
            object value;
            return d.TryGetValue(key, out value) ? value as T : null;
        }
    }
}
