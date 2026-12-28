using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>
    /// Protected landmarks. Another mod (City Challenges) offers, under the key <see cref="Key"/> of the application domain,
    /// a dictionary: mod id to a function that says whether the lot with an index is protected. A protected lot is never
    /// lost: a fire there ends as damaged. Without the key nothing changes.
    /// </summary>
    public static class KeptLots
    {
        /// <summary>The key of the application domain. Its value must be IDictionary&lt;string, Func&lt;int, bool&gt;&gt;.</summary>
        public const string Key = "citystate.keep.v1";

        /// <summary>
        /// True when any offered function says that the lot is protected. No key, a key of another type, and a function that
        /// throws count as false. <paramref name="read"/> gives the value of a key; <paramref name="report"/> gets one line
        /// for each problem.
        /// </summary>
        public static bool IsKept(int lot, Func<string, object> read, Action<string> report)
        {
            if (lot < 0) return false;

            object value;
            try
            {
                value = read(Key);
            }
            catch (Exception ex)
            {
                Note(report, "the key could not be read: " + ex.GetType().Name);
                return false;
            }

            if (value == null) return false;
            if (!(value is IDictionary<string, Func<int, bool>> offers))
            {
                Note(report, "the key has another type: " + value.GetType().FullName);
                return false;
            }

            List<Func<int, bool>> functions;
            try
            {
                functions = new List<Func<int, bool>>(offers.Values);
            }
            catch (Exception ex)
            {
                Note(report, "the offers could not be listed: " + ex.GetType().Name);
                return false;
            }

            bool kept = false;
            foreach (Func<int, bool> isKept in functions)
            {
                if (isKept == null) continue;
                try
                {
                    if (isKept(lot)) kept = true;
                }
                catch (Exception)
                {
                    Note(report, "an offer failed; it counts as not protected");
                }
            }
            return kept;
        }

        /// <summary>True when the key holds a dictionary with at least one offer. Used to show the option of landmarks only then.</summary>
        public static bool HasOffers(Func<string, object> read)
        {
            try
            {
                return read(Key) is IDictionary<string, Func<int, bool>> offers && offers.Count > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The outcome of a fire on a lot: a protected lot that would be lost is damaged.</summary>
        public static FireOutcome Outcome(bool kept, FireOutcome outcome) =>
            kept && outcome == FireOutcome.Lost ? FireOutcome.Damaged : outcome;

        /// <summary>The damage of a protected lot: at most <see cref="Damage.Moderate"/>, so it looks damaged and not ruined.</summary>
        public static double Cap(bool kept, double damage) => kept ? Math.Min(damage, Damage.Moderate) : damage;

        private static void Note(Action<string> report, string text)
        {
            if (report != null) report(text);
        }
    }
}
