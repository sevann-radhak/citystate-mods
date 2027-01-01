using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Outside;
using CityAdvisor.src.Core.Transit;

namespace CityAdvisor.src.Core.City
{
    /// <summary>One line of the achievements card. <paramref name="At"/> is the place a click goes to, or null: such a line is not a button.</summary>
    public sealed record AchievementLine(string Text, MapPoint? At);

    /// <summary>2.7.0: the "City achievements" card: its title, its lines and its help line.</summary>
    public sealed record AchievementsPanel(string Title, IReadOnlyList<AchievementLine> Lines, string Help);

    /// <summary>
    /// 2.7.0 C2: builds the achievements card from the status rows of another mod (City Challenges). Pure: the texts come from
    /// <paramref name="text"/> (a key and its arguments) and the money from <paramref name="money"/>. Each row id counts once. No mod row,
    /// or no lines: no card. A row that is not built has no place. Only the rows the card needs are read.
    /// </summary>
    public static class AchievementsCard
    {
        public const string TitleKey = "cityadvisor.achievements.title";
        public const string LevelKey = "cityadvisor.achievements.level";
        public const string MoneyKey = "cityadvisor.achievements.money";
        public const string BuildingKey = "cityadvisor.achievements.building";
        public const string BuildingPlainKey = "cityadvisor.achievements.buildingPlain";
        public const string MonumentsKey = "cityadvisor.achievements.monuments";
        public const string LandmarksKey = "cityadvisor.achievements.landmarks";
        public const string HelpKey = "cityadvisor.achievements.help";

        public static AchievementsPanel Build(IReadOnlyList<StatusRow> rows, Func<string, object[], string> text, Func<double, string> money)
        {
            if (rows == null || text == null || money == null)
            {
                return null;
            }
            List<StatusRow> unique = rows.GroupBy(r => r.ModId + "|" + r.Id).Select(g => g.First()).ToList();

            // rev 1: each mod's own rows only. The first mod that gives lines is the card.
            foreach (IGrouping<string, StatusRow> group in unique.GroupBy(r => r.ModId))
            {
                List<StatusRow> own = group.ToList();
                StatusRow mod = own.FirstOrDefault(r => r.Kind == "mod");
                if (mod == null)
                {
                    continue;
                }
                List<AchievementLine> lines = LinesOf(own, text, money);
                if (lines.Count > 0)
                {
                    return new AchievementsPanel(mod.Name, lines.Take(MaxLines).ToList(), text(HelpKey, Array.Empty<object>()));
                }
            }
            return null;
        }

        /// <summary>rev 1: at most this many lines on the card.</summary>
        public const int MaxLines = 5;

        private static List<AchievementLine> LinesOf(List<StatusRow> unique, Func<string, object[], string> text, Func<double, string> money)
        {
            var lines = new List<AchievementLine>();

            // 1: the level and the medals, as the other mod words them.
            StatusRow level = unique.FirstOrDefault(r => r.Kind == "level" && r.Level.HasValue);
            StatusRow medal = unique.FirstOrDefault(r => r.Kind == "medal");
            var first = new List<string>();
            if (level != null)
            {
                first.Add(text(LevelKey, new object[] { level.Level.Value, level.Name }));
            }
            if (medal != null)
            {
                first.Add(medal.Name);
            }
            if (first.Count > 0)
            {
                lines.Add(new AchievementLine(string.Join(" · ", first), null));
            }

            // 2: each path: its name, its benefit and its money a month.
            foreach (StatusRow path in unique.Where(r => r.Kind == "path"))
            {
                string head = string.IsNullOrEmpty(path.Benefit) ? path.Name : path.Name + ". " + path.Benefit;
                string line = path.Money.HasValue ? head + " · " + text(MoneyKey, new object[] { money(path.Money.Value) }) : head;
                lines.Add(new AchievementLine(line, null));
            }

            // 3: what is under construction. rev 1: one line for all of them, with a click to the last one with a place. The
            // percentage is never 100 here: a work at 99.6 % is not finished.
            List<StatusRow> building = unique.Where(r => (r.Kind == "monument" || r.Kind == "landmark") && r.State == "building").ToList();
            if (building.Count > 0)
            {
                string joined = string.Join(" · ", building.Select(b => b.Progress.HasValue
                    ? text(BuildingKey, new object[] { b.Name, (int)Math.Min(99, Math.Floor(b.Progress.Value * 100.0)) })
                    : text(BuildingPlainKey, new object[] { b.Name })));
                StatusRow last = building.Where(b => b.At.HasValue).OrderByDescending(b => b.Month ?? int.MinValue).FirstOrDefault();
                lines.Add(new AchievementLine(joined, last?.At));
            }

            // 4 and 5: what is built. One name when there is one; else the count. A click goes to the last one built.
            AddDone(lines, unique, "monument", MonumentsKey, text);
            AddDone(lines, unique, "landmark", LandmarksKey, text);
            return lines;
        }

        /// <summary>
        /// 2.7.0 C5: the name of the fire row "uncovered" (the buildings the fire service does not reach), or null when there is none.
        /// </summary>
        public static string UncoveredFire(IReadOnlyList<StatusRow> rows) =>
            rows?.FirstOrDefault(r => r.Kind == "fire" && r.Id == "uncovered")?.Name;

        private static void AddDone(List<AchievementLine> lines, List<StatusRow> rows, string kind, string key, Func<string, object[], string> text)
        {
            List<StatusRow> done = rows.Where(r => r.Kind == kind && r.State == "done").ToList();
            if (done.Count == 0)
            {
                return;
            }
            string line = done.Count == 1 ? done[0].Name : text(key, new object[] { done.Count });
            StatusRow last = done.Where(r => r.At.HasValue).OrderByDescending(r => r.Month ?? int.MinValue).FirstOrDefault();
            lines.Add(new AchievementLine(line, last?.At));
        }
    }
}
