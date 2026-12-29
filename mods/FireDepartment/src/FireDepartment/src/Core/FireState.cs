using System;
using System.Collections.Generic;
using System.Globalization;

namespace FireDepartment.Core
{
    /// <summary>A building that was a fire station of this mod: its lot and the month it was built.</summary>
    public readonly struct BrickStation
    {
        public BrickStation(int lot, int builtMonth)
        {
            Lot = lot;
            BuiltMonth = builtMonth;
        }

        /// <summary>Index of the lot.</summary>
        public int Lot { get; }

        /// <summary>Month in which the building was built.</summary>
        public int BuiltMonth { get; }
    }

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
        private const int MaxKind = 4;        // BuildingKind: Home .. Factory, Public
        private const int MaxPhase = 3;       // FirePhase: Burning .. Lost
        private const int MaxLevel = 3;       // FireLevel: Small .. Extreme
        private const int MaxCrews = 2;
        private const int MaxUnits = 3;       // of one kind in one crew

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

        /// <summary>Units that are out.</summary>
        public Fleet Fleet { get; } = new Fleet();

        /// <summary>How hard the city is tested now, for the dynamic frequency.</summary>
        public Pressure Pressure { get; } = new Pressure();

        /// <summary>Places of the last losses.</summary>
        public Scars Scars { get; } = new Scars();

        /// <summary>Buildings damaged by the last fires, repaired over some months.</summary>
        public Damages Damages { get; } = new Damages();

        /// <summary>Buildings that were fire stations of this mod in the city, with the month they were built. No duplicates.</summary>
        public List<BrickStation> BrickStations { get; } = new List<BrickStation>();

        /// <summary>Game seconds since the mod started in this city. The clock of the units.</summary>
        public double Clock { get; set; }

        /// <summary>
        /// Adds the records that are not in the list yet. The records that are there stay, in their order: the older record of a
        /// building comes first.
        /// </summary>
        public void MergeBrickStations(IEnumerable<BrickStation> records)
        {
            foreach (BrickStation record in records) AddBrickStation(record);
        }

        private void AddBrickStation(BrickStation record)
        {
            if (record.Lot < 0) return;
            foreach (BrickStation known in BrickStations)
            {
                if (known.Lot == record.Lot && known.BuiltMonth == record.BuiltMonth) return;
            }
            BrickStations.Add(record);
        }

        /// <summary>Writes the state as JSON text. month and day are the date of the city.</summary>
        public string ToJson(int month, int day)
        {
            var root = new Dictionary<string, object>();
            root["format"] = Format;
            root["month"] = month;
            root["day"] = day;
            root["buildings"] = Buildings;
            root["clock"] = Clock;
            root["pressure"] = Pressure.Value;

            var busy = new List<object>();
            foreach (BusyUnit unit in Fleet.Busy)
            {
                if (unit.Until > Clock) busy.Add(new Dictionary<string, object> { { "station", unit.Station }, { "ladder", unit.Ladder }, { "until", unit.Until } });
            }
            root["busy"] = busy;

            var scars = new List<object>();
            foreach (Scar scar in Scars.Places)
            {
                scars.Add(new Dictionary<string, object> { { "x", scar.X }, { "z", scar.Z }, { "month", scar.Month } });
            }
            root["scars"] = scars;

            var damages = new List<object>();
            foreach (DamagedLot d in Damages.Lots)
            {
                damages.Add(new Dictionary<string, object> { { "lot", d.Lot }, { "built", d.BuiltMonth }, { "month", d.Month }, { "share", d.Share } });
            }
            root["damages"] = damages;

            // Written only when there is one: a file without the list is read as before.
            if (BrickStations.Count > 0)
            {
                var bricks = new List<object>();
                foreach (BrickStation brick in BrickStations)
                {
                    bricks.Add(new Dictionary<string, object> { { "lot", brick.Lot }, { "built", brick.BuiltMonth } });
                }
                root["brickStations"] = bricks;
            }

            root["schedule"] = new Dictionary<string, object>
            {
                { "startMonth", Schedule.StartMonth },
                { "graceEndMonth", Schedule.GraceEndMonth },
                { "graceEndDay", Schedule.GraceEndDay },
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
                    { "putOut", pair.Value.PutOut },
                });
            }

            var events = new List<object>();
            foreach (FireEvent e in History.Events) events.Add(EventObject(e));

            // Written as a list in every file; a file without it is read with an empty list.
            var notable = new List<object>();
            foreach (FireEvent e in History.Notable) notable.Add(EventObject(e));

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
                { "notable", notable },
                { "fires", fires },
                { "held", held },
            };

            var active = new List<object>();
            foreach (ActiveFire a in Active)
            {
                if (a.Drill) continue; // a fire drill is not saved

                var crews = new List<object>();
                foreach (Crew crew in a.Crews)
                {
                    crews.Add(new Dictionary<string, object>
                    {
                        { "station", crew.Station },
                        { "engines", crew.Engines },
                        { "ladders", crew.Ladders },
                        { "departure", crew.Departure },
                        { "arrival", crew.Arrival },
                    });
                }
                active.Add(new Dictionary<string, object>
                {
                    { "level", (int)a.Level },
                    { "chain", a.Chain },
                    { "crews", crews },
                    { "allBusy", a.AllBusy },
                    { "spreadChecked", a.SpreadChecked },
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
                BoolOr(schedule, "stationSeen", false),
                Clamp(IntOr(schedule, "graceEndDay", 1), 1, FireSchedule.DaysPerMonth));

            ReadHistory(Dict(dict, "history"), state.History);
            state.Clock = Math.Max(0.0, NumOr(dict, "clock", 0.0));
            state.Pressure.Load(NumOr(dict, "pressure", 1.0));
            foreach (object item in ListOf(dict, "scars"))
            {
                var s = item as Dictionary<string, object>;
                int scarMonth;
                if (s != null && TryInt(s, "month", out scarMonth)) state.Scars.Add(new Scar(FloatOr(s, "x"), FloatOr(s, "z"), scarMonth));
            }

            // Kept also for another date, like the scars. A file of 1.2.0 has no list.
            foreach (object item in ListOf(dict, "damages"))
            {
                var d = item as Dictionary<string, object>;
                int lot = IntOr(d, "lot", NoLot);
                int damageMonth;
                if (d == null || lot < 0 || !TryInt(d, "month", out damageMonth)) continue;
                double share = Math.Min(1.0, Math.Max(0.0, NumOr(d, "share", 0.0)));
                state.Damages.Add(new DamagedLot(lot, IntOr(d, "built", 0), damageMonth, share));
            }

            // A city, not a date: kept for another date too. A broken entry is skipped.
            foreach (object item in ListOf(dict, "brickStations"))
            {
                var b = item as Dictionary<string, object>;
                int lot = IntOr(b, "lot", NoLot);
                int built;
                if (b != null && lot >= 0 && TryInt(b, "built", out built) && built >= 0) state.AddBrickStation(new BrickStation(lot, built));
            }

            if (!sameDate)
            {
                problem = ProblemDate;
                return state;
            }

            var units = new List<BusyUnit>();
            foreach (object item in ListOf(dict, "busy"))
            {
                var u = item as Dictionary<string, object>;
                int station = IntOr(u, "station", NoLot);
                if (station >= 0) units.Add(new BusyUnit(station, BoolOr(u, "ladder", false), NumOr(u, "until", 0.0)));
            }
            state.Fleet.Restore(units);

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
                    (FirePhase)Clamp(IntOr(a, "phase", 0), 0, MaxPhase)).With(
                    (FireLevel)Clamp(IntOr(a, "level", (int)FireLevel.Moderate), 0, MaxLevel),
                    Clamp(IntOr(a, "chain", 1), 1, Spread.MaxChain),
                    ReadCrews(a),
                    BoolOr(a, "allBusy", false),
                    BoolOr(a, "spreadChecked", false)));
                count++;
            }
            return state;
        }

        // A file of version 1.1.0 has no crews: one engine is on its way from the station of the fire.
        private static List<Crew> ReadCrews(Dictionary<string, object> fire)
        {
            var crews = new List<Crew>();
            if (!fire.ContainsKey("crews"))
            {
                int station = IntOr(fire, "station", NoLot);
                if (station >= 0 && IntOr(fire, "noCover", 0) == 0) crews.Add(new Crew(station, 1, 0, 0.0, NumOr(fire, "arrival", 0.0)));
                return crews;
            }
            foreach (object item in ListOf(fire, "crews"))
            {
                var c = item as Dictionary<string, object>;
                int station = IntOr(c, "station", NoLot);
                if (station < 0 || crews.Count == MaxCrews) continue;
                crews.Add(new Crew(station, Clamp(IntOr(c, "engines", 1), 0, MaxUnits), Clamp(IntOr(c, "ladders", 0), 0, MaxUnits),
                    NumOr(c, "departure", 0.0), NumOr(c, "arrival", 0.0)));
            }
            return crews;
        }

        private static void ReadHistory(Dictionary<string, object> history, FireHistory target)
        {
            foreach (object item in ListOf(history, "months"))
            {
                var m = item as Dictionary<string, object>;
                int month;
                if (m == null || !TryInt(m, "month", out month)) continue;
                target.SetMonth(month, new YearNumbers(IntOr(m, "fires", 0), IntOr(m, "saved", 0), IntOr(m, "lost", 0), IntOr(m, "putOut", 0)));
            }

            var events = new List<FireEvent>();
            foreach (object item in ListOf(history, "events"))
            {
                var e = item as Dictionary<string, object>;
                if (e != null) events.Add(ReadEvent(e));
            }
            target.SetEvents(events);

            // A file of an older version has no "notable" list: it stays empty.
            var notable = new List<FireEvent>();
            foreach (object item in ListOf(history, "notable"))
            {
                var e = item as Dictionary<string, object>;
                if (e != null) notable.Add(ReadEvent(e));
            }
            target.SetNotable(notable);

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

        private static Dictionary<string, object> EventObject(FireEvent e)
        {
            return new Dictionary<string, object>
            {
                { "month", e.Month },
                { "outcome", (int)e.Outcome },
                { "reason", (int)e.Reason },
                { "x", e.X },
                { "z", e.Z },
                { "kind", (int)e.Kind },
                { "landmark", e.Landmark },
            };
        }

        private static FireEvent ReadEvent(Dictionary<string, object> e)
        {
            var kind = (BuildingKind)Clamp(IntOr(e, "kind", 0), 0, MaxKind);
            return new FireEvent(
                IntOr(e, "month", 0),
                PublicBuildings.Outcome(kind, (FireOutcome)Clamp(IntOr(e, "outcome", 0), 0, MaxOutcome)),
                (NoCover)Clamp(IntOr(e, "reason", 0), 0, MaxNoCover),
                FloatOr(e, "x"),
                FloatOr(e, "z"),
                kind,
                BoolOr(e, "landmark", false));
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
