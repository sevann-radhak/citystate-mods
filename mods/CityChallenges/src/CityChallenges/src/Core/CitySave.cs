using System;
using System.Collections.Generic;
using System.Linq;

namespace CityChallenges.Core
{
    /// <summary>Reads and writes city-challenges.json. Own format; no game JSON library.</summary>
    public static class CitySave
    {
        public const int Version = 1;
        public const string FileName = "city-challenges.json";
        private const string Format = "city-challenges";

        /// <summary>
        /// Writes the save. A state that holds an unreadable save returns that text unchanged,
        /// so a refused file is never replaced by an empty one.
        /// </summary>
        public static string Write(CityState state)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (state.Unreadable != null) return state.Unreadable;

            var root = new Dictionary<string, object>();
            root["format"] = Format;
            root["version"] = Version;
            root["historyChecked"] = state.HistoryChecked;
            root["lastMonth"] = state.LastMonth;

            var followed = new List<object>();
            foreach (string id in state.Followed) followed.Add(id);
            root["followed"] = followed;

            var medals = new List<object>();
            foreach (MedalRecord r in state.Medals.Values.OrderBy(m => m.ChallengeId, StringComparer.Ordinal))
            {
                var m = new Dictionary<string, object>();
                m["id"] = r.ChallengeId;
                m["level"] = LevelName(r.Level);
                m["month"] = r.Month;
                m["withHelp"] = r.WithHelp;
                m["fromHistory"] = r.FromHistory;

                // 1.6: the month of each level, and the levels that came from the saved history. Older readers ignore them.
                var months = new Dictionary<string, object>();
                var historyLevels = new List<object>();
                foreach (KeyValuePair<MedalLevel, MedalStep> step in r.Steps.OrderBy(s => (int)s.Key))
                {
                    months[LevelName(step.Key)] = step.Value.Month;
                    if (step.Value.FromHistory) historyLevels.Add(LevelName(step.Key));
                }
                if (months.Count > 0) m["months"] = months;
                if (historyLevels.Count > 0) m["historyLevels"] = historyLevels;
                medals.Add(m);
            }
            root["medals"] = medals;

            var counters = new Dictionary<string, object>();
            foreach (string id in state.Counters.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                int[] c = state.Counters[id];
                counters[id] = new List<object> { c[0], c[1], c[2] };
            }
            root["counters"] = counters;

            // 1.7: the crisis of each comeback. Optional: a 1.6 reader ignores it, so the version stays 1.
            if (state.Comebacks.Count > 0)
            {
                var comebacks = new Dictionary<string, object>();
                foreach (string id in state.Comebacks.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    ComebackState c = state.Comebacks[id];
                    var item = new Dictionary<string, object>();
                    item["bad"] = c.Bad;
                    item["since"] = c.Since;
                    item["good"] = c.Good;
                    item["goodSince"] = c.GoodSince;
                    var done = new List<object>();
                    foreach (ComebackDone run in c.Done)
                    {
                        var pair = new Dictionary<string, object>();
                        pair["from"] = run.From;
                        pair["to"] = run.To;
                        if (run.MedalMonth >= 0) pair["medalMonth"] = run.MedalMonth;
                        done.Add(pair);
                    }
                    item["done"] = done;
                    comebacks[id] = item;
                }
                root["comebacks"] = comebacks;
            }

            // 1.7: the rebuilt plots. Optional: a 1.6 reader ignores it, so the version stays 1.
            if (state.Rebuilt.Count > 0 || state.Rebuilt.Places.Count > 0)
            {
                var rebuilt = new Dictionary<string, object>();
                rebuilt["count"] = state.Rebuilt.Count;
                var places = new List<object>();
                foreach (HeldPlace place in state.Rebuilt.Places)
                {
                    var item = new Dictionary<string, object>();
                    item["index"] = place.Index;
                    item["x"] = (double)place.X;
                    item["z"] = (double)place.Z;
                    places.Add(item);
                }
                rebuilt["places"] = places;
                root["rebuilt"] = rebuilt;
            }

            return Json.Write(root);
        }

        /// <summary>
        /// Reads a save. Ids that are not in the current pack are kept. A wrong type, a number
        /// that is not a whole count, or a newer version is refused. On refusal the state still
        /// comes back, holding the raw text in <see cref="CityState.Unreadable"/>.
        /// </summary>
        public static bool TryRead(string text, out CityState state, out string error)
        {
            string raw = text ?? string.Empty;
            var result = new CityState();
            error = ReadInto(raw, result);
            if (error == null)
            {
                state = result;
                return true;
            }

            state = new CityState { Unreadable = raw };
            return false;
        }

        private static string ReadInto(string text, CityState result)
        {
            object root;
            try
            {
                root = Json.Parse(text);
            }
            catch (FormatException e)
            {
                return "Save is not readable JSON: " + e.Message;
            }

            var obj = root as Dictionary<string, object>;
            if (obj == null || Get<string>(obj, "format") != Format) return "Not a City Challenges save.";

            object raw;
            int version;
            if (!obj.TryGetValue("version", out raw) || !TryWhole(raw, 1, out version))
                return "Save has no valid version.";
            if (version > Version) return "Save is from a newer version of the mod (" + version + ").";

            if (obj.TryGetValue("historyChecked", out raw))
            {
                if (!(raw is bool)) return "'historyChecked' must be true or false.";
                result.HistoryChecked = (bool)raw;
            }

            if (obj.TryGetValue("lastMonth", out raw))
            {
                int last;
                if (!TryWhole(raw, -1, out last)) return "'lastMonth' must be a whole number.";
                result.LastMonth = last;
            }

            if (obj.TryGetValue("followed", out raw))
            {
                var list = raw as List<object>;
                if (list == null) return "'followed' must be a list.";
                foreach (object item in list)
                {
                    var id = item as string;
                    if (id == null) return "'followed' must hold only text.";
                    if (result.Followed.Count < CityState.MaxFollowed && !result.Followed.Contains(id))
                        result.Followed.Add(id);
                }
            }

            if (obj.TryGetValue("medals", out raw))
            {
                var list = raw as List<object>;
                if (list == null) return "'medals' must be a list.";
                foreach (object entry in list)
                {
                    var m = entry as Dictionary<string, object>;
                    string id = m == null ? null : Get<string>(m, "id");
                    MedalLevel level;
                    if (id == null || !ParseLevel(m == null ? null : Get<string>(m, "level"), out level))
                        return "A medal has no valid id or level.";

                    object month;
                    int monthValue;
                    if (!m.TryGetValue("month", out month) || !TryWhole(month, 0, out monthValue))
                        return "Medal '" + id + "' has no valid month.";

                    bool? withHelp = Flag(m, "withHelp");
                    bool? fromHistory = Flag(m, "fromHistory");
                    if (withHelp == null || fromHistory == null) return "Medal '" + id + "' has a flag that is not true or false.";

                    // Same id twice: keep the higher level.
                    MedalRecord existing;
                    if (result.Medals.TryGetValue(id, out existing) && existing.Level >= level) continue;

                    var record = new MedalRecord
                    {
                        ChallengeId = id,
                        Level = level,
                        Month = monthValue,
                        WithHelp = withHelp.Value,
                        FromHistory = fromHistory.Value
                    };
                    string stepProblem = ReadSteps(m, record);
                    if (stepProblem != null) return stepProblem;
                    result.Medals[id] = record;
                }
            }

            if (obj.TryGetValue("counters", out raw))
            {
                var map = raw as Dictionary<string, object>;
                if (map == null) return "'counters' must be an object.";
                foreach (KeyValuePair<string, object> pair in map)
                {
                    var list = pair.Value as List<object>;
                    if (list == null || list.Count != 3) return "Counters of '" + pair.Key + "' must be three numbers.";

                    var counters = new int[3];
                    for (int i = 0; i < 3; i++)
                    {
                        if (!TryWhole(list[i], 0, out counters[i])) return "Counters of '" + pair.Key + "' must be whole numbers.";
                    }
                    result.Counters[pair.Key] = counters;
                }
            }

            if (obj.TryGetValue("comebacks", out raw))
            {
                // 1.7: the crisis data is optional and never refuses the save. A wrong part leaves out only its own id.
                var map = raw as Dictionary<string, object>;
                if (map == null) result.Dropped.Add("comebacks");
                else
                {
                    foreach (KeyValuePair<string, object> pair in map)
                    {
                        ComebackState state = ReadComeback(pair.Value);
                        if (state == null) result.Dropped.Add(pair.Key);
                        else result.Comebacks[pair.Key] = state;
                    }
                }
            }

            if (obj.TryGetValue("rebuilt", out raw))
            {
                // 1.7: optional and never refuses the save. A wrong part leaves out the whole extra, the rest loads.
                RebuiltState rebuilt = ReadRebuilt(raw);
                if (rebuilt == null) result.Dropped.Add("rebuilt");
                else
                {
                    result.Rebuilt.Count = rebuilt.Count;
                    result.Rebuilt.Places.AddRange(rebuilt.Places);
                }
            }

            return null;
        }

        /// <summary>The rebuilt plots, read whole or not at all. Null when any part is wrong.</summary>
        private static RebuiltState ReadRebuilt(object raw)
        {
            var map = raw as Dictionary<string, object>;
            if (map == null) return null;

            object countRaw;
            int count;
            if (!map.TryGetValue("count", out countRaw) || !TryWhole(countRaw, 0, out count)) return null;

            object placesRaw;
            if (!map.TryGetValue("places", out placesRaw)) return null;
            var list = placesRaw as List<object>;
            if (list == null || list.Count > RebuiltRules.MaxPlaces) return null;

            var state = new RebuiltState { Count = count };
            foreach (object item in list)
            {
                var place = item as Dictionary<string, object>;
                if (place == null) return null;

                object indexRaw, xRaw, zRaw;
                int index;
                if (!place.TryGetValue("index", out indexRaw) || !TryWhole(indexRaw, 0, out index)) return null;
                if (!place.TryGetValue("x", out xRaw) || !place.TryGetValue("z", out zRaw)) return null;
                double x, z;
                if (!TryNumber(xRaw, out x) || !TryNumber(zRaw, out z)) return null;
                state.Places.Add(new HeldPlace(index, (float)x, (float)z));
            }
            return state;
        }

        private static bool TryNumber(object raw, out double value)
        {
            value = 0;
            if (raw is double) { value = (double)raw; return !double.IsNaN(value) && !double.IsInfinity(value); }
            if (raw is int) { value = (int)raw; return true; }
            if (raw is long) { value = (long)raw; return true; }
            return false;
        }

        /// <summary>One crisis, read whole or not at all. Null when any part is wrong.</summary>
        private static ComebackState ReadComeback(object raw)
        {
            var item = raw as Dictionary<string, object>;
            if (item == null) return null;

            int bad, since, good, goodSince;
            if (!Whole(item, "bad", 0, out bad) || !Whole(item, "since", -1, out since)
                || !Whole(item, "good", 0, out good) || !Whole(item, "goodSince", -1, out goodSince)) return null;

            var state = new ComebackState { Bad = bad, Since = since, Good = good, GoodSince = goodSince };
            object doneRaw;
            if (item.TryGetValue("done", out doneRaw))
            {
                var list = doneRaw as List<object>;
                if (list == null) return null;
                foreach (object entry in list)
                {
                    var run = entry as Dictionary<string, object>;
                    int from, to;
                    if (run == null || !Whole(run, "from", 0, out from) || !Whole(run, "to", 0, out to)) return null;
                    var record = new ComebackDone(from, to);
                    // Optional (1.7): a missing or wrong month is not an error; that run has no news line.
                    object medalRaw;
                    int medal;
                    if (run.TryGetValue("medalMonth", out medalRaw) && TryWhole(medalRaw, 0, out medal)) record.MedalMonth = medal;
                    state.Done.Add(record);
                }
            }
            return state;
        }

        private static bool Whole(Dictionary<string, object> d, string key, int min, out int value)
        {
            object raw;
            value = 0;
            return d.TryGetValue(key, out raw) && TryWhole(raw, min, out value);
        }

        /// <summary>
        /// Reads "months" and "historyLevels" of one medal (1.6). Both are optional: an older save has neither, and then
        /// the best level with its month is the only known step. Returns the problem, or null.
        /// </summary>
        private static string ReadSteps(Dictionary<string, object> m, MedalRecord record)
        {
            object raw;
            var historyLevels = new HashSet<MedalLevel>();
            if (m.TryGetValue("historyLevels", out raw))
            {
                var list = raw as List<object>;
                if (list == null) return "'historyLevels' of medal '" + record.ChallengeId + "' must be a list.";
                foreach (object item in list)
                {
                    MedalLevel historyLevel;
                    if (!ParseLevel(item as string, out historyLevel))
                        return "'historyLevels' of medal '" + record.ChallengeId + "' must hold level names.";
                    historyLevels.Add(historyLevel);
                }
            }

            if (m.TryGetValue("months", out raw))
            {
                var map = raw as Dictionary<string, object>;
                if (map == null) return "'months' of medal '" + record.ChallengeId + "' must be an object.";
                foreach (KeyValuePair<string, object> pair in map)
                {
                    MedalLevel level;
                    int month;
                    if (!ParseLevel(pair.Key, out level) || !TryWhole(pair.Value, 0, out month))
                        return "'months' of medal '" + record.ChallengeId + "' must map level names to whole months.";
                    record.Steps[level] = new MedalStep(month, historyLevels.Contains(level));
                }
            }

            if (!record.Steps.ContainsKey(record.Level))
                record.Steps[record.Level] = new MedalStep(record.Month, record.FromHistory);
            return null;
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

        /// <summary>Optional flag: null when present but not a boolean; false when absent.</summary>
        private static bool? Flag(Dictionary<string, object> d, string key)
        {
            object value;
            if (!d.TryGetValue(key, out value)) return false;
            return value is bool ? (bool?)(bool)value : null;
        }

        private static T Get<T>(Dictionary<string, object> d, string key) where T : class
        {
            object value;
            return d.TryGetValue(key, out value) ? value as T : null;
        }

        private static string LevelName(MedalLevel level)
        {
            switch (level)
            {
                case MedalLevel.Bronze: return "bronze";
                case MedalLevel.Silver: return "silver";
                case MedalLevel.Gold: return "gold";
                default: throw new ArgumentOutOfRangeException("level");
            }
        }

        private static bool ParseLevel(string text, out MedalLevel level)
        {
            switch (text)
            {
                case "bronze": level = MedalLevel.Bronze; return true;
                case "silver": level = MedalLevel.Silver; return true;
                case "gold": level = MedalLevel.Gold; return true;
                default: level = MedalLevel.None; return false;
            }
        }
    }
}
