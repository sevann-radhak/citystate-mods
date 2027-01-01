using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Yearly
{
    /// <summary>One service building as the watch sees it. Type: the game's service type.</summary>
    public readonly struct WatchedBuilding
    {
        public WatchedBuilding(int lot, int type, int floors, bool busy, float x = 0f, float z = 0f, int? built = null)
        {
            Lot = lot;
            Type = type;
            Floors = floors;
            Busy = busy;
            X = (int)Math.Round(x);
            Z = (int)Math.Round(z);
            Built = built;
        }

        public int Lot { get; }
        public int Type { get; }
        public int Floors { get; }

        /// <summary>Under construction or being expanded: it waits for the month when the work is done.</summary>
        public bool Busy { get; }

        /// <summary>Its place, in metres. The game gives the lot number of a demolished building to a new one: the place tells them apart.</summary>
        public int X { get; }
        public int Z { get; }

        /// <summary>The month when its work ended. An expansion does not change it. Null: not known.</summary>
        public int? Built { get; }
    }

    /// <summary>2.7.0 CA-5: the places of a line of another mod, in metres. Closing: the player removed it and its last vehicles finish.</summary>
    public sealed record WatchedLine(string Key, CityAdvisor.src.Core.Transit.TransitMode Mode, bool Closing, IReadOnlyList<(int X, int Z)> Stops);

    /// <summary>The city in one month, for <see cref="EventWatch"/>. A null list was not read: its part waits for the next month.</summary>
    public sealed record WatchInput
    {
        public int Month { get; init; }
        public IReadOnlyList<WatchedBuilding> Buildings { get; init; }

        /// <summary>The bus lines: id and number.</summary>
        public IReadOnlyList<(int Id, int Number)> Lines { get; init; }

        /// <summary>The ferry, cable car and other lines of another mod: key, number, name and kind (2.5.1). Null without such a mod.</summary>
        public IReadOnlyList<(string Key, int Number, string Name, CityAdvisor.src.Core.Transit.TransitMode Mode)> Ferries { get; init; }

        /// <summary>2.5.1: which build of the other mod gave <see cref="Ferries"/> (OutsideTransit.Source). Null: not known.</summary>
        public string FerrySource { get; init; }

        /// <summary>2.7.0 CA-5: the stops of <see cref="Ferries"/>. Null: not known.</summary>
        public IReadOnlyList<WatchedLine> FerryPlaces { get; init; }

        public int? Residents { get; init; }

        /// <summary>The monthly balance. Null when the game has not confirmed it yet.</summary>
        public double? Flow { get; init; }

        public double? Debt { get; init; }
        public bool Bankrupt { get; init; }
    }

    /// <summary>
    /// Finds the events of the city: it compares each month with the one before. The first look only takes notes: what was there
    /// already is not news, but a building tells the month it was built, so the new ones of the last two years count. After a hole of more than two months, or a month before the last one, it takes notes again. Pure logic.
    /// </summary>
    public sealed class EventWatch
    {
        public const int MaxStep = 2;

        /// <summary>A building of the same lot and type farther than this is another one.</summary>
        public const int SamePlace = 10;

        /// <summary>The events kept: this year and the last one.</summary>
        public const int KeepMonths = 25;

        /// <summary>A bound for the file.</summary>
        public const int MaxEvents = 400;

        /// <summary>Months below zero that make "positive again" news.</summary>
        public const int RedMonths = 3;

        public static readonly IReadOnlyList<int> Marks = new[]
        {
            1_000, 2_000, 5_000, 10_000, 20_000, 50_000, 100_000, 200_000, 500_000, 1_000_000,
        };

        private readonly List<CityEvent> events = new();

        public IReadOnlyList<CityEvent> Events => events;

        /// <summary>What the watch knows. Public for the save file.</summary>
        public int? LastMonth { get; set; }
        public Dictionary<int, (int Type, int Floors, int X, int Z)> Buildings { get; private set; }
        public HashSet<int> Types { get; } = new();
        public HashSet<int> Lines { get; private set; }
        public HashSet<string> Ferries { get; private set; }

        /// <summary>2.5.1: the source of the last ferry list (OutsideTransit.Source). A change of it means a new build of the other mod: its lines are noted, not told as news.</summary>
        public string FerrySource { get; private set; }

        // 2.7.0 CA-5: the stops of the last ferry list. Not in the save file: after a load the first look has none to compare.
        private IReadOnlyList<WatchedLine> ferryPlaces;

        /// <summary>The highest mark of residents passed. Null before the first look.</summary>
        public int? Mark { get; set; }
        public bool HadDebt { get; set; }
        public bool Bankrupt { get; set; }
        public int MonthsInRed { get; set; }

        public void Clear()
        {
            events.Clear();
            Types.Clear();
            Mark = null;
            Forget();
        }

        public void Restore(IEnumerable<CityEvent> saved, IEnumerable<(int Lot, int Type, int Floors, int X, int Z)> buildings, IEnumerable<int> types, IEnumerable<int> lines,
            IEnumerable<string> ferries = null, string ferrySource = null)
        {
            events.Clear();
            events.AddRange(saved ?? Enumerable.Empty<CityEvent>());
            Buildings = buildings?.GroupBy(b => b.Lot).ToDictionary(g => g.Key, g => (g.First().Type, g.First().Floors, g.First().X, g.First().Z));
            Types.Clear();
            Types.UnionWith(types ?? Enumerable.Empty<int>());
            Lines = lines != null ? new HashSet<int>(lines) : null;
            Ferries = ferries != null ? new HashSet<string>(ferries) : null;
            FerrySource = ferrySource;
            ferryPlaces = null;
        }

        /// <summary>The months are not next to each other: the old notes cannot be compared. The mark and the types seen stay.</summary>
        private void Forget()
        {
            LastMonth = null;
            Buildings = null;
            Lines = null;
            Ferries = null;
            FerrySource = null;
            ferryPlaces = null;
            HadDebt = false;
            Bankrupt = false;
            MonthsInRed = 0;
        }

        /// <summary>One look at the city. Call it once for each month.</summary>
        public void Look(WatchInput now)
        {
            if (now == null || now.Month < 0 || LastMonth == now.Month)
            {
                return;
            }
            bool back = LastMonth.HasValue && now.Month < LastMonth.Value;
            // Buildings finished after this month are new, also when the notes start again.
            int since = back ? now.Month - 1 : LastMonth ?? -1;
            if (back || (LastMonth.HasValue && now.Month - LastMonth.Value > MaxStep))
            {
                Forget();
            }
            if (back)
            {
                events.RemoveAll(e => e.Month >= now.Month);
            }

            bool first = !LastMonth.HasValue;
            LookAtBuildings(now, since);
            LookAtLines(now);
            LookAtFerries(now);
            LookAtResidents(now);
            LookAtMoney(now, first);
            LastMonth = now.Month;
            events.RemoveAll(e => e.Month <= now.Month - KeepMonths);
            if (events.Count > MaxEvents)
            {
                events.RemoveRange(0, events.Count - MaxEvents);
            }
        }

        private void Add(int month, CityEventKind kind, int subject = 0, double value = 0.0) => events.Add(new CityEvent(month, kind, subject, value));

        private void LookAtBuildings(WatchInput now, int since)
        {
            // An empty list after a full one is a read that failed, not a city that lost everything.
            if (now.Buildings == null || (now.Buildings.Count == 0 && Buildings != null && Buildings.Count > 0))
            {
                return;
            }

            bool notes = Buildings == null;
            Dictionary<int, (int Type, int Floors, int X, int Z)> known = Buildings ?? new Dictionary<int, (int Type, int Floors, int X, int Z)>();
            var next = new Dictionary<int, (int Type, int Floors, int X, int Z)>();
            foreach (WatchedBuilding b in now.Buildings)
            {
                if (b.Type < 0)
                {
                    continue;
                }
                bool had = known.TryGetValue(b.Lot, out (int Type, int Floors, int X, int Z) old) && Same(old, b);
                if (b.Busy)
                {
                    if (had)
                    {
                        next[b.Lot] = old;
                    }
                    continue;
                }

                next[b.Lot] = (b.Type, b.Floors, b.X, b.Z);
                bool newType = Types.Add(b.Type);
                if (notes)
                {
                    if (b.Built > since && b.Built <= now.Month && b.Built > now.Month - KeepMonths)
                    {
                        Add(b.Built.Value, CityEventKind.NewBuilding, b.Type);   // Not "the first": an older one can be gone
                    }
                    continue;
                }
                if (!had)
                {
                    Add(now.Month, newType ? CityEventKind.FirstBuilding : CityEventKind.NewBuilding, b.Type);
                }
                else if (b.Floors > old.Floors)
                {
                    Add(now.Month, CityEventKind.Expanded, b.Type);
                }
            }

            if (!notes)
            {
                Dictionary<int, WatchedBuilding> present = now.Buildings.GroupBy(b => b.Lot).ToDictionary(g => g.Key, g => g.First());
                foreach (KeyValuePair<int, (int Type, int Floors, int X, int Z)> gone in known.Where(k => !present.TryGetValue(k.Key, out WatchedBuilding b) || !Same(k.Value, b)))
                {
                    Add(now.Month, CityEventKind.Removed, gone.Value.Type);
                }
            }
            Buildings = next;
        }

        private static bool Same((int Type, int Floors, int X, int Z) old, WatchedBuilding b) =>
            old.Type == b.Type && Math.Abs(old.X - b.X) <= SamePlace && Math.Abs(old.Z - b.Z) <= SamePlace;

        private void LookAtLines(WatchInput now)
        {
            if (now.Lines == null)
            {
                return;
            }
            if (Lines != null)
            {
                foreach ((int id, int number) in now.Lines.Where(l => !Lines.Contains(l.Id)))
                {
                    Add(now.Month, CityEventKind.NewLine, number);
                }
            }
            Lines = new HashSet<int>(now.Lines.Select(l => l.Id));
        }

        private void LookAtFerries(WatchInput now)
        {
            // An empty list after a full one can be a mod that is not ready: the notes stay.
            if (now.Ferries == null || (now.Ferries.Count == 0 && Ferries != null && Ferries.Count > 0))
            {
                return;
            }
            // 2.5.1: another build of the other mod (or a list saved before this field): the lines are noted, not told.
            bool trusted = Ferries != null && now.FerrySource == FerrySource;
            if (trusted)
            {
                HashSet<string> rebuilt = Rebuilt(now);
                // One list of known keys for every kind: a line that 2.5.0 noted as a ferry is not news again as a cable car.
                foreach ((string key, int number, string name, CityAdvisor.src.Core.Transit.TransitMode mode) in now.Ferries.Where(f => !Ferries.Contains(f.Key) && !rebuilt.Contains(f.Key)))
                {
                    CityEventKind kind = mode == CityAdvisor.src.Core.Transit.TransitMode.CableCar ? CityEventKind.NewCableCar
                        : mode == CityAdvisor.src.Core.Transit.TransitMode.OtherLine ? CityEventKind.NewOtherLine
                        : CityEventKind.NewFerry;
                    events.Add(new CityEvent(now.Month, kind, number, 0.0, name));
                }
            }
            Ferries = new HashSet<string>(now.Ferries.Select(f => f.Key));
            FerrySource = now.FerrySource;
            ferryPlaces = now.FerryPlaces;
        }

        /// <summary>
        /// 2.7.0 CA-5: the new keys that are an old line with other stops. The other mod can give a new id to a line when the player removes or
        /// adds a stop: the old key is gone or closing in the same look, and the two share two stops or more. Each old line counts once.
        /// </summary>
        private HashSet<string> Rebuilt(WatchInput now)
        {
            var result = new HashSet<string>();
            if (ferryPlaces == null || now.FerryPlaces == null)
            {
                return result;
            }
            List<WatchedLine> gone = ferryPlaces.Where(o => !o.Closing && !now.FerryPlaces.Any(n => n.Key == o.Key && !n.Closing)).ToList();
            foreach (WatchedLine line in now.FerryPlaces.Where(n => !n.Closing && !Ferries.Contains(n.Key)))
            {
                WatchedLine old = gone.FirstOrDefault(o => o.Mode == line.Mode && o.Stops.Count(a => line.Stops.Any(b => Near(a, b))) >= 2);
                if (old != null)
                {
                    gone.Remove(old);
                    result.Add(line.Key);
                }
            }
            return result;
        }

        private static bool Near((int X, int Z) a, (int X, int Z) b) => Math.Abs(a.X - b.X) <= SamePlace && Math.Abs(a.Z - b.Z) <= SamePlace;

        private void LookAtResidents(WatchInput now)
        {
            if (!now.Residents.HasValue)
            {
                return;
            }
            int mark = Marks.Where(m => m <= now.Residents.Value).DefaultIfEmpty(0).Max();
            if (Mark.HasValue && mark > Mark.Value)
            {
                Add(now.Month, CityEventKind.Residents, 0, mark);
            }
            Mark = Math.Max(Mark ?? 0, mark);
        }

        private void LookAtMoney(WatchInput now, bool first)
        {
            if (now.Debt.HasValue)
            {
                bool debt = now.Debt.Value >= 1.0;
                if (HadDebt && !debt)
                {
                    Add(now.Month, CityEventKind.DebtPaid);
                }
                HadDebt = debt;
            }
            if (now.Flow.HasValue)
            {
                if (now.Flow.Value >= 0.0 && MonthsInRed >= RedMonths)
                {
                    Add(now.Month, CityEventKind.BackInBlack);
                }
                MonthsInRed = now.Flow.Value < 0.0 ? MonthsInRed + 1 : 0;
            }
            if (now.Bankrupt && !Bankrupt && !first)
            {
                Add(now.Month, CityEventKind.Bankrupt);
            }
            Bankrupt = now.Bankrupt;
        }
    }
}
