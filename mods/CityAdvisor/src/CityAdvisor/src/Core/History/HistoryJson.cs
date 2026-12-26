using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Localization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CityAdvisor.src.Core.History
{
    /// <summary>
    /// Writes and reads history.json. Pure code. Numbers always use the invariant culture, and NaN or infinity is never written. The reader
    /// never throws: unknown fields are ignored, missing ones get their default, and an entry without its main fields is dropped.
    /// </summary>
    public static class HistoryJson
    {
        // ---------- write ----------

        public static string Write(HistoryFile file)
        {
            StringBuilder b = new();
            b.Append("{\"version\":");
            Int(b, file.version);
            if (file.lastMonth.HasValue)
            {
                b.Append(",\"lastMonth\":");
                Int(b, file.lastMonth.Value);
            }
            b.Append(",\"lots\":");
            List(b, file.lots, l =>
            {
                b.Append("{\"lot\":"); Int(b, l.lot);
                b.Append(",\"category\":"); Int(b, l.category);
                b.Append(",\"hasPosition\":"); Bool(b, l.hasPosition);
                b.Append(",\"x\":"); Int(b, l.x);
                b.Append(",\"z\":"); Int(b, l.z);
                b.Append(",\"samples\":"); Samples(b, l.samples);
                b.Append('}');
            });
            b.Append(",\"networks\":");
            List(b, file.networks, n =>
            {
                b.Append("{\"category\":"); Int(b, n.category);
                b.Append(",\"samples\":"); Samples(b, n.samples);
                b.Append('}');
            });
            b.Append(",\"city\":");
            List(b, file.city, c =>
            {
                b.Append("{\"population\":"); Int(b, c.population);
                b.Append(",\"tax\":"); Number(b, c.tax);
                b.Append(",\"costs\":"); Number(b, c.costs);
                b.Append(",\"flow\":"); Number(b, c.flow);
                b.Append(",\"balance\":"); Number(b, c.balance);
                if (c.month.HasValue)
                {
                    b.Append(",\"month\":"); Int(b, c.month.Value);
                }
                b.Append('}');
            });
            b.Append(",\"followUps\":");
            List(b, file.followUps, f =>
            {
                b.Append("{\"kind\":"); Int(b, f.kind);
                b.Append(",\"key\":"); Text(b, f.key);
                b.Append(",\"startMonth\":"); Int(b, f.startMonth);
                b.Append(",\"before\":"); Number(b, f.before);
                b.Append(",\"beforeAux\":"); Number(b, f.beforeAux);
                b.Append(",\"after\":"); Number(b, f.after);
                b.Append(",\"state\":"); Int(b, f.state);
                b.Append(",\"readMonth\":"); Int(b, f.readMonth);
                b.Append(",\"dismissed\":"); Bool(b, f.dismissed);
                if (f.starGoal.HasValue)
                {
                    b.Append(",\"starGoal\":"); Number(b, f.starGoal.Value);
                }
                b.Append('}');
            });
            return b.Append('}').ToString();
        }

        private static void List<T>(StringBuilder b, List<T> items, Action<T> write) where T : class
        {
            b.Append('[');
            bool first = true;
            foreach (T item in items ?? new List<T>())
            {
                if (item == null)
                {
                    continue;
                }
                if (!first)
                {
                    b.Append(',');
                }
                first = false;
                write(item);
            }
            b.Append(']');
        }

        private static void Samples(StringBuilder b, List<HistorySample> samples)
        {
            List(b, samples, s =>
            {
                b.Append("{\"users\":"); Single(b, s.users);
                b.Append(",\"capacity\":"); Single(b, s.capacity);
                b.Append('}');
            });
        }

        private static void Int(StringBuilder b, int value) => b.Append(value.ToString(CultureInfo.InvariantCulture));

        private static void Bool(StringBuilder b, bool value) => b.Append(value ? "true" : "false");

        // "null" for NaN and infinity: the reader then drops the entry. The callers leave those entries out before.
        private static void Number(StringBuilder b, double value) =>
            b.Append(double.IsNaN(value) || double.IsInfinity(value) ? "null" : value.ToString("R", CultureInfo.InvariantCulture));

        private static void Single(StringBuilder b, float value) =>
            b.Append(float.IsNaN(value) || float.IsInfinity(value) ? "null" : value.ToString("R", CultureInfo.InvariantCulture));

        private static void Text(StringBuilder b, string value)
        {
            b.Append('"');
            foreach (char c in value ?? "")
            {
                if (c == '"' || c == '\\')
                {
                    b.Append('\\').Append(c);
                }
                else if (c < ' ' || char.IsSurrogate(c))
                {
                    b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    b.Append(c);
                }
            }
            b.Append('"');
        }

        // ---------- read ----------

        /// <summary>The file, or null when the text is damaged (not JSON, or without a version number). Never throws.</summary>
        public static HistoryFile Read(string text)
        {
            object root;
            try
            {
                JsonReader reader = new(text ?? "");
                root = reader.ReadValue();
                reader.SkipSpace();
                if (!reader.AtEnd)
                {
                    return null;
                }
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                return null;
            }

            if (!(root is Dictionary<string, object> o) || !TryInt(o, "version", out int version))
            {
                return null;
            }

            HistoryFile file = new() { version = version, lastMonth = TryInt(o, "lastMonth", out int month) && month >= 0 ? month : (int?)null };
            if (version > HistoryFile.CurrentVersion)
            {
                return file;   // Only its version is used
            }

            foreach (Dictionary<string, object> l in Objects(o, "lots"))
            {
                if (TryInt(l, "lot", out int lot) && TryInt(l, "category", out int category) && ReadSamples(l) is List<HistorySample> samples)
                {
                    bool position = Flag(l, "hasPosition") & TryInt(l, "x", out int x) & TryInt(l, "z", out int z);
                    file.lots.Add(new HistoryLot { lot = lot, category = category, hasPosition = position, x = x, z = z, samples = samples });
                }
            }
            foreach (Dictionary<string, object> n in Objects(o, "networks"))
            {
                if (TryInt(n, "category", out int category) && ReadSamples(n) is List<HistorySample> samples)
                {
                    file.networks.Add(new HistoryNetwork { category = category, samples = samples });
                }
            }
            foreach (Dictionary<string, object> c in Objects(o, "city"))
            {
                if (TryInt(c, "population", out int population) && TryNumber(c, "tax", out double tax) && TryNumber(c, "costs", out double costs)
                    && TryNumber(c, "flow", out double flow) && TryNumber(c, "balance", out double balance))
                {
                    var sample = new CityHistorySample { population = population, tax = tax, costs = costs, flow = flow, balance = balance };
                    if (TryInt(c, "month", out int sampleMonth))
                    {
                        sample.month = sampleMonth;
                    }
                    file.city.Add(sample);
                }
            }
            foreach (Dictionary<string, object> f in Objects(o, "followUps"))
            {
                if (TryInt(f, "kind", out int kind) && f.TryGetValue("key", out object key) && key is string name && TryInt(f, "startMonth", out int start)
                    && TryNumber(f, "before", out double before) && TryNumber(f, "beforeAux", out double aux) && TryNumber(f, "after", out double after)
                    && TryInt(f, "state", out int state) && TryInt(f, "readMonth", out int readMonth))
                {
                    file.followUps.Add(new HistoryFollowUp
                    {
                        kind = kind, key = name, startMonth = start, before = before, beforeAux = aux, after = after, state = state,
                        readMonth = readMonth, dismissed = Flag(f, "dismissed"),
                        starGoal = TryNumber(f, "starGoal", out double goal) ? goal : (double?)null,
                    });
                }
            }
            return file;
        }

        /// <summary>The objects of a list. Empty when there is none, or when it is longer than any city needs (HistoryValidation).</summary>
        private static IEnumerable<Dictionary<string, object>> Objects(Dictionary<string, object> o, string name)
        {
            if (o.TryGetValue(name, out object value) && value is List<object> list && HistoryValidation.IsValidList(list.Count))
            {
                foreach (object item in list)
                {
                    if (item is Dictionary<string, object> entry)
                    {
                        yield return entry;
                    }
                }
            }
        }

        /// <summary>The samples of an entry. Null when one of them is damaged: half a list would make a wrong trend.</summary>
        private static List<HistorySample> ReadSamples(Dictionary<string, object> o)
        {
            if (!o.TryGetValue("samples", out object value) || !(value is List<object> list) || !HistoryValidation.IsValidList(list.Count))
            {
                return null;
            }

            List<HistorySample> samples = new();
            foreach (object item in list)
            {
                if (!(item is Dictionary<string, object> s) || !TryNumber(s, "users", out double users) || !TryNumber(s, "capacity", out double capacity))
                {
                    return null;
                }
                samples.Add(new HistorySample { users = (float)users, capacity = (float)capacity });
            }
            return samples;
        }

        private static bool Flag(Dictionary<string, object> o, string name) => o.TryGetValue(name, out object value) && value is true;

        private static bool TryNumber(Dictionary<string, object> o, string name, out double number)
        {
            number = 0.0;
            if (o.TryGetValue(name, out object value) && value is double d && !double.IsNaN(d) && !double.IsInfinity(d))
            {
                number = d;
                return true;
            }
            return false;
        }

        private static bool TryInt(Dictionary<string, object> o, string name, out int number)
        {
            number = 0;
            if (TryNumber(o, name, out double d) && d == Math.Floor(d) && d >= int.MinValue && d <= int.MaxValue)
            {
                number = (int)d;
                return true;
            }
            return false;
        }
    }
}
