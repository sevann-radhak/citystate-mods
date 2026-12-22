using System;
using System.Collections.Generic;
using System.Globalization;

namespace FireDepartment.Core
{
    /// <summary>All saved data of the fire department in one city: buildings, schedule, history, active fires.</summary>
    public sealed class FireState
    {
        /// <summary>Format of the saved file.</summary>
        public const int Format = 1;

        /// <summary>Most active fires kept when a file is read.</summary>
        public const int MaxSavedFires = 8;

        private const int DefaultFormat = 1;
        private const int NotBegunMonth = -1;
        private const int NoLot = -1;
        private const int MaxOutcome = 2;     // FireOutcome: Saved, Lost, Damaged
        private const int MaxNoCover = 3;     // NoCover: None .. NoRoad
        private const int MaxKind = 3;        // BuildingKind: Home .. Factory
        private const int MaxPhase = 3;       // FirePhase: Burning .. Lost

        private const string ProblemBroken = "broken text";
        private const string ProblemFormat = "newer format";
        private const string ProblemDate = "other date";

        /// <summary>Built private buildings, from the monthly survey.</summary>
        public int Buildings { get; set; }

        /// <summary>When fires start.</summary>
        public FireSchedule Schedule { get; } = new FireSchedule();

        /// <summary>Monthly numbers, events, immunity and held lots.</summary>
        public FireHistory History { get; } = new FireHistory();

        /// <summary>Fires that are burning now.</summary>
        public List<ActiveFire> Active { get; } = new List<ActiveFire>();

        /// <summary>Writes the state as JSON text. month and day are the date of the city.</summary>
        public string ToJson(int month, int day)
        {
            var root = new Dictionary<string, object>();
            root["format"] = Format;
            root["month"] = month;
            root["day"] = day;
            root["buildings"] = Buildings;

            root["schedule"] = new Dictionary<string, object>
            {
                { "startMonth", Schedule.StartMonth },
                { "graceEndMonth", Schedule.GraceEndMonth },
                { "firstFireDone", Schedule.FirstFireDone },
                { "stationSeen", Schedule.StationSeen },
            };

            var months = new List<object>();
            foreach (var pair in History.Months)
            {
                months.Add(new Dictionary<string, object>
                {
                    { "month", pair.Key },
                    { "fires", pair.Value.Fires },
                    { "saved", pair.Value.Saved },
                    { "lost", pair.Value.Lost },
                });
            }

            var events = new List<object>();
            foreach (FireEvent e in History.Events)
            {
                events.Add(new Dictionary<string, object>
                {
                    { "month", e.Month },
                    { "outcome", (int)e.Outcome },
                    { "reason", (int)e.Reason },
                    { "x", e.X },
                    { "z", e.Z },
                    { "kind", (int)e.Kind },
                });
            }

            var fires = new List<object>();
            foreach (var pair in History.FireMonths)
            {
                fires.Add(new Dictionary<string, object> { { "lot", pair.Key }, { "month", pair.Value } });
            }

            var held = new List<object>();
            foreach (var pair in History.LossMonths)
            {
                held.Add(new Dictionary<string, object> { { "lot", pair.Key }, { "month", pair.Value } });
            }

            root["history"] = new Dictionary<string, object>
            {
                { "months", months },
                { "events", events },
                { "fires", fires },
                { "held", held },
            };

            var active = new List<object>();
            foreach (ActiveFire a in Active)
            {
                active.Add(new Dictionary<string, object>
                {
                    { "lot", a.LotIndex },
                    { "x", a.X },
                    { "z", a.Z },
                    { "builtMonth", a.BuiltMonth },
                    { "station", a.StationLot },
                    { "arrival", a.Arrival },
                    { "control", a.Control },
                    { "limit", a.Limit },
                    { "willBeSaved", a.WillBeSaved },
                    { "noCover", (int)a.NoCover },
                    { "elapsed", a.Elapsed },
                    { "phase", (int)a.Phase },
                });
            }
            root["active"] = active;

            return Json.Write(root);
        }

        /// <summary>
        /// Reads a saved state. Never throws. Broken text or a newer format gives a new state and a problem text.
        /// Unknown fields are ignored, a missing field takes its default. When month or day differ from the city,
        /// the rest is kept and the active fires are dropped. More than 8 active fires: the first 8 are kept.
        /// </summary>
        public static FireState FromJson(string text, int cityMonth, int cityDay, out string problem)
        {
            problem = string.Empty;
            try
            {
                return Read(text, cityMonth, cityDay, out problem);
            }
            catch (Exception)
            {
                // Any unexpected shape of the data: start with empty data.
                problem = ProblemBroken;
                return new FireState();
            }
        }

        private static FireState Read(string text, int cityMonth, int cityDay, out string problem)
        {
            problem = string.Empty;
            object root;
            try
            {
                root = Json.Parse(text);
            }
            catch (FormatException)
            {
                problem = ProblemBroken;
                return new FireState();
            }

            var dict = root as Dictionary<string, object>;
            if (dict == null)
            {
                problem = ProblemBroken;
                return new FireState();
            }

            int format = IntOr(dict, "format", DefaultFormat);
            if (format > Format)
            {
                problem = ProblemFormat;
                return new FireState();
            }
            if (format < DefaultFormat)
            {
                problem = ProblemBroken;
                return new FireState();
            }

            var state = new FireState();
            state.Buildings = Math.Max(0, IntOr(dict, "buildings", 0));

            // Missing month or day: treated as another date (the active fires are dropped).
            int month = IntOr(dict, "month", NotBegunMonth);
            int day = IntOr(dict, "day", NotBegunMonth);
            bool sameDate = month == cityMonth && day == cityDay;

            var schedule = Dict(dict, "schedule");
            state.Schedule.Load(
                IntOr(schedule, "startMonth", NotBegunMonth),
                IntOr(schedule, "graceEndMonth", 0),
                BoolOr(schedule, "firstFireDone", false),
                BoolOr(schedule, "stationSeen", false));

            ReadHistory(Dict(dict, "history"), state.History);

            if (!sameDate)
            {
                problem = ProblemDate;
                return state;
            }

            int count = 0;
            foreach (object item in ListOf(dict, "active"))
            {
                var a = item as Dictionary<string, object>;
                if (a == null) continue;
                int lot = IntOr(a, "lot", NoLot);
                if (lot < 0) continue;
                if (count == MaxSavedFires)
                {
                    problem = "too many fires, first " + MaxSavedFires + " kept";
                    break;
                }
                state.Active.Add(new ActiveFire(
                    lot,
                    FloatOr(a, "x"),
                    FloatOr(a, "z"),
                    IntOr(a, "builtMonth", 0),
                    IntOr(a, "station", NoLot),
                    NumOr(a, "arrival", 0.0),
                    NumOr(a, "control", 0.0),
                    NumOr(a, "limit", 0.0),
                    BoolOr(a, "willBeSaved", false),
                    (NoCover)Clamp(IntOr(a, "noCover", 0), 0, MaxNoCover),
                    NumOr(a, "elapsed", 0.0),
                    (FirePhase)Clamp(IntOr(a, "phase", 0), 0, MaxPhase)));
                count++;
            }
            return state;
        }

        private static void ReadHistory(Dictionary<string, object> history, FireHistory target)
        {
            foreach (object item in ListOf(history, "months"))
            {
                var m = item as Dictionary<string, object>;
                int month;
                if (m == null || !TryInt(m, "month", out month)) continue;
                target.SetMonth(month, new YearNumbers(IntOr(m, "fires", 0), IntOr(m, "saved", 0), IntOr(m, "lost", 0)));
            }

            var events = new List<FireEvent>();
            foreach (object item in ListOf(history, "events"))
            {
                var e = item as Dictionary<string, object>;
                if (e == null) continue;
                events.Add(new FireEvent(
                    IntOr(e, "month", 0),
                    (FireOutcome)Clamp(IntOr(e, "outcome", 0), 0, MaxOutcome),
                    (NoCover)Clamp(IntOr(e, "reason", 0), 0, MaxNoCover),
                    FloatOr(e, "x"),
                    FloatOr(e, "z"),
                    (BuildingKind)Clamp(IntOr(e, "kind", 0), 0, MaxKind)));
            }
            target.SetEvents(events);

            foreach (object item in ListOf(history, "fires"))
            {
                var f = item as Dictionary<string, object>;
                int lot = IntOr(f, "lot", NoLot);
                int month;
                if (f != null && lot >= 0 && TryInt(f, "month", out month)) target.RememberFire(lot, month);
            }

            foreach (object item in ListOf(history, "held"))
            {
                var h = item as Dictionary<string, object>;
                int lot = IntOr(h, "lot", NoLot);
                int month;
                if (h != null && lot >= 0 && TryInt(h, "month", out month)) target.HoldLot(lot, month);
            }
        }

        private static Dictionary<string, object> Dict(Dictionary<string, object> parent, string key)
        {
            object value;
            if (parent != null && parent.TryGetValue(key, out value)) return value as Dictionary<string, object>;
            return null;
        }

        private static List<object> ListOf(Dictionary<string, object> parent, string key)
        {
            object value;
            if (parent != null && parent.TryGetValue(key, out value))
            {
                var list = value as List<object>;
                if (list != null) return list;
            }
            return new List<object>();
        }

        // A whole number in int range, or false (missing, not a number, fraction, NaN, infinite).
        private static bool TryInt(Dictionary<string, object> d, string key, out int value)
        {
            value = 0;
            object raw;
            if (d == null || !d.TryGetValue(key, out raw)) return false;
            var number = raw as double?;
            if (number == null) return false;
            double v = number.Value;
            if (double.IsNaN(v) || double.IsInfinity(v) || v != Math.Floor(v)) return false;
            if (v < int.MinValue || v > int.MaxValue) return false;
            value = (int)v;
            return true;
        }

        private static int IntOr(Dictionary<string, object> d, string key, int fallback)
        {
            int value;
            return TryInt(d, key, out value) ? value : fallback;
        }

        private static double NumOr(Dictionary<string, object> d, string key, double fallback)
        {
            object raw;
            if (d == null || !d.TryGetValue(key, out raw)) return fallback;
            var number = raw as double?;
            if (number == null) return fallback;
            double v = number.Value;
            return double.IsNaN(v) || double.IsInfinity(v) ? fallback : v;
        }

        private static float FloatOr(Dictionary<string, object> d, string key)
        {
            return (float)NumOr(d, key, 0.0);
        }

        private static bool BoolOr(Dictionary<string, object> d, string key, bool fallback)
        {
            object raw;
            if (d == null || !d.TryGetValue(key, out raw)) return fallback;
            return raw is bool b ? b : fallback;
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
