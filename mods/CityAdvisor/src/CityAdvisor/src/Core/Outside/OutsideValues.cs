using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Outside
{
    /// <summary>
    /// 2.7.0: the value readers shared by the outside readers (transit lines, status rows, year figures). Moved out of
    /// <c>OutsideTransit</c> without a change of rules. Only .NET types. Never throws.
    /// </summary>
    public static class OutsideValues
    {
        /// <summary>The longest name a line, a stop or a row keeps.</summary>
        public const int MaxName = 40;

        public static object Get(IDictionary<string, object> d, string key) => d != null && d.TryGetValue(key, out object value) ? value : null;

        /// <summary>A finite number of any numeric .NET type. Null for anything else, NaN and infinity.</summary>
        public static double? Number(IDictionary<string, object> d, string key)
        {
            double value;
            switch (Get(d, key))
            {
                case int i: value = i; break;
                case long l: value = l; break;
                case float f: value = f; break;
                case double db: value = db; break;
                default: return null;
            }
            return double.IsNaN(value) || double.IsInfinity(value) ? (double?)null : value;
        }

        public static double? Positive(IDictionary<string, object> d, string key) => Number(d, key) is double value && value >= 0.0 ? value : (double?)null;

        public static int? Whole(IDictionary<string, object> d, string key) =>
            Number(d, key) is double value && value == Math.Floor(value) && value >= int.MinValue && value <= int.MaxValue ? (int)value : (int?)null;

        public static int? Count(IDictionary<string, object> d, string key) =>
            Positive(d, key) is double value && value <= int.MaxValue ? (int)Math.Round(value) : (int?)null;

        /// <summary>One line from a key, without tags or controls, at most <paramref name="max"/> letters. Null when nothing is left.</summary>
        public static string Text(IDictionary<string, object> d, string key, int max)
        {
            if (!(Get(d, key) is string text))
            {
                return null;
            }
            string line = new string(text.Where(c => c != '<' && c != '>' && c != '\\').Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            return line.Length == 0 ? null : line.Length > max ? line.Substring(0, max - 1) + "…" : line;
        }

        /// <summary>One line without tags, at most <see cref="MaxName"/> letters. Null when nothing is left.</summary>
        public static string NameOf(IDictionary<string, object> d) => Text(d, "name", MaxName);
    }
}
