using CityAdvisor.src.Core.Outcomes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>Keys of the SPEC v8.3 outcome cards: health of the homes and the game's alerts.</summary>
    public static class HealthKeys
    {
        private const string Prefix = "cityadvisor.health.";
        private const string GamePrefix = "cityadvisor.gameAlert.";

        /// <summary>The key of a text with the count 1 ("1 home"), next to the plural key ("{0} homes").</summary>
        public const string OneSuffix = ".one";

        public static readonly string[] Levels = { "critical", "warning", "watch" };

        public const string Cause = Prefix + "cause";
        public const string CauseWatch = Prefix + "causeWatch";
        public const string FixWeakHospitalFund = Prefix + "fix.weakHospitalFund";
        public const string Forecast = Prefix + "forecast";
        public const string ForecastOne = Forecast + OneSuffix;

        public const string GameAlertTitle = GamePrefix + "title";
        public const string GameAlertTitleOne = GameAlertTitle + OneSuffix;
        public const string GameAlertCause = GamePrefix + "cause";
        public const string OtherAlertsTitle = GamePrefix + "others.title";
        public const string OtherAlertsCause = GamePrefix + "others.cause";
        public const string OtherAlertsFix = GamePrefix + "others.fix";
        public const string OtherAlertLine = GamePrefix + "others.line";

        public static string Title(string level) => Prefix + "title." + level;

        /// <summary>The title of a level for a count of homes: the singular key when there is one home.</summary>
        public static string Title(string level, int count) => Counted(Title(level), count);

        /// <summary>The singular key (".one") for the count 1, the plural key otherwise.</summary>
        public static string Counted(string key, int count) => count == 1 ? key + OneSuffix : key;

        public static string Part(HealthCause cause) => Prefix + "part." + Lower(cause.ToString());

        public static string Fix(HealthCause cause) => Prefix + "fix." + Lower(cause.ToString());

        public static string GameAlertName(GameAlert alert) => GamePrefix + "name." + GameAlerts.Key(alert);

        public static string GameAlertFix(GameAlert alert) => GamePrefix + "fix." + GameAlerts.Key(alert);

        /// <summary>Every key of this class, for the localization tests.</summary>
        public static IEnumerable<string> Keys
        {
            get
            {
                List<string> keys = new() { Cause, CauseWatch, FixWeakHospitalFund, FixWeakHospitalFund + OneSuffix, Forecast, ForecastOne, GameAlertTitle, GameAlertTitleOne,
                    GameAlertCause, OtherAlertsTitle, OtherAlertsCause, OtherAlertsFix, OtherAlertLine };
                keys.AddRange(Levels.Select(l => Title(l)));
                keys.AddRange(Levels.Select(l => Title(l, 1)));
                foreach (HealthCause cause in (HealthCause[])Enum.GetValues(typeof(HealthCause)))
                {
                    keys.Add(Part(cause));
                    keys.Add(Fix(cause));
                }
                foreach (GameAlert alert in (GameAlert[])Enum.GetValues(typeof(GameAlert)))
                {
                    if (alert == GameAlert.None || GameAlerts.IsCoveredElsewhere(alert))
                    {
                        continue;
                    }
                    keys.Add(GameAlertName(alert));
                    if (GameAlerts.CategoryOf(alert).HasValue)
                    {
                        keys.Add(GameAlertFix(alert));
                    }
                }
                return keys;
            }
        }

        private static string Lower(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);
    }
}
