using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CityChallenges.Core
{
    public enum TierStatus
    {
        Won,
        InProgress,
        YearPassed
    }

    /// <summary>One medal level of one challenge, as the window shows it.</summary>
    public sealed class TierRow
    {
        public MedalLevel Level { get; set; }

        /// <summary>1.7: a comeback tier. Its time is "in N months or less" (silver, gold), or any year (bronze).</summary>
        public bool IsComeback { get; set; }

        /// <summary>1.7: the months of a comeback tier for silver and gold. Null for bronze.</summary>
        public int? Within { get; set; }
        public TierStatus Status { get; set; }
        public double Goal { get; set; }

        /// <summary>The tier needs its goal of each kind of line (land and water): the window shows the goal.</summary>
        public bool GoalOfEach { get; set; }
        public int Hold { get; set; }
        public int? BeforeYear { get; set; }
        public int Counter { get; set; }
        public int MonthsLeft { get; set; }
    }

    /// <summary>One row of the window and of the follow panel.</summary>
    public sealed class ChallengeRow
    {
        public string Id { get; set; }
        public string ChapterId { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }

        /// <summary>Best medal the city holds; None when no medal yet.</summary>
        public MedalLevel Medal { get; set; }

        /// <summary>Text such as "Gold", or empty when no medal.</summary>
        public string MedalName { get; set; }

        /// <summary>Text such as "won in year 5 (with help)", or empty when no medal.</summary>
        public string MedalNote { get; set; }

        public bool Hidden { get; set; }

        /// <summary>The live metric value now; null when there is none.</summary>
        public double? Value { get; set; }

        /// <summary>True when <see cref="Value"/> is a percentage.</summary>
        public bool IsPercent { get; set; }

        /// <summary>Bronze, silver, gold, in this order.</summary>
        public TierRow[] Tiers { get; set; }

        /// <summary>Lowest tier still in progress; null when none is.</summary>
        public MedalLevel? NextLevel { get; set; }

        /// <summary>For the next tier: "7 of 12 months". Empty when there is no next tier, or when the city is too small (see StatusText).</summary>
        public string ProgressText { get; set; }

        /// <summary>Short status: no data, all done, out of reach by year, in progress, or the residents the challenge needs.</summary>
        public string StatusText { get; set; }
    }

    public sealed class ChapterRow
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public int Earned { get; set; }
        public int Total { get; set; }

        /// <summary>"2/4".</summary>
        public string CountText { get; set; }
    }

    public sealed class WindowView
    {
        public string Header { get; set; }
        public string MedalCounts { get; set; }
        public List<ChapterRow> Chapters { get; set; }
        public List<ChallengeRow> Challenges { get; set; }
    }

    /// <summary>The mayor level part of the window.</summary>
    public sealed class LevelView
    {
        public string Title { get; set; }
        public string Progress { get; set; }

        /// <summary>0 to 1: how far the city is from the level now to the next one.</summary>
        public float Fraction { get; set; }

        public string NextLine { get; set; }
    }

    /// <summary>
    /// Builds what the window and the follow panel show, from the engine queries.
    /// No Unity types: the game side only draws the rows.
    /// </summary>
    public static class ViewBuilder
    {
        /// <param name="showTransit">True when the transit slot exists with at least one mod. False hides the ferry chapter,
        /// its rows, and so its follow lines.</param>
        public static WindowView Build(ChallengeCatalog catalog, ChallengeEngine engine, CityState state,
            CitySample current, TextTable texts, bool showTransit = true, bool showLots = true)
        {
            if (catalog == null) throw new ArgumentNullException("catalog");
            if (engine == null) throw new ArgumentNullException("engine");
            if (state == null) throw new ArgumentNullException("state");
            if (texts == null) throw new ArgumentNullException("texts");

            int now = current != null ? current.TotalMonths : Math.Max(0, state.LastMonth);

            var rows = new List<ChallengeRow>();
            foreach (ChallengeDefinition def in catalog.Challenges)
            {
                if (!showTransit && def.Chapter == TransitRules.Chapter) continue;
                // 1.7: the rebuilt challenge is shown only with the fire service's lot slot.
                if (!showLots && def.Metric == Metric.RebuiltLots) continue;
                rows.Add(BuildRow(def, engine, state, current, now, texts));
            }

            var chapters = new List<ChapterRow>();
            foreach (string chapterId in catalog.Challenges.Select(c => c.Chapter).Distinct())
            {
                if (!showTransit && chapterId == TransitRules.Chapter) continue;
                List<ChallengeRow> inChapter = rows.Where(r => r.ChapterId == chapterId).ToList();
                int earned = inChapter.Count(r => r.Medal != MedalLevel.None);
                chapters.Add(new ChapterRow
                {
                    Id = chapterId,
                    Title = texts.Get(TextKeys.ChapterName(chapterId)),
                    Earned = earned,
                    Total = inChapter.Count,
                    CountText = texts.Get(TextKeys.ChapterCount, earned, inChapter.Count)
                });
            }

            int gold = rows.Count(r => r.Medal == MedalLevel.Gold);
            int silver = rows.Count(r => r.Medal == MedalLevel.Silver);
            int bronze = rows.Count(r => r.Medal == MedalLevel.Bronze);

            return new WindowView
            {
                Header = texts.Get(TextKeys.WindowHeader, now / 12),
                MedalCounts = texts.Get(TextKeys.WindowMedals, gold, silver, bronze),
                Chapters = chapters,
                Challenges = rows
            };
        }

        public static LevelView BuildLevel(LevelTable table, LevelStatus status, TextTable texts)
        {
            if (table == null) throw new ArgumentNullException("table");
            if (status == null) throw new ArgumentNullException("status");
            if (texts == null) throw new ArgumentNullException("texts");

            LevelDefinition now = status.Level > 0 ? table.Get(status.Level) : null;
            LevelDefinition next = status.Next;

            var view = new LevelView();
            view.Title = now == null
                ? texts.Get(TextKeys.LevelNone)
                : texts.Get(status.WithHelp ? TextKeys.LevelLineWithHelp : TextKeys.LevelLine,
                    now.Number, table.Top.Number, texts.Get(TextKeys.LevelTitle(now.Id)));

            if (next == null)
            {
                view.Progress = texts.Get(TextKeys.LevelPointsTop, status.Points);
                view.Fraction = 1f;
                view.NextLine = texts.Get(TextKeys.LevelTop);
                return view;
            }

            int from = now == null ? 0 : now.Points;
            view.Progress = texts.Get(TextKeys.LevelPoints, status.Points, status.PointsForNext);
            view.Fraction = Math.Max(0f, Math.Min(1f, (status.Points - from) / (float)(next.Points - from)));
            view.NextLine = now == null
                ? texts.Get(TextKeys.LevelStart)
                : texts.Get(NextLineKey(now, next), texts.Get(TextKeys.LevelTitle(next.Id)));
            return view;
        }

        private static string NextLineKey(LevelDefinition now, LevelDefinition next)
        {
            if (next.YearlyStars <= now.YearlyStars) return TextKeys.LevelNextTitle;
            return now.YearlyStars == 0 ? TextKeys.LevelNextFirstFireworks : TextKeys.LevelNextFireworks;
        }

        private static ChallengeRow BuildRow(ChallengeDefinition def, ChallengeEngine engine, CityState state,
            CitySample current, int now, TextTable texts)
        {
            MedalRecord record;
            bool hasMedal = state.Medals.TryGetValue(def.Id, out record) && record.Level != MedalLevel.None;
            MedalLevel medal = hasMedal ? record.Level : MedalLevel.None;

            var row = new ChallengeRow
            {
                Id = def.Id,
                ChapterId = def.Chapter,
                Title = texts.Get(TextKeys.ChallengeName(def.Id)),
                Description = texts.Get(TextKeys.ChallengeDescription(def.Id)),
                Medal = medal,
                MedalName = hasMedal ? MedalName(medal, texts) : string.Empty,
                MedalNote = hasMedal ? MedalNote(record, texts) : string.Empty,
                Hidden = engine.IsHidden(def.Id),
                Value = ValueOf(def, current),
                IsPercent = Metric.IsPercent(def.Metric),
                ProgressText = string.Empty,
                Tiers = new TierRow[3]
            };

            for (int i = 0; i < 3; i++)
            {
                MedalLevel level = (MedalLevel)(i + 1);
                Tier tier = def.TierFor(level);
                ChallengeProgress progress = engine.Progress(def.Id, level);

                var tierRow = new TierRow
                {
                    Level = level,
                    Goal = tier.Goal,
                    Hold = tier.Hold,
                    GoalOfEach = def.Metric == Metric.LandWaterLines,
                    BeforeYear = tier.BeforeYear,
                    Counter = progress.Counter,
                    MonthsLeft = progress.MonthsLeft
                };

                if (def.Kind == ChallengeKind.Comeback)
                {
                    tierRow.IsComeback = true;
                    if (level == MedalLevel.Silver) tierRow.Within = def.Comeback.SilverWithin;
                    if (level == MedalLevel.Gold) tierRow.Within = def.Comeback.GoldWithin;
                }

                if (medal >= level) tierRow.Status = TierStatus.Won;
                else if (engine.IsOutOfReach(def.Id, level, now)) tierRow.Status = TierStatus.YearPassed;
                else tierRow.Status = TierStatus.InProgress;

                row.Tiers[i] = tierRow;
            }

            TierRow next = row.Tiers.FirstOrDefault(t => t.Status == TierStatus.InProgress);
            bool needsPopulation = !row.Hidden && next != null && NeedsPopulation(def, current, next);
            if (next != null)
            {
                row.NextLevel = next.Level;
                // A one-month hold has no progress to show. A city too small for the challenge shows the residents instead.
                if (next.Hold > 1 && !needsPopulation) row.ProgressText = texts.Get(TextKeys.ProgressMonths, Math.Min(next.Counter, next.Hold), next.Hold);
            }

            row.StatusText = StatusOf(row, medal, needsPopulation, def.MinPopulation, texts);
            if (def.Kind == ChallengeKind.Comeback) ComebackStatus(row, def, state, now, texts);
            return row;
        }

        /// <summary>
        /// The comeback line (1.7), one of three: no crisis; a crisis (its month, and the recovery count of the end run);
        /// or a medal won and no crisis now. A hidden comeback keeps its "no data" text.
        /// </summary>
        public static void ComebackStatus(ChallengeRow row, ChallengeDefinition def, CityState state, int now, TextTable texts)
        {
            if (row.Hidden || def.Comeback == null) return;
            ComebackState run;
            bool crisis = state.Comebacks.TryGetValue(def.Id, out run) && run.Since >= 0;
            if (crisis)
            {
                row.StatusText = texts.Get(TextKeys.ComebackMonth, now - run.Since + 1);
                row.ProgressText = run.Good > 0
                    ? texts.Get(TextKeys.ComebackRecovering, Math.Min(run.Good, def.Comeback.Hold), def.Comeback.Hold)
                    : string.Empty;
                // The three medals share one count in a crisis, so the bar of the next medal always has its months.
                // Gold already won: nothing more to count.
                row.NextLevel = row.Medal == MedalLevel.Gold ? (MedalLevel?)null : MedalLevel.Bronze;
                return;
            }
            bool won = run != null && run.Done.Count > 0;
            row.NextLevel = null;
            row.ProgressText = string.Empty;
            if (row.Medal == MedalLevel.Gold) row.StatusText = texts.Get(TextKeys.StatusGold);
            else row.StatusText = won ? texts.Get(TextKeys.ComebackAgain) : texts.Get(TextKeys.ComebackNone);
        }

        private static string StatusOf(ChallengeRow row, MedalLevel medal, bool needsPopulation, int minPopulation, TextTable texts)
        {
            if (row.Hidden) return texts.Get(TextKeys.StatusNoData);
            if (medal == MedalLevel.Gold) return texts.Get(TextKeys.StatusGold);
            if (!row.NextLevel.HasValue)
            {
                // A medal is held but the higher ones are out of reach by year.
                if (medal == MedalLevel.None) return texts.Get(TextKeys.StatusYearPassed);
                return texts.Get(TextKeys.StatusMedalYearPassed, MedalName(medal, texts));
            }
            if (needsPopulation) return texts.Get(TextKeys.StatusNeedsPopulation, minPopulation.ToString("N0", CultureInfo.CurrentCulture));
            return texts.Get(TextKeys.StatusInProgress);
        }

        /// <summary>
        /// True when the goal of the next tier is already met, but the city has fewer residents than the challenge needs.
        /// The row then shows the residents needed instead of the months of the hold.
        /// </summary>
        private static bool NeedsPopulation(ChallengeDefinition def, CitySample current, TierRow next)
        {
            return current != null && current.Population < def.MinPopulation && next.Counter >= next.Hold;
        }

        private static double? ValueOf(ChallengeDefinition def, CitySample current)
        {
            double value;
            if (current == null || !current.Values.TryGetValue(def.Metric, out value) || double.IsNaN(value)) return null;
            return value;
        }

        private static string MedalName(MedalLevel level, TextTable texts)
        {
            switch (level)
            {
                case MedalLevel.Gold: return texts.Get(TextKeys.MedalGold);
                case MedalLevel.Silver: return texts.Get(TextKeys.MedalSilver);
                default: return texts.Get(TextKeys.MedalBronze);
            }
        }

        private static string MedalNote(MedalRecord record, TextTable texts)
        {
            string note = texts.Get(TextKeys.MedalWonIn, record.Month / 12);
            if (record.WithHelp) note += " " + texts.Get(TextKeys.MedalWithHelp);
            return note;
        }
    }
}
