using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>Points lost by the city for a loss of value, and how they fade over time.</summary>
    public static class ValueLoss
    {
        /// <summary>Points for a building lost on its lot.</summary>
        public const double AtLot = 10;

        /// <summary>Points for a building lost near the lot.</summary>
        public const double Near = 4;

        /// <summary>Distance in metres that counts as near.</summary>
        public const double NearMetres = 40;

        /// <summary>Points for a loss with no crew cover.</summary>
        public const double NoCover = 3;

        /// <summary>Most points for a damaged building on its lot, multiplied by its damage now.</summary>
        public const double Damaged = 6;

        /// <summary>Most points that one month can show.</summary>
        public const double Most = 12;

        /// <summary>Months until the points are gone.</summary>
        public const int Months = 12;

        /// <summary>Points left after some months: a straight line from full to 0 at 12 months.</summary>
        public static double Fade(double points, int monthsSince)
        {
            if (monthsSince < 0 || monthsSince >= Months) return 0.0;
            return points * (Months - monthsSince) / (double)Months;
        }

        /// <summary>Sum of the positive finite parts, at most Most.</summary>
        public static double Sum(IEnumerable<double> parts)
        {
            double total = 0.0;
            if (parts == null) return 0.0;

            foreach (double part in parts)
            {
                if (double.IsNaN(part) || double.IsInfinity(part) || part <= 0.0) continue;
                total += part;
            }
            return Math.Min(total, Most);
        }
    }
}
