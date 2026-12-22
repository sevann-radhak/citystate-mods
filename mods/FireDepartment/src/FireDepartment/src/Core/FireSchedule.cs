namespace FireDepartment.Core
{
    /// <summary>Why no fire can start now (None = a fire can start, SmallCity = below FireRules.MinBuildings).</summary>
    public enum NoFires { None, Off, SmallCity, Grace }

    /// <summary>When the next fire starts: grace period, first fire, daily draw.</summary>
    public sealed class FireSchedule
    {
        /// <summary>Months after the first start of the mod before the first fire.</summary>
        public const int GraceMonths = 6;

        /// <summary>Months after the first station opens before the first fire (if earlier).</summary>
        public const int GraceAfterStationMonths = 1;

        /// <summary>Days per month for the daily draw.</summary>
        public const int DaysPerMonth = 30;

        // Start month value meaning "the mod has not started in this city yet".
        private const int NotBegun = -1;

        // Limit factor: 0.85 + 0.30 x random value (0.85 to 1.15).
        private const double LimitFactorMin = 0.85;
        private const double LimitFactorRange = 0.30;

        /// <summary>Month of the first start, -1 when not begun.</summary>
        public int StartMonth { get; private set; } = NotBegun;

        /// <summary>First month in which fires may start.</summary>
        public int GraceEndMonth { get; private set; }

        /// <summary>True after the first fire of the city.</summary>
        public bool FirstFireDone { get; private set; }

        /// <summary>True after a station opened in the city.</summary>
        public bool StationSeen { get; private set; }

        /// <summary>Start the grace period. Only the first call has an effect.</summary>
        public void Begin(int month)
        {
            if (StartMonth != NotBegun) return;
            StartMonth = month;
            GraceEndMonth = month + GraceMonths;
        }

        /// <summary>A station opened: the grace period may end sooner. Only the first call has an effect.</summary>
        public void StationOpened(int month)
        {
            if (StationSeen) return;
            Begin(month); // no effect when the grace period runs already
            StationSeen = true;
            GraceEndMonth = System.Math.Min(GraceEndMonth, month + GraceAfterStationMonths);
        }

        /// <summary>The reason that keeps the city without new fires in this month.</summary>
        public NoFires Blocker(int month, FireFrequency f, int buildings)
        {
            if (f == FireFrequency.Off) return NoFires.Off;
            if (buildings < FireRules.MinBuildings) return NoFires.SmallCity;
            return StartMonth == NotBegun || month < GraceEndMonth ? NoFires.Grace : NoFires.None;
        }

        /// <summary>Called one time per day: true when a new fire starts today.</summary>
        public bool ShouldStart(int month, FireFrequency f, int buildings, int activeFires, IDice dice)
        {
            if (Blocker(month, f, buildings) != NoFires.None) return false;
            if (activeFires >= FireRules.MaxActive(buildings)) return false;

            if (!FirstFireDone)
            {
                FirstFireDone = true;
                return true;
            }

            double chancePerDay = FireRules.ExpectedPerMonth(f, buildings) / DaysPerMonth;
            return dice.Next() < chancePerDay;
        }

        /// <summary>Limit factor of a fire: 0.85 + 0.30 x random value.</summary>
        public static double LimitFactor(IDice dice)
        {
            return LimitFactorMin + LimitFactorRange * dice.Next();
        }

        // Used when a saved city is read (FireState).
        internal void Load(int startMonth, int graceEndMonth, bool firstFireDone, bool stationSeen)
        {
            StartMonth = startMonth;
            GraceEndMonth = graceEndMonth;
            FirstFireDone = firstFireDone;
            StationSeen = stationSeen;
        }
    }
}
