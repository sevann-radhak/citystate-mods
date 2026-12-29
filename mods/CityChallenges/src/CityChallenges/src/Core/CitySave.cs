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

            return null;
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
