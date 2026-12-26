using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.City
{
    /// <summary>
    /// 2.1.0: the series of the 12-month charts. Pure logic. A series has 13 points: 12 months back and now. A month without a sample is null.
    /// </summary>
    public static class CityCharts
    {
        /// <summary>12 months back and now.</summary>
        public const int Points = 13;

        /// <summary>
        /// The 13 points of one value. The last point is the newest sample. A sample without a month takes the month of the next sample
        /// minus one; without a month at the end, <paramref name="lastMonth"/>; without that too, its index.
        /// </summary>
        public static double?[] Series(IReadOnlyList<CitySample> samples, int? lastMonth, Func<CitySample, double> value)
        {
            var result = new double?[Points];
            if (samples == null || samples.Count == 0)
            {
                return result;
            }

            int n = samples.Count;
            var months = new int[n];
            months[n - 1] = samples[n - 1].Month ?? lastMonth ?? (n - 1);
            for (int i = n - 2; i >= 0; i--)
            {
                months[i] = samples[i].Month ?? months[i + 1] - 1;
            }

            int newest = months[n - 1];
            for (int i = 0; i < n; i++)
            {
                int position = (Points - 1) - (newest - months[i]);
                if (position < 0 || position >= Points)
                {
                    continue;   // Older than 12 months
                }
                result[position] = value(samples[i]);
            }
            return result;
        }

        /// <summary>The lowest and the highest real value, for the labels of the scale. Null without any value.</summary>
        public static (double Min, double Max)? Extremes(params double?[][] series)
        {
            List<double> values = (series ?? Array.Empty<double?[]>()).Where(line => line != null).SelectMany(line => line)
                .Where(v => v.HasValue && !double.IsNaN(v.Value) && !double.IsInfinity(v.Value)).Select(v => v.Value).ToList();
            return values.Count == 0 ? null : (values.Min(), values.Max());
        }

        /// <summary>
        /// The scale of some series: the lowest and the highest value, with an 8 % margin on each side. When all values are equal, the
        /// scale opens by 1 on each side. Without any value: 0 to 1.
        /// </summary>
        public static (double Min, double Max) Range(params double?[][] series)
        {
            double min = double.MaxValue;
            double max = double.MinValue;
            bool any = false;
            foreach (double?[] line in series ?? Array.Empty<double?[]>())
            {
                foreach (double? v in line ?? Array.Empty<double?>())
                {
                    if (!v.HasValue || double.IsNaN(v.Value) || double.IsInfinity(v.Value))
                    {
                        continue;
                    }
                    any = true;
                    min = Math.Min(min, v.Value);
                    max = Math.Max(max, v.Value);
                }
            }

            if (!any)
            {
                return (0.0, 1.0);
            }
            if (min == max)
            {
                min -= 1.0;
                max += 1.0;
            }
            double margin = (max - min) * 0.08;
            return (min - margin, max + margin);
        }
    }
}
