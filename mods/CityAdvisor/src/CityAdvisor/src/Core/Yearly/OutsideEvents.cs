using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Yearly
{
    /// <summary>
    /// The events that other mods tell the paper (a medal, a fire). They publish a function under their mod ID in the data of the
    /// application domain, key "citystate.events.v1": from month, to month, and it returns one dictionary for each event with
    /// "month" (int, World.totalMonths), "text" (string, in the language of the player) and "weight" (int, 1 to 3). Only .NET types.
    /// Read one time for each edition. Never throws.
    /// </summary>
    public static class OutsideEvents
    {
        public const string Slot = "citystate.events.v1";
        public const int MaxPerMod = 12;
        public const int MaxText = 120;

        public static List<CityEvent> Read(int from, int to, Func<string, object> slot = null, Action<string> log = null)
        {
            var result = new List<CityEvent>();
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
                        IList<IDictionary<string, object>> list = mod.Value(from, to);
                        result.AddRange((list ?? new List<IDictionary<string, object>>()).Select(d => EventOf(d, from, to)).Where(e => e != null)
                            .OrderByDescending(e => e.Value).Take(MaxPerMod));
                    }
                    catch (Exception e)
                    {
                        log?.Invoke("City events " + mod.Key + ": " + e.GetType().Name + ": " + e.Message);
                    }
                }
            }
            catch (Exception e)
            {
                log?.Invoke("City events: " + e.GetType().Name + ": " + e.Message);
            }
            return result;
        }

        private static CityEvent EventOf(IDictionary<string, object> d, int from, int to)
        {
            if (d == null || !d.TryGetValue("month", out object m) || !(m is int month) || month < from || month > to
                || !d.TryGetValue("text", out object t) || !(Clean(t as string) is string text))
            {
                return null;
            }
            int weight = d.TryGetValue("weight", out object w) && w is int given ? Math.Max(1, Math.Min(3, given)) : 1;
            string tag = d.TryGetValue("kind", out object k) ? Clean(k as string) : null;   // 2.7.0: optional
            string same = d.TryGetValue("same", out object sm) ? Clean(sm as string) : null;   // 2.7.0: optional
            return new CityEvent(month, CityEventKind.OtherMod, 0, weight, text, tag, same);
        }

        /// <summary>One line without tags, at most <see cref="MaxText"/> letters. Null when nothing is left.</summary>
        public static string Clean(string text)
        {
            if (text == null)
            {
                return null;
            }
            string line = new string(text.Where(c => c != '<' && c != '>').Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            return line.Length == 0 ? null : line.Length > MaxText ? line.Substring(0, MaxText - 1) + "…" : line;
        }
    }
}
