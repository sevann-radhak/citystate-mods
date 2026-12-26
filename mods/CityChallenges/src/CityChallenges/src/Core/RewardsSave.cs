using System;
using System.Collections.Generic;

namespace CityChallenges.Core
{
    /// <summary>
    /// The path state of one city (city-rewards.json): the highest mayor level, the chosen path and the last paid month.
    /// The medal file does not hold any of it.
    /// </summary>
    public sealed class RewardsState
    {
        /// <summary>The highest mayor level the city reached. The benefits use the higher of this and the medals.</summary>
        public int HighestLevel { get; set; }

        /// <summary>The chosen path (a <see cref="PathIds"/> id), or null when the city has none yet.</summary>
        public string Path { get; set; }

        /// <summary>The city month of the last path choice. -1 when there was none.</summary>
        public int PathMonth { get; set; } = -1;

        /// <summary>The "choose your path" notice was shown in this city.</summary>
        public bool AskedPath { get; set; }

        /// <summary>The last city month that was paid. -1 when none. A month that is not higher is not paid again.</summary>
        public int LastPaidMonth { get; set; } = -1;

        /// <summary>The path benefit paid in the last paid month.</summary>
        public double LastPath { get; set; }

        /// <summary>The interest return paid in the last paid month.</summary>
        public double LastInterest { get; set; }

        /// <summary>The residential demand the festival of the last paid month added (not money).</summary>
        public double LastFestival { get; set; }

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
        public const int Version = 1;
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
            root["version"] = Version;
            root["highestLevel"] = state.HighestLevel;
            root["path"] = state.Path;
            root["pathMonth"] = state.PathMonth;
            root["askedPath"] = state.AskedPath;
            root["lastPaidMonth"] = state.LastPaidMonth;
            root["lastPath"] = Finite(state.LastPath);
            root["lastInterest"] = Finite(state.LastInterest);
            root["lastFestival"] = Finite(state.LastFestival);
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

            string amountProblem = null;
            result.LastPath = Amount(obj, "lastPath", ref amountProblem);
            result.LastInterest = Amount(obj, "lastInterest", ref amountProblem);
            result.LastFestival = Amount(obj, "lastFestival", ref amountProblem);
            return amountProblem;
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
