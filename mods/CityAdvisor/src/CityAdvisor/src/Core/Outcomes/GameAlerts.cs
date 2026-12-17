using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>The game's lot alerts (enum Alert, the same order). Counts come from MainInterface.alertCounts.</summary>
    public enum GameAlert
    {
        None = 0,
        NoRoadAccess,
        NoPower,
        NoWater,
        LandValue,
        NoWorkforce,
        Overload,
        UtilityOverload,
        Unemployed,
        Waste,
        Health,
        Education,
        Security,
        DeadEnd,
        OverloadWarning,
        UnemployedWarning,
        NoWorkforceWarning,
        Parking,
        Flood,
        NoRoute,
        Expenses,
    }

    /// <summary>
    /// The game's alerts as the floor of the cards (SPEC v8.3): a card is never better than the game. The alerts
    /// of a category make its card at least a warning. The alerts without a rule of the mod are listed apart.
    /// </summary>
    public static class GameAlerts
    {
        /// <summary>The category whose card an alert raises. Null for alerts the mod has no card for.</summary>
        public static Category? CategoryOf(GameAlert alert)
        {
            return alert switch
            {
                GameAlert.NoPower => Category.Energy,
                GameAlert.NoWater => Category.Water,
                GameAlert.Waste => Category.Waste,
                GameAlert.Health => Category.Health,
                GameAlert.Education => Category.Education,
                GameAlert.Security => Category.Security,
                _ => null,
            };
        }

        /// <summary>
        /// How serious an alert is for the mod. The game's base alert is critical; its "…Warning" variant, the parking alert and the
        /// dead-end icon are a warning. Alerts of a category keep the warning floor of that category.
        /// </summary>
        public static Severity SeverityOf(GameAlert alert)
        {
            return alert switch
            {
                GameAlert.Flood or GameAlert.NoRoadAccess or GameAlert.NoRoute or GameAlert.LandValue or GameAlert.NoWorkforce or GameAlert.Unemployed
                    => Severity.Critical,
                _ => Severity.Warning,
            };
        }

        /// <summary>The topic of an alert that has its own card (<see cref="CityAdvisor.src.Core.Advising.AlertAdvisor"/>). Null otherwise.</summary>
        public static string TopicOf(GameAlert alert)
        {
            return alert switch
            {
                GameAlert.Unemployed or GameAlert.UnemployedWarning => "jobs",
                GameAlert.NoWorkforce or GameAlert.NoWorkforceWarning => "workers",
                GameAlert.LandValue => "land",
                GameAlert.Parking => "parking",
                GameAlert.NoRoadAccess or GameAlert.NoRoute or GameAlert.DeadEnd => "access",
                GameAlert.Flood => "flood",
                _ => null,
            };
        }

        /// <summary>Alerts the mod covers with its own rules, without a category floor (building load and Expenses alerts).</summary>
        /// <param name="modExpenses">False when the game check turned the mod's own Expenses cards off: the alert has no card then.</param>
        public static bool IsCoveredElsewhere(GameAlert alert, bool modExpenses = true)
        {
            return alert is GameAlert.None or GameAlert.Overload or GameAlert.UtilityOverload or GameAlert.OverloadWarning
                || (alert == GameAlert.Expenses && modExpenses);
        }

        /// <summary>The count of one alert. Zero when the list is short or missing.</summary>
        public static int Count(IReadOnlyList<int> counts, GameAlert alert)
        {
            int i = (int)alert;
            return counts != null && i < counts.Count ? Math.Max(0, counts[i]) : 0;
        }

        /// <summary>Alerts with a count and no card of the mod, most first.</summary>
        public static IReadOnlyList<(GameAlert Alert, int Count)> Uncovered(IReadOnlyList<int> counts, bool modExpenses = true)
        {
            return ((GameAlert[])Enum.GetValues(typeof(GameAlert)))
                .Where(a => !IsCoveredElsewhere(a, modExpenses) && !CategoryOf(a).HasValue && TopicOf(a) == null)
                .Select(a => (a, Count(counts, a)))
                .Where(x => x.Item2 > 0)
                .OrderByDescending(x => x.Item2)
                .ToList();
        }

        /// <summary>Lower-camel name used in localization keys, e.g. "noRoadAccess".</summary>
        public static string Key(GameAlert alert)
        {
            string name = alert.ToString();
            return char.ToLowerInvariant(name[0]) + name.Substring(1);
        }
    }
}
