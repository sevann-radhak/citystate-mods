using System;
using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>
    /// One month as the game read it. <see cref="Sample"/> is the full sample: the engine gets it, with the fail values.
    /// <see cref="NothingYet"/> names the metrics whose value does not exist yet. The window and the follow panel show
    /// <see cref="ForDisplay"/>, a copy without those metrics, so they print "-" instead of the fail value.
    /// Pure code: no game types.
    /// </summary>
    public sealed class MonthReading
    {
        public MonthReading(CitySample sample, IEnumerable<string> nothingYet)
        {
            Sample = sample ?? throw new ArgumentNullException("sample");
            NothingYet = new HashSet<string>(nothingYet ?? Enumerable.Empty<string>());
        }

        /// <summary>The full sample. Given to the engine only.</summary>
        public CitySample Sample { get; private set; }

        /// <summary>The metrics that do not exist yet. Their values in <see cref="Sample"/> are fail values.</summary>
        public HashSet<string> NothingYet { get; private set; }

        /// <summary>A copy of the sample for the display: the metrics that do not exist yet are left out.</summary>
        public CitySample ForDisplay()
        {
            return DisplaySample.Without(Sample, NothingYet);
        }
    }

    /// <summary>Samples for the display only. Never given to the engine.</summary>
    public static class DisplaySample
    {
        /// <summary>A copy of the sample with the given metrics left out. Month, population and the help mark are kept.</summary>
        public static CitySample Without(CitySample sample, IEnumerable<string> metrics)
        {
            if (sample == null) throw new ArgumentNullException("sample");
            var left = new HashSet<string>(metrics ?? Enumerable.Empty<string>());

            var values = new Dictionary<string, double>();
            foreach (KeyValuePair<string, double> pair in sample.Values)
            {
                if (!left.Contains(pair.Key)) values[pair.Key] = pair.Value;
            }
            return new CitySample(sample.TotalMonths, sample.Population, values, sample.WithHelp, sample.IsHistory);
        }

        /// <summary>A sample with no values, for the game's month while the city has no sample yet (still warming up).</summary>
        public static CitySample Placeholder(int totalMonths)
        {
            return new CitySample(totalMonths, 0, new Dictionary<string, double>());
        }
    }
}
