using System;
using System.Collections.Generic;
using CityChallenges.Core;

namespace CityChallenges.Game
{
    /// <summary>
    /// Reads the ferry lines of City Transit from its slot on the AppDomain ("citystate.transit.v1"). The slot is a dictionary
    /// of providers, one per mod: each returns the lines of its mode, or null when it has no count yet. The counting is in
    /// <see cref="TransitRules"/>. Never throws: an error is logged once and the month has no ferry values.
    /// </summary>
    internal static class TransitReader
    {
        internal const string Key = "citystate.transit.v1";

        private static bool errorLogged;

        /// <summary>True when the slot exists with at least one mod. Without it the ferry chapter is not shown.</summary>
        internal static bool Present()
        {
            try
            {
                IDictionary<string, Func<IList<IDictionary<string, object>>>> providers = Providers();
                return providers != null && providers.Count > 0;
            }
            catch (Exception error)
            {
                LogOnce(error);
                return false;
            }
        }

        /// <summary>
        /// Adds the two ferry metrics to the month's values, when the slot exists and every ferry line has its count.
        /// Otherwise it adds nothing: the month does not count for the ferry medals.
        /// </summary>
        internal static void AddValues(IDictionary<string, double> values)
        {
            if (values == null) return;
            try
            {
                IDictionary<string, Func<IList<IDictionary<string, object>>>> providers = Providers();
                if (providers == null || providers.Count == 0) return;

                var lines = new List<IDictionary<string, object>>();
                foreach (Func<IList<IDictionary<string, object>>> provider in providers.Values)
                {
                    IList<IDictionary<string, object>> part = provider == null ? null : provider();
                    if (part == null) return;
                    lines.AddRange(part);
                }

                double riders;
                double ferryLines;
                if (!TransitRules.TryCount(lines, out riders, out ferryLines)) return;

                values[Metric.FerryRiders] = riders;
                values[Metric.FerryLines] = ferryLines;
            }
            catch (Exception error)
            {
                LogOnce(error);
            }
        }

        private static IDictionary<string, Func<IList<IDictionary<string, object>>>> Providers()
        {
            return AppDomain.CurrentDomain.GetData(Key) as IDictionary<string, Func<IList<IDictionary<string, object>>>>;
        }

        private static void LogOnce(Exception error)
        {
            if (errorLogged) return;
            errorLogged = true;
            ModLog.Warning("City Challenges: the ferry lines could not be read (" + error.GetType().Name + "). The ferry medals are not counted.");
        }
    }
}
