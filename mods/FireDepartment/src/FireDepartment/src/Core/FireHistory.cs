using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>Fire counts of one year (12 months) or of one month.</summary>
    public readonly struct YearNumbers
    {
        /// <summary>Create the numbers.</summary>
        public YearNumbers(int fires, int saved, int lost, int putOut = 0)
        {
            PutOut = putOut;
            Fires = fires;
            Saved = saved;
            Lost = lost;
        }

        /// <summary>Fires that ended.</summary>
        public int Fires { get; }

        /// <summary>Fires where the building was saved.</summary>
        public int Saved { get; }

        /// <summary>Fires where the building was lost.</summary>
        public int Lost { get; }

        /// <summary>Small fires that the people put out. They are not part of the other numbers.</summary>
        public int PutOut { get; }
    }

    /// <summary>Result of a fire, as shown to the player. Damaged: no crew came in time, but the option keeps the building.</summary>
    public enum FireOutcome { Saved, Lost, Damaged }

    /// <summary>One line of the event list. Get-only.</summary>
    public readonly struct FireEvent
    {
        /// <summary>Create the event.</summary>
        public FireEvent(int month, FireOutcome outcome, NoCover reason, float x, float z, BuildingKind kind, bool landmark = false)
        {
            Month = month;
            Outcome = outcome;
            Reason = reason;
            X = x;
            Z = z;
            Kind = kind;
            Landmark = landmark;
        }

        /// <summary>Month of the event.</summary>
        public int Month { get; }

        /// <summary>Saved, lost or damaged.</summary>
        public FireOutcome Outcome { get; }

        /// <summary>Why (None when covered).</summary>
        public NoCover Reason { get; }

        /// <summary>Position, x.</summary>
        public float X { get; }

        /// <summary>Position, z.</summary>
        public float Z { get; }

        /// <summary>Kind of building.</summary>
        public BuildingKind Kind { get; }

        /// <summary>True when the lot is a protected landmark (its fire could not destroy it).</summary>
        public bool Landmark { get; }
    }

    /// <summary>Monthly numbers, last events, immunity of lots after a fire, and held (empty) lots.</summary>
    public sealed class FireHistory
    {
        /// <summary>Months kept for the yearly numbers (the last 12 are summed by <see cref="Last12Months"/>).</summary>
        public const int WindowMonths = 12;

        /// <summary>Months of numbers kept, for the news of a year and its paper.</summary>
        public const int KeptMonths = 24;

        /// <summary>Most events kept.</summary>
        public const int MaxEvents = 5;

        /// <summary>Most notable fires kept: every lost building and every fire in a landmark.</summary>
        public const int MaxNotable = 30;

        /// <summary>A lot with a fire gets no new fire for this many months.</summary>
        public const int ImmuneMonths = 24;

        /// <summary>A lost lot stays empty for this many months.</summary>
        public const int EmptyMonths = 6;

        private readonly Dictionary<int, YearNumbers> _months = new Dictionary<int, YearNumbers>();
        private readonly List<FireEvent> _events = new List<FireEvent>();
        private readonly List<FireEvent> _notable = new List<FireEvent>();
        private readonly Dictionary<int, int> _fireMonth = new Dictionary<int, int>(); // lot -> month of the fire
        private readonly Dictionary<int, int> _lossMonth = new Dictionary<int, int>(); // lot -> month of the loss

        /// <summary>Newest first, at most 5.</summary>
        public IReadOnlyList<FireEvent> Events => _events;

        /// <summary>Newest first, at most 30: every lost building and every fire in a landmark. Drills are never in it.</summary>
        public IReadOnlyList<FireEvent> Notable => _notable;

        /// <summary>Count a fire that ended in this month. A fire that still burns does not count: its result has no month yet.</summary>
        public void Count(int month, FireOutcome outcome)
        {
            Add(month, 1, outcome == FireOutcome.Saved ? 1 : 0, outcome == FireOutcome.Lost ? 1 : 0);
        }

        /// <summary>Count a small fire that the people put out in this month.</summary>
        public void CountPutOut(int month) => Add(month, 0, 0, 0, 1);

        /// <summary>Sum of the months month-11 to month.</summary>
        public YearNumbers Last12Months(int month)
        {
            int fires = 0, saved = 0, lost = 0, putOut = 0;
            foreach (var pair in _months)
            {
                if (pair.Key < month - (WindowMonths - 1) || pair.Key > month) continue;
                fires += pair.Value.Fires;
                saved += pair.Value.Saved;
                lost += pair.Value.Lost;
                putOut += pair.Value.PutOut;
            }
            return new YearNumbers(fires, saved, lost, putOut);
        }

        /// <summary>Sum of the months from <paramref name="fromMonth"/> to <paramref name="toMonth"/>, both included, from the kept months.</summary>
        public YearNumbers Between(int fromMonth, int toMonth)
        {
            int fires = 0, saved = 0, lost = 0, putOut = 0;
            foreach (var pair in _months)
            {
                if (pair.Key < fromMonth || pair.Key > toMonth) continue;
                fires += pair.Value.Fires;
                saved += pair.Value.Saved;
                lost += pair.Value.Lost;
                putOut += pair.Value.PutOut;
            }
            return new YearNumbers(fires, saved, lost, putOut);
        }

        /// <summary>Add an event. The newest is first; only 5 are kept. A lost building or a landmark fire is also kept in <see cref="Notable"/>.</summary>
        public void AddEvent(FireEvent e)
        {
            _events.Insert(0, e);
            if (_events.Count > MaxEvents) _events.RemoveAt(_events.Count - 1);

            if (e.Outcome != FireOutcome.Lost && !e.Landmark) return;
            _notable.Insert(0, e);
            if (_notable.Count > MaxNotable) _notable.RemoveAt(_notable.Count - 1);
        }

        /// <summary>Remember the month of a fire at a lot (no new fire for 24 months).</summary>
        public void RememberFire(int lot, int month) { _fireMonth[lot] = month; }

        /// <summary>True while month is before the fire month + 24. False before the stored month.</summary>
        public bool IsImmune(int lot, int month)
        {
            return InWindow(_fireMonth, lot, month, ImmuneMonths);
        }

        /// <summary>Remember that a lot is empty since this month (6 months).</summary>
        public void HoldLot(int lot, int month) { _lossMonth[lot] = month; }

        /// <summary>True while month is before the loss month + 6. False before the stored month.</summary>
        public bool IsHeld(int lot, int month)
        {
            return InWindow(_lossMonth, lot, month, EmptyMonths);
        }

        /// <summary>Months until a new building can come on a held lot. 0 when the lot is not held.</summary>
        public int MonthsHeld(int lot, int month)
        {
            return IsHeld(lot, month) ? _lossMonth[lot] + EmptyMonths - month : 0;
        }

        /// <summary>True when any lot is held in this month.</summary>
        public bool HasHeldLots(int month)
        {
            foreach (var lot in _lossMonth.Keys)
            {
                if (IsHeld(lot, month)) return true;
            }
            return false;
        }

        /// <summary>Remove a lot from both lists.</summary>
        public void Forget(int lot)
        {
            _fireMonth.Remove(lot);
            _lossMonth.Remove(lot);
        }

        /// <summary>Remove the entries that have no effect from this month on.</summary>
        public void Prune(int month)
        {
            PruneList(_fireMonth, month, ImmuneMonths);
            PruneList(_lossMonth, month, EmptyMonths);
        }

        // Used when a saved city is read (FireState).
        internal IEnumerable<KeyValuePair<int, YearNumbers>> Months => _months;
        internal IEnumerable<KeyValuePair<int, int>> FireMonths => _fireMonth;
        internal IEnumerable<KeyValuePair<int, int>> LossMonths => _lossMonth;

        internal void SetMonth(int month, YearNumbers numbers) { _months[month] = numbers; }

        internal void SetEvents(IList<FireEvent> events)
        {
            _events.Clear();
            for (int i = 0; i < events.Count && i < MaxEvents; i++) _events.Add(events[i]);
        }

        internal void SetNotable(IList<FireEvent> events)
        {
            _notable.Clear();
            for (int i = 0; i < events.Count && i < MaxNotable; i++) _notable.Add(events[i]);
        }

        private void Add(int month, int fires, int saved, int lost, int putOut = 0)
        {
            YearNumbers n;
            _months.TryGetValue(month, out n);
            _months[month] = new YearNumbers(n.Fires + fires, n.Saved + saved, n.Lost + lost, n.PutOut + putOut);

            // Delete months that are no longer in the kept window (24 months).
            var old = new List<int>();
            foreach (int key in _months.Keys)
            {
                if (key < month - (KeptMonths - 1)) old.Add(key);
            }
            foreach (int key in old) _months.Remove(key);
        }

        private static bool InWindow(Dictionary<int, int> stored, int lot, int month, int months)
        {
            int start;
            if (!stored.TryGetValue(lot, out start)) return false;
            if (month < start) return false; // an older city than the stored month
            return month < start + months;
        }

        private static void PruneList(Dictionary<int, int> stored, int month, int months)
        {
            var done = new List<int>();
            foreach (var pair in stored)
            {
                if (month >= pair.Value + months) done.Add(pair.Key);
            }
            foreach (int lot in done) stored.Remove(lot);
        }
    }
}
