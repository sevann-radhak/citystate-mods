using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// Checks of the saved history (history.json, R-07). A file can be damaged or edited by hand: a value that is not a finite
    /// number, a negative count, a list far larger than any city, or a lot that is not the same lot are dropped, never
    /// trusted. Pure logic: the game layer calls it while it reads the file.
    /// </summary>
    public static class HistoryValidation
    {
        /// <summary>A list longer than this is damaged: no city has so many lots.</summary>
        public const int MaxListLength = 10000;

        /// <summary>Largest number a saved sample may hold (users, places, residents, money): a bound against absurd values.</summary>
        public const double MaxValue = 1e12;

        public static bool IsValidList(int count)
        {
            return count >= 0 && count <= MaxListLength;
        }

        public static bool IsValidLot(int lot)
        {
            return lot >= 0 && lot <= MaxListLength * 100;
        }

        public static bool IsValidCategory(int category)
        {
            return Enum.IsDefined(typeof(Category), category);
        }

        public static bool IsValidUsage(float users, float capacity)
        {
            return IsCount(users) && IsCount(capacity);
        }

        /// <summary>A city sample: residents and the taxes and costs are never negative; the cash flow and the balance may be.</summary>
        public static bool IsValidCity(int population, double tax, double costs, double flow, double balance)
        {
            return population >= 0 && IsCount(tax) && IsCount(costs) && IsFinite(flow) && IsFinite(balance);
        }

        /// <summary>The whole-unit position used for the identity of a lot (index plus position).</summary>
        public static int Round(float coordinate)
        {
            return float.IsNaN(coordinate) || float.IsInfinity(coordinate) ? 0 : (int)Math.Round(coordinate);
        }

        /// <summary>
        /// The samples of one list when every one is valid and there are at most <paramref name="max"/> of them; else null (the
        /// whole list is dropped: half a list would make a wrong trend).
        /// </summary>
        public static List<UsageSample> CleanSamples(IEnumerable<UsageSample> samples, int max)
        {
            if (samples == null)
            {
                return null;
            }

            List<UsageSample> clean = new();
            foreach (UsageSample s in samples)
            {
                if (!IsValidUsage(s.Users, s.Capacity) || clean.Count >= max)
                {
                    return null;
                }
                clean.Add(s);
            }
            return clean.Count > 0 ? clean : null;
        }

        /// <summary>
        /// 1.6.0 §3.3: one saved follow-up. Its kind and state must be known, its key must be a short text, its month must not be
        /// negative, and its values must be finite (the balance may be negative).
        /// </summary>
        public static bool IsValidFollowUp(int kind, string key, int startMonth, double before, double beforeAux, double after, int state, int readMonth)
        {
            return Enum.IsDefined(typeof(CityAdvisor.src.Core.Results.FollowUpKind), kind)
                && Enum.IsDefined(typeof(CityAdvisor.src.Core.Results.FollowUpState), state)
                && !string.IsNullOrEmpty(key) && key.Length <= 200
                && startMonth >= 0 && readMonth >= 0
                && IsFinite(before) && IsFinite(beforeAux) && IsFinite(after);
        }

        private static bool IsCount(double value)
        {
            return IsFinite(value) && value >= 0.0 && value <= MaxValue;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && Math.Abs(value) <= MaxValue;
        }
    }
}
