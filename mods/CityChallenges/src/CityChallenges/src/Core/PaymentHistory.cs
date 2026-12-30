using System;
using System.Collections.Generic;

namespace CityChallenges.Core
{
    /// <summary>What was paid in one month: the path with its interest, and the monuments. Money, after the 3 % limit.</summary>
    public sealed class PaymentRecord
    {
        public int Month { get; set; }
        public double Path { get; set; }
        public double Monuments { get; set; }
    }

    /// <summary>One path choice of the city, and the month it was made (1.7).</summary>
    public sealed class PathChoice
    {
        public string Path { get; set; }
        public int Month { get; set; }
    }

    public static class PaymentHistory
    {
        /// <summary>The number of months kept. The oldest goes out first.</summary>
        public const int Months = 36;

        /// <summary>
        /// 1.7: a month that was run and pays nothing (option off, or no path and no monument). A month with a row keeps it:
        /// a month that was already paid keeps its money. A month below 0 is not known and gets no row.
        /// </summary>
        public static void RecordNothing(RewardsState state, int month)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (month < 0) return;
            if (state.Payments.Exists(p => p.Month == month)) return;
            Record(state, month, 0, 0);
        }

        /// <summary>Writes the row of one month that was run. A row of the same month is replaced: a month is paid once.</summary>
        public static void Record(RewardsState state, int month, double path, double monuments)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (month < 0) return;
            state.Payments.RemoveAll(p => p.Month == month);
            state.Payments.Add(new PaymentRecord { Month = month, Path = path, Monuments = monuments });
            state.Payments.Sort((a, b) => a.Month.CompareTo(b.Month));
            while (state.Payments.Count > Months) state.Payments.RemoveAt(0);
        }
    }
}
