using System;
using System.Collections.Generic;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>The history samples of one old city, with the first and last month built.</summary>
    public sealed class HistoryBuild
    {
        public HistoryBuild(List<CitySample> samples, int firstMonth, int lastMonth)
        {
            Samples = samples;
            FirstMonth = firstMonth;
            LastMonth = lastMonth;
        }

        /// <summary>Samples in increasing month order (IsHistory is true for all).</summary>
        public List<CitySample> Samples { get; }

        /// <summary>First month built. -1 when no month was built.</summary>
        public int FirstMonth { get; }

        /// <summary>Last month built. -1 when no month was built.</summary>
        public int LastMonth { get; }
    }

    /// <summary>
    /// Builds the history samples from the game's statistics history (pure code, no game types).
    /// Entry i (0 to n-1) is month totalMonths - n + i + 1. The current month is not history.
    /// </summary>
    public static class HistoryBuilder
    {
        // Statistics indexes of the game's monthly snapshot.
        public const int StarsIndex = 17;
        public const int EducationIndex = 0;
        public const int HealthIndex = 15;
        public const int QualityOfLifeIndex = 14;
        public const int CleanAirIndex = 24;
        public const int TrafficFlowIndex = 31;
        public const int DebtIndex = 37;
        public const int UnemploymentIndex = 42;
        public const int CarShareIndex = 58;

        /// <summary>Population stand-in by stars 0 to 5.</summary>
        private static readonly int[] StandInPopulation = { 0, 2000, 10000, 50000, 100000, 200000 };

        /// <summary>
        /// Builds the history.
        /// </summary>
        /// <param name="get">Reads statistics variable 'variable' at entry 'i'. Exceptions propagate.</param>
        /// <param name="totalMonths">The current game month. Only months before it are built.</param>
        /// <param name="totalRecordedMonths">n, the number of entries.</param>
        /// <param name="withHelp">True when the city is cheated now.</param>
        /// <param name="middleUpperIndexes">Statistics indexes summed for middleUpperShare. Null or empty omits that metric.</param>
        public static HistoryBuild Build(Func<int, int, float> get, int totalMonths, int totalRecordedMonths, bool withHelp, int[] middleUpperIndexes)
        {
            if (get == null) throw new ArgumentNullException("get");

            var samples = new List<CitySample>();
            int n = totalRecordedMonths;
            if (n <= 0) return new HistoryBuild(samples, -1, -1);

            // Debt is left out in every month when the game recorded no debt share (all entries 0).
            bool debtRecorded = false;
            for (int i = 0; i < n && !debtRecorded; i++)
            {
                if (get(DebtIndex, i) != 0) debtRecorded = true;
            }

            for (int i = 0; i < n; i++)
            {
                int month = totalMonths - n + i + 1;

                // Only months before the current month that exist in the game.
                if (month < 0 || month >= totalMonths) continue;

                // The game writes a star one month late: the star of month i is at entry i + 1.
                int stars = ToStars(get(StarsIndex, i + 1));
                int population = StandInPopulation[stars];

                var values = new Dictionary<string, double>();
                values[Metric.Stars] = stars;
                if (stars >= 1) values[Metric.Population] = population;

                AddFinite(values, Metric.Health, get(HealthIndex, i));
                AddFinite(values, Metric.Education, get(EducationIndex, i));
                AddPositive(values, Metric.Unemployment, get(UnemploymentIndex, i));
                AddFinite(values, Metric.QualityOfLife, get(QualityOfLifeIndex, i));
                AddFinite(values, Metric.CleanAir, get(CleanAirIndex, i));
                AddPositive(values, Metric.CarShare, get(CarShareIndex, i));
                AddFinite(values, Metric.TrafficFlow, get(TrafficFlowIndex, i));

                if (middleUpperIndexes != null && middleUpperIndexes.Length > 0)
                {
                    double sum = 0;
                    foreach (int k in middleUpperIndexes) sum += get(k, i);
                    AddFinite(values, Metric.MiddleUpperShare, sum);
                }

                // Raw value: the debt share is in percent, not money. No rounding.
                if (debtRecorded) AddFinite(values, Metric.Debt, get(DebtIndex, i));

                samples.Add(new CitySample(month, population, values, withHelp, true));
            }

            if (samples.Count == 0) return new HistoryBuild(samples, -1, -1);
            return new HistoryBuild(samples, samples[0].TotalMonths, samples[samples.Count - 1].TotalMonths);
        }

        /// <summary>
        /// Stars from the statistics value, which the game stores as stars x 20.
        /// A small tolerance keeps float error from losing a star (59.999 is 3 stars).
        /// NaN or 0 or less is 0; 100 or more is 5.
        /// </summary>
        private static int ToStars(float raw)
        {
            if (float.IsNaN(raw) || raw <= 0) return 0;
            if (raw >= 100) return 5;
            int stars = (int)Math.Floor(raw / 20.0 + 0.001);
            if (stars > 5) return 5;
            return stars;
        }

        private static void AddFinite(Dictionary<string, double> values, string metric, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return;
            values[metric] = value;
        }

        /// <summary>Adds a finite value that is above 0 (unemployment and car share).</summary>
        private static void AddPositive(Dictionary<string, double> values, string metric, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0) return;
            values[metric] = value;
        }
    }
}
