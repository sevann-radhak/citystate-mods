using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>One unit that is out: its station, whether it is a ladder, and the time it is back.</summary>
    public readonly struct BusyUnit
    {
        public BusyUnit(int station, bool ladder, double until)
        {
            Station = station;
            Ladder = ladder;
            Until = until;
        }

        /// <summary>Lot of the station.</summary>
        public int Station { get; }

        /// <summary>True for a ladder, false for an engine.</summary>
        public bool Ladder { get; }

        /// <summary>Game time at which the unit is home again.</summary>
        public double Until { get; }
    }

    /// <summary>Units of all stations that are busy now.</summary>
    public sealed class Fleet
    {
        // Quality limits in percent.
        private const double FirstEngineBelow = 50.0;
        private const double ThirdEngineFrom = 110.0;

        private readonly List<BusyUnit> _busy = new List<BusyUnit>();

        /// <summary>Engines of a station with this quality (in percent).</summary>
        public static int Engines(double quality)
        {
            if (double.IsNaN(quality) || quality <= 0.0) return 0;
            if (quality < FirstEngineBelow) return 1;
            if (quality >= ThirdEngineFrom) return 3;
            return 2;
        }

        /// <summary>Ladders of a station with this quality (in percent): 1 or none.</summary>
        public static int Ladders(double quality)
        {
            if (double.IsNaN(quality) || quality <= 0.0) return 0;
            return 1;
        }

        /// <summary>Busy units with this list, as a read-only view.</summary>
        public IReadOnlyList<BusyUnit> Busy => _busy.AsReadOnly();

        /// <summary>Mark one unit as busy until this game time.</summary>
        public void Send(int station, bool ladder, double until)
        {
            _busy.Add(new BusyUnit(station, ladder, until));
        }

        /// <summary>
        /// Keeps <paramref name="count"/> units of a station that are busy now out until a later time: the ones that are home soonest.
        /// Missing units are sent.
        /// </summary>
        public void Extend(int station, bool ladder, int count, double until, double now)
        {
            if (count <= 0) return;

            var busy = new List<int>();
            for (int i = 0; i < _busy.Count; i++)
            {
                BusyUnit unit = _busy[i];
                if (unit.Station == station && unit.Ladder == ladder && unit.Until > now) busy.Add(i);
            }
            busy.Sort((a, b) => _busy[a].Until.CompareTo(_busy[b].Until));

            int extended = Math.Min(count, busy.Count);
            for (int j = 0; j < extended; j++)
            {
                int i = busy[j];
                _busy[i] = new BusyUnit(station, ladder, Math.Max(_busy[i].Until, until));
            }
            for (int k = extended; k < count; k++) Send(station, ladder, until);
        }

        /// <summary>Units of a station that can go now: total minus busy, never below 0.</summary>
        public int Free(int station, bool ladder, double quality, double now)
        {
            int free = Total(ladder, quality) - BusyCount(station, ladder, now);
            return Math.Max(0, free);
        }

        /// <summary>
        /// Time at which a unit of the station can go. Now when one is free, the time of the
        /// next unit that comes home otherwise, and +infinity when the station has no units.
        /// </summary>
        public double NextFree(int station, bool ladder, double quality, double now)
        {
            int total = Total(ladder, quality);
            if (total <= 0) return double.PositiveInfinity;

            var untils = new List<double>();
            foreach (BusyUnit unit in _busy)
            {
                if (unit.Station == station && unit.Ladder == ladder && unit.Until > now)
                {
                    untils.Add(unit.Until);
                }
            }

            if (untils.Count < total) return now;

            untils.Sort();
            return untils[untils.Count - total];
        }

        /// <summary>Remove the units that are home at this time.</summary>
        public void Prune(double now)
        {
            _busy.RemoveAll(unit => !(unit.Until > now));
        }

        /// <summary>Remove all busy units.</summary>
        public void Clear()
        {
            _busy.Clear();
        }

        /// <summary>Replace the busy units with these ones.</summary>
        public void Restore(IEnumerable<BusyUnit> units)
        {
            _busy.Clear();
            if (units == null) return;
            _busy.AddRange(units);
        }

        private static int Total(bool ladder, double quality)
        {
            return ladder ? Ladders(quality) : Engines(quality);
        }

        private int BusyCount(int station, bool ladder, double now)
        {
            int count = 0;
            foreach (BusyUnit unit in _busy)
            {
                if (unit.Station == station && unit.Ladder == ladder && unit.Until > now) count++;
            }
            return count;
        }
    }
}
