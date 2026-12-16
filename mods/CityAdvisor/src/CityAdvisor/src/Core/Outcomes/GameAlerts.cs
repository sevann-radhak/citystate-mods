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

        /// <summary>Alerts the mod covers with its own rules, without a category floor (building load and Expenses alerts).</summary>
        public static bool IsCoveredElsewhere(GameAlert alert)
        {
            return alert is GameAlert.None or GameAlert.Overload or GameAlert.UtilityOverload or GameAlert.OverloadWarning or GameAlert.Expenses;
        }

        /// <summary>The count of one alert. Zero when the list is short or missing.</summary>
        public static int Count(IReadOnlyList<int> counts, GameAlert alert)
        {
            int i = (int)alert;
            return counts != null && i < counts.Count ? Math.Max(0, counts[i]) : 0;
        }

        /// <summary>Alerts with a count and no card of the mod, most first.</summary>
        public static IReadOnlyList<(GameAlert Alert, int Count)> Uncovered(IReadOnlyList<int> counts)
        {
            return ((GameAlert[])Enum.GetValues(typeof(GameAlert)))
                .Where(a => !IsCoveredElsewhere(a) && !CategoryOf(a).HasValue)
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
