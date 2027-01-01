using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Core.Yearly;

namespace CityAdvisor.src.Core.Outside
{
    /// <summary>One row of the city status of another mod: a challenge, a monument, a landmark, a level, a path, or the mod's own totals.</summary>
    public sealed record StatusRow(string ModId, string Id, string Kind, string Name, int? Level, string State, int? Month, string Benefit,
        double? Money, double? Progress, MapPoint? At, double? Total);

    /// <summary>
    /// 2.7.0: reads the city status rows that other mods publish under key "citystate.status.v1" of the application domain: mod ID to a
    /// function that returns one dictionary for each row. Only .NET types. Copies the shape of <c>OutsideTransit</c>: a slot for each
    /// call, the last good rows for three failed reads in a row, one log line per mod, never an exception. Without the key the result is
    /// empty and the city card is not shown. No game types.
    /// </summary>
    public sealed class OutsideStatus
    {
        public const string Slot = "citystate.status.v1";

        /// <summary>The most rows one mod may send. City Challenges 1.5.0 can reach about 38.</summary>
        public const int MaxRows = 100;

        /// <summary>Failed reads in a row that keep the last good rows of a mod.</summary>
        public const int MaxFailures = 3;

        private readonly Func<string, object> slot;
        private readonly Action<string> log;
        private readonly Dictionary<string, List<StatusRow>> lastGood = new();
        private readonly Dictionary<string, int> failures = new();
        private readonly HashSet<string> logged = new();

        public OutsideStatus(Func<string, object> slot = null, Action<string> log = null)
        {
            this.slot = slot ?? (name => AppDomain.CurrentDomain.GetData(name));
            this.log = log;
        }

        /// <summary>Forget the rows of every mod. The city card calls it with the other readers' Reset.</summary>
        public void Reset()
        {
            lastGood.Clear();
            failures.Clear();
        }

        /// <summary>The status rows of every mod, in the order the mods give them. Empty when no mod publishes any.</summary>
        public IReadOnlyList<StatusRow> Read()
        {
            var result = new List<StatusRow>();
            List<KeyValuePair<string, Func<IList<IDictionary<string, object>>>>> mods;
            try
            {
                if (!(slot(Slot) is IDictionary<string, Func<IList<IDictionary<string, object>>>> published))
                {
                    return result;
                }
                mods = published.ToList();
            }
            catch (Exception e)
            {
                LogOnce(Slot, e);
                return result;
            }

            foreach (KeyValuePair<string, Func<IList<IDictionary<string, object>>>> mod in mods)
            {
                try
                {
                    var rows = new List<StatusRow>();
                    foreach (IDictionary<string, object> raw in (mod.Value() ?? new List<IDictionary<string, object>>()).Take(MaxRows))
                    {
                        StatusRow row = Parse(mod.Key, raw);
                        if (row != null)
                        {
                            rows.Add(row);
                        }
                    }
                    failures[mod.Key] = 0;
                    lastGood[mod.Key] = rows;
                    result.AddRange(rows);
                }
                catch (Exception e)
                {
                    int count = (failures.TryGetValue(mod.Key, out int before) ? before : 0) + 1;
                    failures[mod.Key] = count;
                    LogOnce(mod.Key, e);
                    if (count <= MaxFailures && lastGood.TryGetValue(mod.Key, out List<StatusRow> kept))
                    {
                        result.AddRange(kept);
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// One row, or null: a row without id, kind or name is dropped. Level and progress must be whole and between 0 and 1 (else null).
        /// The position needs x and z together; y is optional, and without it At.Y is NaN (the height is found on the click).
        /// </summary>
        private static StatusRow Parse(string modId, IDictionary<string, object> d)
        {
            if (d == null)
            {
                return null;
            }
            string id = Text(d, "id", 80);
            string kind = Text(d, "kind", 40);
            string name = Clean(Get(d, "name") as string);
            if (id == null || kind == null || name == null)
            {
                return null;
            }
            int? level = Whole(d, "level");
            double? progress = Number(d, "progress") is double p && p >= 0.0 && p <= 1.0 ? p : (double?)null;
            double? x = Number(d, "x");
            double? z = Number(d, "z");
            MapPoint? at = null;
            if (x.HasValue && z.HasValue)
            {
                double y = Number(d, "y") ?? double.NaN;
                at = new MapPoint((float)x.Value, (float)y, (float)z.Value);
            }
            return new StatusRow(modId, id, kind, name, level, Text(d, "state", 40), Whole(d, "month"), Clean(Get(d, "benefit") as string),
                Number(d, "money"), progress, at, Number(d, "total"));
        }

        /// <summary>Text for a tag, a state or a name: one line, without tags, at most 120 letters.</summary>
        private static string Clean(string text) => OutsideEvents.Clean(text);

        private static string Text(IDictionary<string, object> d, string key, int max) => OutsideValues.Text(d, key, max);
        private static object Get(IDictionary<string, object> d, string key) => OutsideValues.Get(d, key);
        private static double? Number(IDictionary<string, object> d, string key) => OutsideValues.Number(d, key);
        private static int? Whole(IDictionary<string, object> d, string key) => OutsideValues.Whole(d, key);

        private void LogOnce(string modId, Exception e)
        {
            if (logged.Add(modId))
            {
                log?.Invoke("Outside status " + modId + ": " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
