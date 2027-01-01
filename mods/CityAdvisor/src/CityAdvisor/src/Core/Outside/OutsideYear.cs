using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Yearly;

namespace CityAdvisor.src.Core.Outside
{
    /// <summary>One figure of a year of another mod: an id, a name, a value, its unit, and whether a higher value is good.</summary>
    public sealed record OutsideYearRow(string Id, string Name, double Value, string Unit, bool Good);

    /// <summary>
    /// 2.7.0: reads the year figures that other mods publish under key "citystate.year.v1" of the application domain: mod ID to a function
    /// that takes the first and the last game month of a year and returns one dictionary for each figure. Only .NET types. Never throws.
    /// A figure with an unknown unit, or with a value of 0 or none, is dropped: the paper does not print "0 medals". At most four
    /// figures for each mod. No game types.
    /// </summary>
    public static class OutsideYear
    {
        public const string Slot = "citystate.year.v1";

        /// <summary>The most figures one mod may give for a year.</summary>
        public const int MaxPerMod = 4;

        /// <summary>The units this version knows. A figure with another unit is dropped.</summary>
        public static readonly IReadOnlyCollection<string> Units = new[] { "count", "money" };

        public static IReadOnlyList<OutsideYearRow> Read(int from, int to, Func<string, object> slot = null, Action<string> log = null)
        {
            var result = new List<OutsideYearRow>();
            try
            {
                object data = slot != null ? slot(Slot) : AppDomain.CurrentDomain.GetData(Slot);
                if (!(data is IDictionary<string, Func<int, int, IList<IDictionary<string, object>>>> mods))
                {
                    return result;
                }
                foreach (KeyValuePair<string, Func<int, int, IList<IDictionary<string, object>>>> mod in mods.ToList())
                {
                    try
                    {
                        IList<IDictionary<string, object>> list = mod.Value(from, to) ?? new List<IDictionary<string, object>>();
                        result.AddRange(list.Select(RowOf).Where(r => r != null).Take(MaxPerMod));
                    }
                    catch (Exception e)
                    {
                        log?.Invoke("Outside year " + mod.Key + ": " + e.GetType().Name + ": " + e.Message);
                    }
                }
            }
            catch (Exception e)
            {
                log?.Invoke("Outside year: " + e.GetType().Name + ": " + e.Message);
            }
            return result;
        }

        private static OutsideYearRow RowOf(IDictionary<string, object> d)
        {
            if (d == null)
            {
                return null;
            }
            string id = OutsideValues.Text(d, "id", 80);
            string name = OutsideEvents.Clean(OutsideValues.Get(d, "name") as string);
            string unit = OutsideValues.Text(d, "unit", 20);
            double? value = OutsideValues.Number(d, "value");
            if (id == null || name == null || unit == null || !Units.Contains(unit) || value is not double v || v == 0.0)
            {
                return null;
            }
            // rev 1: City Challenges sends the text "up" (a bool also counts). Anything else is not good.
            object goodValue = OutsideValues.Get(d, "good");
            bool good = goodValue is bool b ? b : goodValue is string text && text == "up";
            return new OutsideYearRow(id, name, v, unit, good);
        }
    }
}
