using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>Phase of a fire. The order is the order of progress: a phase never goes back.</summary>
    public enum FirePhase { Burning = 0, CrewArrived = 1, Saved = 2, Lost = 3 }

    /// <summary>One burning building, with its forecast and its game time.</summary>
    public sealed class ActiveFire
    {
        // Smoke: starts at 0.25 and reaches 1 at the limit.
        private const double SmokeStart = 0.25;
        private const double SmokeRange = 0.75;

        // Smoke after the crew arrives (saved fire): falls to 0.1 at arrival + control.
        private const double SmokeEndValue = 0.1;

        // Smoke of a small fire.
        private const double SmallSmoke = 0.25;

        /// <summary>Index of the burning lot.</summary>
        public int LotIndex { get; private set; }

        /// <summary>Centre of the lot, x.</summary>
        public float X { get; private set; }

        /// <summary>Centre of the lot, z.</summary>
        public float Z { get; private set; }

        /// <summary>Month in which the building was built (checked again on every step).</summary>
        public int BuiltMonth { get; private set; }

        /// <summary>Index of the station lot, -1 when there is none.</summary>
        public int StationLot { get; private set; }

        /// <summary>Game seconds since the fire started.</summary>
        public double Elapsed { get; private set; }

        /// <summary>Game seconds until the crew arrives.</summary>
        public double Arrival { get; private set; }

        /// <summary>Game seconds the crew needs on site.</summary>
        public double Control { get; private set; }

        /// <summary>Game seconds until the building is lost (with the random limit factor).</summary>
        public double Limit { get; private set; }

        /// <summary>True when the forecast says the building is saved.</summary>
        public bool WillBeSaved { get; private set; }

        /// <summary>A practice fire: no damage, not counted, not saved.</summary>
        public bool Drill { get; private set; }

        /// <summary>Why there is no crew, None when a station covers the fire.</summary>
        public NoCover NoCover { get; private set; }

        /// <summary>Current phase.</summary>
        public FirePhase Phase { get; private set; }

        /// <summary>Size of the fire. A small one is put out by the people in the building.</summary>
        public FireLevel Level { get; private set; } = FireLevel.Moderate;

        /// <summary>Buildings of its chain up to this one: 1 = it did not come from another building.</summary>
        public int Chain { get; private set; } = 1;

        /// <summary>The crews that go to the fire. The first one gives the arrival.</summary>
        public IReadOnlyList<Crew> Crews { get; private set; } = Array.Empty<Crew>();

        /// <summary>The building is lost only because all units are busy at other fires.</summary>
        public bool AllBusy { get; private set; }

        /// <summary>True after the check for a jump to a neighbour while the building burns.</summary>
        public bool SpreadChecked { get; set; }

        /// <summary>A fire that needs no crew: it ends after some seconds.</summary>
        public static ActiveFire Small(int lotIndex, float x, float z, int builtMonth, double seconds)
        {
            return new ActiveFire(lotIndex, x, z, builtMonth, -1, 0.0, seconds, 2.0 * seconds, true, NoCover.None, 0.0, FirePhase.Burning)
            {
                Level = FireLevel.Small,
            };
        }

        internal ActiveFire With(FireLevel level, int chain, IReadOnlyList<Crew> crews, bool allBusy, bool spreadChecked = false)
        {
            Level = level;
            Chain = chain;
            Crews = crews;
            AllBusy = allBusy;
            SpreadChecked = spreadChecked;
            return this;
        }

        /// <summary>Makes this fire a practice fire. Returns the fire.</summary>
        internal ActiveFire AsDrill()
        {
            Drill = true;
            return this;
        }

        /// <summary>New fire at a lot, with its forecast. Starts in phase Burning at time 0.</summary>
        public ActiveFire(int lotIndex, float x, float z, int builtMonth, int stationLot, FireForecast forecast)
            : this(lotIndex, x, z, builtMonth, stationLot, forecast.Arrival, forecast.Control, forecast.Limit,
                   forecast.Saved, forecast.NoCover, 0.0, FirePhase.Burning)
        {
        }

        // Used when a saved city is read (FireState).
        internal ActiveFire(int lotIndex, float x, float z, int builtMonth, int stationLot,
                            double arrival, double control, double limit, bool willBeSaved,
                            NoCover noCover, double elapsed, FirePhase phase)
        {
            LotIndex = lotIndex;
            X = x;
            Z = z;
            BuiltMonth = builtMonth;
            StationLot = stationLot;
            Arrival = arrival;
            Control = control;
            Limit = limit;
            WillBeSaved = willBeSaved;
            NoCover = noCover;
            Elapsed = elapsed;
            Phase = phase;
        }

        /// <summary>Add game seconds and return the new phase. Bad seconds (NaN, infinite, negative) count as 0.</summary>
        public FirePhase Advance(double seconds)
        {
            double step = (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0.0) ? 0.0 : seconds;
            Elapsed += step;

            if (Phase == FirePhase.Saved || Phase == FirePhase.Lost) return Phase;

            if (WillBeSaved)
            {
                if (Elapsed >= Arrival + Control) Raise(FirePhase.Saved);
                else if (Elapsed >= Arrival && Level != FireLevel.Small) Raise(FirePhase.CrewArrived);
            }
            else
            {
                if (Elapsed >= Limit) Raise(FirePhase.Lost);
                else if (NoCover == NoCover.None && Elapsed >= Arrival) Raise(FirePhase.CrewArrived);
            }
            return Phase;
        }

        /// <summary>Damage of the building, 0 to 1. A small fire and a drill do none. It stops growing when the crew arrives.</summary>
        public double Damage
        {
            get
            {
                if (Drill || Level == FireLevel.Small) return 0.0;

                // Saved fire: the free burning ends at arrival. Otherwise it burns until the limit.
                double burned = WillBeSaved ? Math.Min(Elapsed, Arrival) : Math.Min(Elapsed, Limit);
                return global::FireDepartment.Core.Damage.Of(burned, Limit);
            }
        }

        /// <summary>Smoke, 0 to 1. Saved: 0. Lost: 1.</summary>
        public double Intensity
        {
            get
            {
                if (Phase == FirePhase.Saved) return 0.0;
                if (Phase == FirePhase.Lost) return 1.0;
                if (Level == FireLevel.Small) return SmallSmoke;

                double growing = Ramp(Elapsed);
                if (!WillBeSaved || Elapsed < Arrival) return growing;

                // Saved fire, crew on site: straight line from the value at arrival to 0.1 at arrival + control.
                double atArrival = Ramp(Arrival);
                double t = Control > 0.0 ? Math.Min(1.0, Math.Max(0.0, (Elapsed - Arrival) / Control)) : 1.0;
                return atArrival + (SmokeEndValue - atArrival) * t;
            }
        }

        private double Ramp(double seconds)
        {
            double share = Limit > 0.0 ? seconds / Limit : 1.0;
            return Math.Min(1.0, Math.Max(0.0, SmokeStart + SmokeRange * share));
        }

        private void Raise(FirePhase next)
        {
            if (next > Phase) Phase = next;
        }
    }
}
