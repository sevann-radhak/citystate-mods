namespace FireDepartment.Core
{
    /// <summary>The result of a fire as the fire report names it.</summary>
    public enum ReportResult { Saved, Damaged, Lost }

    /// <summary>What the fire report card says after a real fire.</summary>
    public static class ReportCard
    {
        /// <summary>Real seconds that the card shows.</summary>
        public const double Seconds = 15.0;

        /// <summary>A saved building with damage from <see cref="Damage.Light"/> on is damaged, as the fire message says.</summary>
        public static ReportResult Result(FireOutcome outcome, double damage)
        {
            switch (outcome)
            {
                case FireOutcome.Lost: return ReportResult.Lost;
                case FireOutcome.Damaged: return ReportResult.Damaged;
                default: return damage < global::FireDepartment.Core.Damage.Light ? ReportResult.Saved : ReportResult.Damaged;
            }
        }

        /// <summary>No card with no messages; only a loss or damage with "Only losses".</summary>
        public static bool Shows(bool noMessages, bool lossesOnly, ReportResult result) =>
            !noMessages && !(lossesOnly && result == ReportResult.Saved);

        /// <summary>
        /// The reason of the fire, for its advice: no crew, or for a loss or damage the reason of <see cref="Explain"/> with the
        /// real times of the fire. All trucks busy: the advice of a slow station (more staff, or one more station).
        /// Null: no advice, the building was saved.
        /// </summary>
        public static Explanation? Reason(ReportResult result, NoCover noCover, bool allBusy, double arrival, double control, double limit,
            double stationQuality)
        {
            if (noCover == NoCover.None)
            {
                if (result == ReportResult.Saved) return null;
                if (allBusy) return new Explanation(Safety.Lost, ExplainReason.SlowStation, limit - arrival - control, 0);
            }
            // Score 0: the fire did harm, so the reason is never "green".
            var forecast = new FireForecast(arrival, control, limit, limit - arrival - control, false, 0.0, noCover);
            return Explain.Of(forecast, stationQuality, 0);
        }

        /// <summary>True when the crew got to the building while the fire was still on. False: it was too late.</summary>
        public static bool Arrived(double elapsed, double arrival) => elapsed >= arrival;
    }
}
