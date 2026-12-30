using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>
    /// In the first months after a load the game has not yet worked out some values: the unemployment read 0 in the first
    /// month and 15.3 in the next one. Such a reading is "not ready": the month does not count for that metric, so it wins
    /// nothing, adds nothing and breaks nothing. After those months a 0 is a real 0. Pure code: no game types.
    /// </summary>
    public static class LoadSettling
    {
        /// <summary>The counted months after a load in which a doubtful value is left out. One was seen; the second is spare.</summary>
        public const int Months = 2;

        /// <param name="firstMonth">The first month counted since the load. Under 0: none yet.</param>
        public static bool Settling(int firstMonth, int month)
        {
            return firstMonth < 0 || month < firstMonth + Months;
        }

        /// <summary>
        /// True when this reading, in a settling month of a city with residents, may only mean "not worked out yet".
        /// A broken reading is not "not ready": it keeps its own rule.
        /// </summary>
        public static bool NotReady(string metric, Reading reading, int population)
        {
            if (population <= 0 || reading.State == ReadingState.Broken) return false;
            if (reading.State == ReadingState.NothingYet) return true;

            double value = reading.Value;
            switch (metric)
            {
                case Metric.Unemployment:
                case Metric.Health:
                case Metric.Education:
                case Metric.QualityOfLife:
                case Metric.CleanAir:
                case Metric.TrafficFlow:
                case Metric.CarShare:
                case Metric.GdpPerCapita:
                case Metric.MiddleUpperShare:
                case Metric.Utilities:
                case Metric.BestParkScore:
                case Metric.AbandonedShare:
                    return value <= 0;
                case Metric.CashFlow:
                    // A city with residents does not end a month on exactly 0.
                    return value == 0;
                case Metric.GdpRank:
                case Metric.HdiRank:
                    // The ranking starts as a list of zeros: rank 1, the best one.
                    return value <= 1;
                default:
                    return false;
            }
        }
    }
}
