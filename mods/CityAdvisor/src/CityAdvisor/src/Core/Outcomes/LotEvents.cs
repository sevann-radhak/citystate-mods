using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Zoning;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>1.8.0: what another mod reports about a lot: burning, damaged, held empty by a fire, or another state.</summary>
    public enum LotEventKind { None, Burning, Damaged, Held, Other }

    /// <summary>
    /// One lot's event. Months: how long until it ends (repair, or free land). LandValue: points of land value the
    /// lot lost (0 to 100). Text: the mod's own sentence, used only for <see cref="LotEventKind.Other"/> and for a lot that only loses value.
    /// </summary>
    public sealed record LotEvent(LotEventKind Kind, int Months, float LandValue, string Text);

    /// <summary>
    /// 1.8.0: reads the lot events other mods publish (slot "citystate.lot.v1"), one lot at a time. Looked up at each
    /// use. A mod that fails 3 times in a row is ignored until <see cref="Reset"/>. Pure logic.
    /// </summary>
    public sealed class LotEvents
    {
        public const string Slot = "citystate.lot.v1";

        /// <summary>Failures in a row before a mod is ignored.</summary>
        public const int MaxFailures = 3;

        /// <summary>The land value that is shown, in points.</summary>
        public const float ShowLandValue = 0.5f;

        private readonly Func<string, object> slot;
        private readonly Action<string> log;
        private readonly Dictionary<string, int> failures = new();
        private readonly HashSet<string> logged = new();

        public LotEvents(Func<string, object> slot = null, Action<string> log = null)
        {
            this.slot = slot ?? (name => AppDomain.CurrentDomain.GetData(name));
            this.log = log;
        }

        /// <summary>True when the slot has the right type and at least one mod in it.</summary>
        public bool Published
        {
            get
            {
                try
                {
                    return slot(Slot) is IDictionary<string, Func<int, IDictionary<string, object>>> mods && mods.Count > 0;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// The event of a lot, from the mods. Burning wins over held, held over damaged, damaged over another state.
        /// Land value adds up. Null when nothing is reported and the lost land value is below 0.5.
        /// </summary>
        public LotEvent Of(int lot)
        {
            var mods = Mods();
            if (mods == null)
            {
                return null;
            }

            LotEventKind best = LotEventKind.None;
            int bestMonths = 0;
            string bestText = null;
            float landValue = 0f;
            foreach (KeyValuePair<string, Func<int, IDictionary<string, object>>> mod in mods)
            {
                IDictionary<string, object> d = Read(mod.Key, mod.Value, lot);
                if (d == null)
                {
                    continue;
                }

                float lost = Math.Max(0f, Math.Min(100f, FloatOf(d, "landValue")));
                landValue += lost;
                LotEventKind kind = KindOf(StringOf(d, "state"));
                if (kind == LotEventKind.None)
                {
                    // Only a loss of value: the mod's sentence says why (a fire nearby, no fire cover...).
                    if (best == LotEventKind.None && lost > 0f && string.IsNullOrEmpty(bestText))
                    {
                        bestText = StringOf(d, "text");
                    }
                    continue;
                }

                if (best == LotEventKind.None || Rank(kind) < Rank(best))
                {
                    best = kind;
                    bestMonths = Math.Max(0, IntOf(d, "months"));
                    bestText = StringOf(d, "text");
                }
            }

            landValue = Math.Max(0f, Math.Min(100f, landValue));
            if (best == LotEventKind.None && landValue < ShowLandValue)
            {
                return null;
            }

            return new LotEvent(best, bestMonths, landValue, bestText);
        }

        /// <summary>True when another mod keeps the lot empty after a fire. False after 3 failures in a row, until Reset.</summary>
        public bool IsHeld(int lot)
        {
            var mods = Mods();
            if (mods == null)
            {
                return false;
            }

            foreach (KeyValuePair<string, Func<int, IDictionary<string, object>>> mod in mods)
            {
                IDictionary<string, object> d = Read(mod.Key, mod.Value, lot);
                if (d != null && KindOf(StringOf(d, "state")) == LotEventKind.Held)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>City load or unload: the failures start again.</summary>
        public void Reset()
        {
            failures.Clear();
            logged.Clear();
        }

        private List<KeyValuePair<string, Func<int, IDictionary<string, object>>>> Mods()
        {
            try
            {
                if (!(slot(Slot) is IDictionary<string, Func<int, IDictionary<string, object>>> mods) || mods.Count == 0)
                {
                    return null;
                }

                return new List<KeyValuePair<string, Func<int, IDictionary<string, object>>>>(mods);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>One mod's dictionary for a lot. Null when it has none, or when it failed (counted, and logged once).</summary>
        private IDictionary<string, object> Read(string modId, Func<int, IDictionary<string, object>> read, int lot)
        {
            failures.TryGetValue(modId, out int count);
            if (count >= MaxFailures)
            {
                return null;
            }

            try
            {
                IDictionary<string, object> d = read(lot);
                failures[modId] = 0;
                return d;
            }
            catch (Exception e)
            {
                failures[modId] = count + 1;
                if (log != null && logged.Add(modId))
                {
                    log("Lot events " + modId + ": " + e.GetType().Name + ": " + e.Message);
                }

                return null;
            }
        }

        private static LotEventKind KindOf(string state)
        {
            switch (state)
            {
                case "burning": return LotEventKind.Burning;
                case "held": return LotEventKind.Held;
                case "damaged": return LotEventKind.Damaged;
                case null:
                case "": return LotEventKind.None;
                default: return LotEventKind.Other;
            }
        }

        private static int Rank(LotEventKind kind)
        {
            switch (kind)
            {
                case LotEventKind.Burning: return 0;
                case LotEventKind.Held: return 1;
                case LotEventKind.Damaged: return 2;
                default: return 3;
            }
        }

        private static string StringOf(IDictionary<string, object> d, string key)
        {
            return d.TryGetValue(key, out object v) ? v as string ?? string.Empty : string.Empty;
        }

        private static float FloatOf(IDictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out object v))
            {
                return 0f;
            }

            switch (v)
            {
                case int i: return i;
                case long l: return l;
                case float f: return float.IsNaN(f) || float.IsInfinity(f) ? 0f : f;
                case double db: return double.IsNaN(db) || double.IsInfinity(db) ? 0f : (float)db;
                default: return 0f;
            }
        }

        private static int IntOf(IDictionary<string, object> d, string key)
        {
            float f = FloatOf(d, key);
            return f < 0 ? 0 : (int)Math.Floor(f);
        }
    }

    /// <summary>1.8.0: the lot card lines of a lot event. Pure logic.</summary>
    public static class LotEventText
    {
        /// <summary>
        /// The lines of the event: the state, then the land value when it is 0.5 or more. 1.8.1: a lot that only loses value has one
        /// line, City Advisor's. The other mod's sentence said the same again, in the game's language.
        /// </summary>
        public static IReadOnlyList<string> Lines(LotEvent e, TextFormatter text)
        {
            var lines = new List<string>();
            if (e == null)
            {
                return lines;
            }

            switch (e.Kind)
            {
                case LotEventKind.Burning:
                    lines.Add(text.Get(TextKeys.LotEventBurning));
                    break;
                case LotEventKind.Damaged:
                    lines.Add(text.Get(MonthKeys.Of(TextKeys.LotEventDamaged, e.Months), e.Months));
                    break;
                case LotEventKind.Held:
                    lines.Add(text.Get(MonthKeys.Of(TextKeys.LotEventHeld, e.Months), e.Months));
                    break;
                case LotEventKind.Other:
                    if (!string.IsNullOrEmpty(e.Text))
                    {
                        lines.Add(e.Text);
                    }
                    break;
            }

            if (e.LandValue >= LotEvents.ShowLandValue)
            {
                lines.Add(text.Get(TextKeys.LotEventLandValue, Rounding.Whole(e.LandValue)));
            }
            return lines;
        }

        /// <summary>
        /// Puts the event into the lot card. No event: the same list. No list: a new one with the title. A held lot
        /// gets its advice from 1.8.0 (it replaces the 1.7.2 text); a burning one has no advice.
        /// </summary>
        public static LotListView Into(LotListView list, LotEvent e, TextFormatter text)
        {
            if (e == null)
            {
                return list;
            }

            IReadOnlyList<string> lines = Lines(e, text);
            if (lines.Count == 0)
            {
                return list;
            }
            if (list == null)
            {
                // "Fire on this lot" only when it is so. 1.8.1: a lot that only loses value has a short title. An unknown state has its first line as title.
                bool fire = e.Kind is LotEventKind.Burning or LotEventKind.Damaged or LotEventKind.Held;
                bool valueOnly = e.Kind == LotEventKind.None;
                list = new LotListView
                {
                    Title = fire ? text.Get(TextKeys.LotEventTitle) : valueOnly ? text.Get(TextKeys.LotEventValueTitle) : lines[0],
                    Lines = new List<LotListLine>(),
                };
                if (!fire && !valueOnly)
                {
                    List<string> rest = new(lines);
                    rest.RemoveAt(0);
                    lines = rest;
                }
            }

            list.Event = lines.Count == 0 ? null : lines;
            if (e.Kind == LotEventKind.Held)
            {
                list.Advice = text.Get(TextKeys.LotEventHeldFix);
            }
            else if (e.Kind == LotEventKind.Burning)
            {
                list.Advice = null;
            }

            return list;
        }
    }
}
