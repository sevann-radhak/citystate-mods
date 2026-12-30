using System;
using System.Collections.Generic;
using System.Linq;

namespace CityChallenges.Core
{
    /// <summary>
    /// The city news for other mods (key "citystate.events.v1", read by City Advisor). Pure code: no game types.
    /// A fact decided at the month change is dated that month M; a choice of the player is M + 1.
    /// A year (of the dated month) has at most one line of each kind:
    /// the highest new mayor level, the last landmark or monument that is complete, the path (once), and one medal line.
    /// Medal lines leave out medals from the saved history and the challenges City Advisor already tells.
    /// </summary>
    public static class NewsRules
    {
        /// <summary>The key on the AppDomain, and the version of the contract.</summary>
        public const string Key = "citystate.events.v1";

        /// <summary>The longest text of one line.</summary>
        public const int MaxTextLength = 120;

        public const int WeightLevel = 3;
        public const int WeightLandmark = 2;
        public const int WeightPath = 2;
        public const int WeightMedal = 1;
        public const int WeightComeback = 2;

        public const string KindLevel = "level";
        public const string KindLandmark = "landmark";
        public const string KindMonument = "monument";
        public const string KindPath = "path";
        public const string KindMedal = "medal";
        private const int MaxLinesPerYear = 4;

        /// <summary>Challenges that City Advisor already tells (its own settlers, star and debt-free lines). Not in the medal line.</summary>
        private static readonly string[] Excluded = { "settlers", "star1", "star2", "star3", "star4", "star5", "debtfree", "debtback", "nodebt" };

        /// <summary>
        /// The lines of the months first to last (both included, dated months). Empty when there is nothing to tell.
        /// A fact after <paramref name="now"/> is not known yet and is left out.
        /// </summary>
        /// <param name="medals">The medals of the city.</param>
        /// <param name="paths">The path state of the city (levels, landmarks and monuments, path).</param>
        /// <param name="wonders">The wonders of the mod. Null gives no landmark or monument lines.</param>
        /// <param name="levels">The mayor levels. Null gives no level lines.</param>
        /// <param name="texts">The texts in the game language.</param>
        /// <param name="now">The current game month (TotalMonths).</param>
        /// <param name="first">The first dated month to return.</param>
        /// <param name="last">The last dated month to return.</param>
        /// <param name="benefitsOn">False when the player turned the benefits off: no money sentence.</param>
        public static List<IDictionary<string, object>> Build(CityState medals, RewardsState paths, WonderCatalog wonders,
            LevelTable levels, TextTable texts, int now, int first, int last, bool benefitsOn = true)
        {
            var result = new List<IDictionary<string, object>>();
            if (medals == null || paths == null || texts == null || now < 0) return result;

            var lines = new List<NewsLine>();
            AddLevelLines(lines, paths, levels, texts, now);
            AddWonderLines(lines, paths, wonders, texts, now, benefitsOn);
            AddPathLine(lines, paths, texts, now);
            AddMedalLines(lines, medals, texts, now);
            AddComebackLines(lines, medals, texts, now);
            KeepYearlyLimit(lines);

            foreach (NewsLine line in lines.Where(l => l.Month >= first && l.Month <= last).OrderBy(l => l.Month))
                result.Add(ToEvent(line));
            return result;
        }

        /// <summary>
        /// 1.7: at most four lines in a year. A year with more loses its medal line first (the one of the kind "medal").
        /// Checked over all the lines, before the months of the window are chosen.
        /// </summary>
        private static void KeepYearlyLimit(List<NewsLine> lines)
        {
            foreach (IGrouping<int, NewsLine> year in lines.GroupBy(l => (l.Month - 1) / 12).ToList())
            {
                if (year.Count() <= MaxLinesPerYear) continue;
                NewsLine medal = year.FirstOrDefault(l => l.Kind == KindMedal);
                if (medal != null) lines.Remove(medal);
            }
        }

        /// <summary>The highest new level of each year: the one line of the kind "level".</summary>
        private static void AddLevelLines(List<NewsLine> lines, RewardsState paths, LevelTable levels, TextTable texts, int now)
        {
            if (levels == null) return;
            var best = new Dictionary<int, NewsLine>();
            foreach (KeyValuePair<int, int> pair in paths.LevelMonths)
            {
                int number = pair.Key;
                int month = pair.Value;
                if (number < 1 || number > levels.Top.Number || month < 0 || month > now) continue;

                int dated = month;
                int year = (dated - 1) / 12;
                NewsLine have;
                if (best.TryGetValue(year, out have) && have.Level >= number) continue;

                string title = texts.Get(TextKeys.LevelTitle(levels.Get(number).Id));
                best[year] = new NewsLine(dated, WeightLevel, KindLevel, number, true,
                    texts.Get(TextKeys.NewsLevel, title));
            }
            lines.AddRange(best.Values);
        }

        /// <summary>The last complete landmark or monument of each year: the one line of its kind.</summary>
        private static void AddWonderLines(List<NewsLine> lines, RewardsState paths, WonderCatalog wonders, TextTable texts, int now, bool benefitsOn)
        {
            if (wonders == null) return;
            var last = new Dictionary<int, NewsLine>();
            foreach (WonderRecord record in paths.Wonders)
            {
                if (record == null || record.StartMonth < 0) continue;
                WonderDefinition def = wonders.Find(record.Id);
                if (def == null) continue;

                // The complete month: the start plus the building months. A monument has none, so it is complete at the start.
                int complete = record.StartMonth + def.BuildMonths;
                if (complete > now) continue;

                int dated = def.BuildMonths > 0 ? complete : complete + 1;
                int year = (dated - 1) / 12;
                NewsLine have;
                if (last.TryGetValue(year, out have) && have.Month >= dated) continue;

                // The second sentence (the money) only when the wonder gives money.
                bool gives = benefitsOn && (def.IsLandmark ? def.PathPoint > 0 : def.IncomeShare > 0);
                string name = texts.Get(TextKeys.WonderName(def.Id));
                string text = texts.Get(gives ? TextKeys.NewsComplete : TextKeys.NewsCompleteOnly, name);
                last[year] = new NewsLine(dated, WeightLandmark, def.IsLandmark ? KindLandmark : KindMonument, 0, false, text);
            }
            lines.AddRange(last.Values);
        }

        /// <summary>The chosen path, once: the month of the choice.</summary>
        private static void AddPathLine(List<NewsLine> lines, RewardsState paths, TextTable texts, int now)
        {
            if (paths.Path == null || !PathIds.IsKnown(paths.Path)) return;
            if (paths.PathMonth < 0 || paths.PathMonth > now) return;

            string name = texts.Get(TextKeys.PathName(paths.Path));
            lines.Add(new NewsLine(paths.PathMonth + 1, WeightPath, KindPath, 0, false, texts.Get(TextKeys.NewsPath, name)));
        }

        /// <summary>
        /// The last comeback of each year: one line, dated the month of its medal (1.7). The debt comeback is left out:
        /// City Advisor tells that one itself. A run without a medal month (an older save) has no line.
        /// </summary>
        private static void AddComebackLines(List<NewsLine> lines, CityState medals, TextTable texts, int now)
        {
            var last = new Dictionary<int, NewsLine>();
            foreach (KeyValuePair<string, ComebackState> pair in medals.Comebacks)
            {
                if (pair.Key == "debtback") continue;
                foreach (ComebackDone run in pair.Value.Done)
                {
                    int dated = run.MedalMonth;
                    if (dated < 0 || dated > now) continue;

                    int year = (dated - 1) / 12;
                    NewsLine have;
                    if (last.TryGetValue(year, out have) && have.Month >= dated) continue;

                    string name = texts.Get(TextKeys.ChallengeName(pair.Key));
                    string text = texts.Get(TextKeys.NewsComeback, name, run.To - run.From);
                    last[year] = new NewsLine(dated, WeightComeback, "other", 0, false, text);
                }
            }
            lines.AddRange(last.Values);
        }

        /// <summary>
        /// One medal line for each year. Per challenge and year, the highest level reached in that year counts, and only
        /// when it was not from the saved history. The line's month is the last counted medal of the year.
        /// </summary>
        private static void AddMedalLines(List<NewsLine> lines, CityState medals, TextTable texts, int now)
        {
            var tally = new Dictionary<int, Tally>();
            foreach (MedalRecord record in medals.Medals.Values)
            {
                if (record == null || Array.IndexOf(Excluded, record.ChallengeId) >= 0) continue;

                var best = new Dictionary<int, KeyValuePair<MedalLevel, int>>();
                foreach (KeyValuePair<MedalLevel, MedalStep> pair in record.Steps)
                {
                    MedalStep step = pair.Value;
                    if (step.FromHistory || step.Month < 0 || step.Month > now) continue;

                    int dated = step.Month;
                    int year = (dated - 1) / 12;
                    KeyValuePair<MedalLevel, int> have;
                    if (best.TryGetValue(year, out have) && have.Key >= pair.Key) continue;
                    best[year] = new KeyValuePair<MedalLevel, int>(pair.Key, dated);
                }

                foreach (KeyValuePair<int, KeyValuePair<MedalLevel, int>> pair in best)
                {
                    Tally line;
                    if (!tally.TryGetValue(pair.Key, out line))
                    {
                        line = new Tally();
                        tally[pair.Key] = line;
                    }
                    line.Add(pair.Value.Key, pair.Value.Value);
                }
            }

            foreach (KeyValuePair<int, Tally> pair in tally)
            {
                Tally line = pair.Value;
                if (line.Total == 0) continue;
                string text = texts.Get(TextKeys.NewsMedals, line.Gold, line.Silver, line.Bronze);
                lines.Add(new NewsLine(line.LastDated, WeightMedal, KindMedal, (int)line.Best, true, text));
            }
        }

        private static IDictionary<string, object> ToEvent(NewsLine line)
        {
            var entry = new Dictionary<string, object>();
            entry["month"] = line.Month;
            entry["text"] = Clip(line.Text);
            entry["weight"] = line.Weight;
            entry["kind"] = line.Kind;
            if (line.HasLevel) entry["level"] = line.Level;
            return entry;
        }

        /// <summary>A text of at most <see cref="MaxTextLength"/> characters. A longer one ends with "...".</summary>
        public static string Clip(string text)
        {
            if (text == null) return string.Empty;
            if (text.Length <= MaxTextLength) return text;
            return text.Substring(0, MaxTextLength - 3) + "...";
        }

        /// <summary>The medals of one year, counted per level. Best is the highest level counted.</summary>
        private sealed class Tally
        {
            public int Gold;
            public int Silver;
            public int Bronze;
            public int LastDated;
            public MedalLevel Best;

            public int Total
            {
                get { return Gold + Silver + Bronze; }
            }

            public void Add(MedalLevel level, int dated)
            {
                if (level == MedalLevel.Gold) Gold++;
                else if (level == MedalLevel.Silver) Silver++;
                else if (level == MedalLevel.Bronze) Bronze++;
                else return;

                if (level > Best) Best = level;
                if (dated > LastDated) LastDated = dated;
            }
        }

        /// <summary>One line before it is written as an event.</summary>
        private sealed class NewsLine
        {
            public NewsLine(int month, int weight, string kind, int level, bool hasLevel, string text)
            {
                Month = month;
                Weight = weight;
                Kind = kind;
                Level = level;
                HasLevel = hasLevel;
                Text = text;
            }

            /// <summary>The dated month of the fact (see the class comment).</summary>
            public int Month { get; }
            public int Weight { get; }
            public string Kind { get; }
            public int Level { get; }
            public bool HasLevel { get; }
            public string Text { get; }
        }
    }
}
