using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CityAdvisor.src.Core.City
{
    /// <summary>Pure rules about the goals of the next star.</summary>
    public static class MilestoneRules
    {
        /// <summary>The game's history variables that show the progress of a goal (the minimum is used). Empty: no history.</summary>
        public static int[] HistoryVariables(string label)
        {
            switch (label)
            {
                case "ms_unemployment": return new[] { 42 };
                case "ms_utilities": return new[] { 27, 28 };
                case "ms_education60":
                case "ms_education90": return new[] { 0 };
                case "ms_health50": return new[] { 15 };
                case "ms_debt": return new[] { 37 };
                case "ms_qol70":
                case "ms_qol90": return new[] { 14 };
                case "ms_traffic": return new[] { 31 };
                default: return new int[0];
            }
        }

        /// <summary>Just after a load the game's debt share is still 0 while the city has a debt: the goal has no value yet.</summary>
        public static bool DebtNotReady(string label, float value, double debtTotal) => label == "ms_debt" && value <= 0f && debtTotal >= 1.0;

        /// <summary>How far a goal is, 0 to 1: no value 0, met 1, at least value / target, at most target / value.</summary>
        public static float Progress(MilestoneGoalView g)
        {
            if (g == null || !g.Value.HasValue)
            {
                return 0f;
            }

            if (g.Met)
            {
                return 1f;
            }

            float value = g.Value.Value;
            float ratio = g.AtMost ? (value > 0f ? g.Target / value : 1f) : (g.Target > 0f ? value / g.Target : 1f);
            return Math.Max(0f, Math.Min(1f, ratio));
        }

        /// <summary>True when the last 3 months moved the goal the right way, false when the wrong way, null when flat or unknown.</summary>
        public static bool? Toward(MilestoneGoalView g)
        {
            if (g == null || !g.Change3.HasValue || Math.Abs(g.Change3.Value) < 0.05f)
            {
                return null;
            }

            return g.AtMost ? g.Change3.Value < 0f : g.Change3.Value > 0f;
        }

        /// <summary>A goal value as the game shows it: "12.3 %", "#7" or "2,000".</summary>
        public static string Format(float value, string unit, CultureInfo culture)
        {
            switch (unit)
            {
                case "%": return value.ToString("0.0", culture) + "%";
                case "#": return "#" + ((int)value).ToString(culture);
                default: return value.ToString("#,0", culture);
            }
        }

        /// <summary>Categories whose services help an unmet goal. Empty when cheats are on or all 5 stars are done.</summary>
        public static IReadOnlyCollection<Category> HelpedCategories(MilestoneSnapshot s)
        {
            HashSet<Category> result = new();
            if (s == null || s.Cheated || s.Stars >= 5)
            {
                return result;
            }

            foreach (MilestoneGoalView goal in s.Goals.Where(g => !g.Met))
            {
                switch (goal.LabelKey)
                {
                    case "ms_utilities":
                        result.Add(Category.Energy);
                        result.Add(Category.Water);
                        break;
                    case "ms_education60":
                    case "ms_education90":
                    case "ms_schools":
                        result.Add(Category.Education);
                        break;
                    case "ms_health50":
                        result.Add(Category.Health);
                        break;
                    case "ms_traffic":
                        result.Add(Category.Transport);
                        break;
                }
            }
            return result;
        }

        /// <summary>True when fixing this problem card helps a goal of the next star.</summary>
        public static bool HelpsStar(MilestoneSnapshot s, Advice a)
        {
            if (s == null || a == null || !a.IsProblem || s.Cheated || s.Stars >= 5)
            {
                return false;
            }

            if (a.Id != null && a.Id.StartsWith("finance|", StringComparison.Ordinal))
            {
                return s.Goals.Any(g => !g.Met && g.LabelKey == "ms_debt");
            }

            return !a.AnyCategory && HelpedCategories(s).Contains(a.Category);
        }
    }
}
