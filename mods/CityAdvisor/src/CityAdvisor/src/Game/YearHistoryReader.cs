using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Yearly;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// 2.5.0: reads one year of the game's own history (StatsUI._.history, saved with the city) for the yearly paper. Read only, one
    /// time for each edition. Never throws.
    /// </summary>
    public static class YearHistoryReader
    {
        /// <summary>The positions of the scores in the game's monthly statistics (the same ones that PulseCatalog and City Challenges read).</summary>
        private static readonly (YearTopic Topic, int Variable)[] Variables =
        {
            (YearTopic.Education, 0), (YearTopic.QualityOfLife, 14), (YearTopic.Health, 15), (YearTopic.CleanAir, 24), (YearTopic.Power, 27),
            (YearTopic.Water, 28), (YearTopic.Traffic, 31), (YearTopic.Debt, 37), (YearTopic.Unemployment, 42),
        };

        /// <summary>Only these can be a record: the others move with the size of the city.</summary>
        private static readonly YearTopic[] Records = { YearTopic.Education, YearTopic.Health, YearTopic.QualityOfLife };

        private const int StarsVariable = 17;        // Stars x 20
        private const int RecordMonths = 24;         // Months before the year that a record needs

        /// <summary>The year (from 0), or null when the history cannot be read.</summary>
        public static GameYear Read(int year, int monthNow, bool cheated, Action<string> log)
        {
            try
            {
                return ReadYear(year, monthNow, cheated);
            }
            catch (Exception e)
            {
                log?.Invoke("Yearly paper: history not read: " + e.GetType().Name + ": " + e.Message);
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static GameYear ReadYear(int year, int monthNow, bool cheated)
        {
            CityStatsHistory history = StatsUI._ != null ? StatsUI._.history : default(CityStatsHistory);
            int n = StatsUI._ != null ? history.totalRecordedMonths : 0;
            if (n <= 0 || n > CityStatsHistory.MAX_MONTHS)
            {
                return null;
            }

            // The game writes an entry when a month starts: the newest one (n - 1) is the start of the month now, so 13 of them are a year.
            // Month 0 has none. It counts from n, because the table moves after 2,400 months. The game has no bounds check: only entries 0 to n - 1 are read.
            int EntryOf(int month) => month - monthNow + n - 1;
            float? At(int variable, int month)
            {
                int entry = EntryOf(month);
                return entry >= 0 && entry < n ? history.GetValue(variable, entry) : (float?)null;
            }

            int first = year * 12;
            var scores = new Dictionary<YearTopic, double?[]>();
            foreach ((YearTopic topic, int variable) in Variables)
            {
                var values = new double?[CityCharts.Points];
                for (int i = 0; i < values.Length; i++)
                {
                    values[i] = At(variable, first + i);
                }
                scores[topic] = values;
            }

            var stars = new int?[CityCharts.Points];
            for (int i = 0; i < stars.Length; i++)
            {
                float? value = At(StarsVariable, first + i);
                stars[i] = value.HasValue ? (int)Math.Round(value.Value / 20f) : (int?)null;
            }

            var best = new Dictionary<YearTopic, double>();
            int before = EntryOf(first);   // The entries 0 to this one are before the year
            if (before + 1 >= RecordMonths)
            {
                foreach (YearTopic topic in Records)
                {
                    int variable = Array.Find(Variables, v => v.Topic == topic).Variable;
                    double top = 0.0;
                    for (int entry = 0; entry <= before; entry++)
                    {
                        top = Math.Max(top, history.GetValue(variable, entry));
                    }
                    best[topic] = top;
                }
            }
            return new GameYear { Scores = scores, Stars = stars, BestBefore = best, Cheated = cheated };
        }

        /// <summary>The game's own name of the year of a month, e.g. "Year 12". The first year of a city is "Year 0". Its number when it cannot be read.</summary>
        public static string YearText(int month)
        {
            try
            {
                string text = GameYearText(month);
                return string.IsNullOrWhiteSpace(text) ? (month / 12).ToString() : text.Trim();
            }
            catch (Exception)
            {
                return (month / 12).ToString();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string GameYearText(int month) => CityTitle.YearText(month);

        /// <summary>The name of the open city, or null: then the paper is "The Gazette". The game has none until the player accepts the map.</summary>
        public static string CityName()
        {
            try
            {
                string name = GameCityName();
                return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
            }
            catch (Exception)
            {
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string GameCityName() => DataUI._ != null ? DataUI._.CityName() : null;

        /// <summary>The game's own name of a service type.</summary>
        public static string BuildingName(int nativeType)
        {
            try
            {
                return NameOf(nativeType) ?? "-";
            }
            catch (Exception)
            {
                return "-";
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string NameOf(int nativeType)
        {
            if (Loc._ == null || EstateUtils.serviceTypeData == null || nativeType < 0 || nativeType >= EstateUtils.serviceTypeData.Length)
            {
                return null;
            }
            string key = EstateUtils.serviceTypeData[nativeType].locKey;
            return string.IsNullOrEmpty(key) ? null : GameServices.GameText(key);
        }
    }
}
