using System;
using System.Collections.Generic;

namespace CityChallenges.Core
{
    /// <summary>
    /// The ferry lines of City Transit (slot "citystate.transit.v1"), as the ferry medals count them. Pure code: no game types.
    /// A line counts for the ferry medals when its "mode" is "ferry". Its "riders" is the number of users of the last monthly count.
    /// </summary>
    public static class TransitRules
    {
        /// <summary>The chapter of the ferry medals. It is shown only when the transit slot exists with at least one mod.</summary>
        public const string Chapter = "on-the-water";

        /// <summary>The "mode" of a ferry line.</summary>
        public const string FerryMode = "ferry";

        /// <summary>
        /// Counts the ferry lines. riders: the sum of the riders of all ferry lines. ferryLines: the ferry lines with riders above 0.
        /// Returns false when there is no count to use: the lines are missing, or one ferry line has no number of riders
        /// (no count yet after a load). Then nothing is counted this month. Lines of other modes are not read.
        /// </summary>
        public static bool TryCount(IEnumerable<IDictionary<string, object>> lines, out double riders, out double ferryLines)
        {
            riders = 0;
            ferryLines = 0;
            if (lines == null) return false;

            foreach (IDictionary<string, object> line in lines)
            {
                if (line == null) continue;

                object mode;
                if (!line.TryGetValue("mode", out mode) || !(mode is string) || (string)mode != FerryMode) continue;

                object value;
                double count;
                if (!line.TryGetValue("riders", out value) || !TryNumber(value, out count)) return false;

                riders += Math.Max(0, count);
                if (count > 0) ferryLines++;
            }
            return true;
        }

        /// <summary>A finite number from a JSON or boxed value. False for text, a missing value, NaN and infinity.</summary>
        private static bool TryNumber(object value, out double number)
        {
            number = 0;
            if (value is double) number = (double)value;
            else if (value is int) number = (int)value;
            else if (value is long) number = (long)value;
            else if (value is float) number = (float)value;
            else return false;
            return !double.IsNaN(number) && !double.IsInfinity(number);
        }
    }
}
