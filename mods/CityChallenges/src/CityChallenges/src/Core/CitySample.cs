using System;
using System.Collections.Generic;

namespace CityChallenges.Core
{
    /// <summary>
    /// The city as the rules see it in one month. The game fills it (CityReader).
    /// Core never touches the game.
    /// </summary>
    public sealed class CitySample
    {
        /// <param name="totalMonths">Game month counter. City year = totalMonths / 12.</param>
        /// <param name="population">Residents in this month. Used for the population rule.</param>
        /// <param name="values">Metric values by name (see <see cref="Metric"/>). A missing name means "no value".</param>
        /// <param name="withHelp">True when the city is marked as cheated. New medals get the mark "with help".</param>
        /// <param name="isHistory">True for a month read from the saved history of an old city.</param>
        public CitySample(int totalMonths, int population, IReadOnlyDictionary<string, double> values, bool withHelp = false, bool isHistory = false,
            ICollection<string> notReady = null)
        {
            NotReady = notReady;
            if (totalMonths < 0) throw new ArgumentOutOfRangeException("totalMonths");
            if (population < 0) throw new ArgumentOutOfRangeException("population");
            if (values == null) throw new ArgumentNullException("values");

            TotalMonths = totalMonths;
            Population = population;
            Values = values;
            WithHelp = withHelp;
            IsHistory = isHistory;
        }

        public int TotalMonths { get; private set; }
        public int Population { get; private set; }
        public IReadOnlyDictionary<string, double> Values { get; private set; }
        public bool WithHelp { get; private set; }
        public bool IsHistory { get; private set; }

        private ICollection<string> NotReady { get; set; }

        /// <summary>
        /// True when the game has not worked out this metric yet (just after a load). The month does not count for it:
        /// no medal, no progress, no broken series, and nothing is hidden.
        /// </summary>
        public bool IsNotReady(string metric)
        {
            return NotReady != null && NotReady.Contains(metric);
        }

        public int Year
        {
            get { return TotalMonths / 12; }
        }
    }
}
