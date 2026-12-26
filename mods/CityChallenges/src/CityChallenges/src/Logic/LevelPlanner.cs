using System;
using System.Collections.Generic;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>
    /// Adds the level notice and the yearly fireworks to the plan of one month. Pure code: no game types.
    /// </summary>
    public static class LevelPlanner
    {
        /// <summary>Fireworks size when the top level is reached.</summary>
        public const int TopLevelStars = 5;

        private const int MonthsInYear = 12;

        /// <summary>
        /// Returns a new plan. At most one fireworks show per month: the largest of the medal, yearly and top level sizes.
        /// </summary>
        /// <param name="basePlan">The plan of the medals, from NoticePlanner.</param>
        /// <param name="table">The levels. Null when levels.json could not be read: the plan stays as it is.</param>
        /// <param name="before">The level before this month.</param>
        /// <param name="after">The level after this month.</param>
        /// <param name="firstCheck">True for the first check of the city: the history notice names the level.</param>
        /// <param name="totalMonths">The game month that was counted.</param>
        /// <param name="showNotices">False hides the level and yearly notices, not the fireworks.</param>
        /// <param name="yearlyOn">False stops the yearly fireworks only.</param>
        public static NoticePlan Plan(NoticePlan basePlan, LevelTable table, int before, int after, bool firstCheck,
            int totalMonths, bool showNotices, bool yearlyOn)
        {
            if (basePlan == null) throw new ArgumentNullException("basePlan");
            if (table == null) return basePlan;

            var notices = new List<Notice>(basePlan.Notices);

            if (firstCheck)
            {
                for (int i = 0; i < notices.Count && after > 0; i++)
                {
                    Notice history = notices[i];
                    if (history.Kind != NoticeKind.History) continue;
                    notices[i] = new Notice(NoticeKind.HistoryLevel, null, null, MedalLevel.None, history.Count, 0, after);
                }
                return new NoticePlan(notices, basePlan.FireworksStars, basePlan.PrizeTotal);
            }

            int stars = basePlan.FireworksStars;
            var added = new List<Notice>();

            if (after > before)
            {
                if (showNotices) added.Add(new Notice(NoticeKind.LevelUp, null, null, MedalLevel.None, after, 0));
                if (after == table.Top.Number) stars = Math.Max(stars, TopLevelStars);
            }

            if (yearlyOn && after > 0 && totalMonths > 0 && totalMonths % MonthsInYear == 0)
            {
                int yearly = table.Get(after).YearlyStars;
                if (yearly > 0)
                {
                    stars = Math.Max(stars, yearly);
                    if (showNotices)
                        added.Add(new Notice(NoticeKind.Yearly, null, null, MedalLevel.None, totalMonths / MonthsInYear, 0));
                }
            }

            // After the medal and chapter notices, before the prize notice.
            int prizeAt = notices.FindIndex(n => n.Kind == NoticeKind.Prize);
            notices.InsertRange(prizeAt < 0 ? notices.Count : prizeAt, added);

            return new NoticePlan(notices, stars, basePlan.PrizeTotal);
        }
    }
}
