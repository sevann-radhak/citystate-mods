using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.City;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Yearly
{
    /// <summary>The scores the paper compares. The numbers are saved in history.json: add new ones at the end.</summary>
    public enum YearTopic
    {
        Education = 0,
        Health = 1,
        QualityOfLife = 2,
        CleanAir = 3,
        Traffic = 4,
        Power = 5,
        Water = 6,
        Unemployment = 7,
        Debt = 8,
    }

    /// <summary>One score at the start and at the end of the year.</summary>
    public sealed record YearValue(YearTopic Topic, double Start, double End);

    /// <summary>
    /// The facts of one year of the city. Numbers only: the paper is written from them each time it opens (YearEditor), so it follows
    /// the language and the same edition always says the same.
    /// </summary>
    public sealed class YearEdition
    {
        /// <summary>The year, from 0: World.totalMonths / 12.</summary>
        public int Year { get; init; }
        public int StartMonth => Year * 12;
        public int EndMonth => StartMonth + 12;

        public IReadOnlyList<YearValue> Values { get; init; } = Array.Empty<YearValue>();

        /// <summary>13 points, from the start to the end of the year. Null for a month without a sample.</summary>
        public double?[] Residents { get; init; } = new double?[CityCharts.Points];
        public double? CashStart { get; init; }
        public double? CashEnd { get; init; }

        /// <summary>The mean of the monthly balances, how many there are, and how many are below zero.</summary>
        public double? MeanFlow { get; init; }
        public int FlowMonths { get; init; }
        public int RedMonths { get; init; }

        /// <summary>The monthly checks with levels, and how many had a problem or a critical one, by Category.</summary>
        public int Checks { get; init; }
        public IReadOnlyList<int> ProblemChecks { get; init; } = new int[8];
        public IReadOnlyList<int> CriticalChecks { get; init; } = new int[8];

        public bool Bankrupt { get; init; }
        public IReadOnlyList<CityEvent> Events { get; init; } = Array.Empty<CityEvent>();

        /// <summary>2.7.0: the year figures of other mods (OutsideYear.Read) for this year. Empty for a city without them.</summary>
        public IReadOnlyList<CityAdvisor.src.Core.Outside.OutsideYearRow> OtherRows { get; init; } = Array.Empty<CityAdvisor.src.Core.Outside.OutsideYearRow>();

        /// <summary>The player opened it.</summary>
        public bool Read { get; set; }

        public double? ResidentsStart => Residents[0];
        public double? ResidentsEnd => Residents[Residents.Length - 1];
    }

    /// <summary>What the game's own history says about one year. Null values were not read.</summary>
    public sealed record GameYear
    {
        /// <summary>13 values of each score, from the start to the end of the year.</summary>
        public IReadOnlyDictionary<YearTopic, double?[]> Scores { get; init; } = new Dictionary<YearTopic, double?[]>();

        /// <summary>13 values of the stars, 0 to 5, as the game wrote them (one month late).</summary>
        public int?[] Stars { get; init; } = new int?[CityCharts.Points];

        /// <summary>The best value of a score in all the months before the year. Only for a city with 24 months or more before it.</summary>
        public IReadOnlyDictionary<YearTopic, double> BestBefore { get; init; } = new Dictionary<YearTopic, double>();

        public bool Cheated { get; init; }
    }

    /// <summary>The editions of the city, oldest first. At most <see cref="Max"/>. Saved with the city.</summary>
    public sealed class YearArchive
    {
        public const int Max = 10;

        private readonly List<YearEdition> editions = new();

        public IReadOnlyList<YearEdition> Editions => editions;
        public YearEdition Latest => editions.Count > 0 ? editions[editions.Count - 1] : null;

        public void Clear() => editions.Clear();

        /// <summary>The year whose edition is missing now, or null. The year that runs has none yet.</summary>
        public int? Due(int month)
        {
            int year = (month / 12) - 1;
            return month < 12 || editions.Any(e => e.Year == year) ? null : year;
        }

        public void Add(YearEdition edition)
        {
            editions.RemoveAll(e => e.Year == edition.Year);
            editions.Add(edition);
            editions.Sort((a, b) => a.Year.CompareTo(b.Year));
            if (editions.Count > Max)
            {
                editions.RemoveRange(0, editions.Count - Max);
            }
        }
    }

    /// <summary>The worst level of each service in one check. Pure logic.</summary>
    public static class ServiceLevels
    {
        /// <summary>By Category: 0 to 4 (Severity). A card of the whole city, not of one service, does not count.</summary>
        public static IReadOnlyList<int> Of(IEnumerable<Advice> cards)
        {
            var levels = new int[8];
            foreach (Advice card in cards ?? Enumerable.Empty<Advice>())
            {
                int c = (int)card.Category;
                if (!card.AnyCategory && !card.IsCityProblem && c >= 0 && c < levels.Length)
                {
                    levels[c] = Math.Max(levels[c], (int)card.Severity);
                }
            }
            return levels;
        }
    }

    /// <summary>Makes an edition from the game's history, the monthly samples and the events. Pure logic.</summary>
    public static class YearBuilder
    {
        /// <summary>With fewer scores than this there is no edition.</summary>
        public const int MinValues = 3;

        /// <summary>A best value must be this much above the old one to be a record.</summary>
        public const double RecordStep = 1.0;

        public static YearEdition Build(int year, GameYear game, IReadOnlyList<CitySample> samples, IEnumerable<CityEvent> events, bool bankrupt,
            IEnumerable<CityAdvisor.src.Core.Outside.OutsideYearRow> other = null)
        {
            if (year < 0 || game == null)
            {
                return null;
            }

            var values = new List<YearValue>();
            foreach (YearTopic topic in Enum.GetValues(typeof(YearTopic)))
            {
                if (game.Scores.TryGetValue(topic, out double?[] score) && score != null && score.Length == CityCharts.Points)
                {
                    // A city in its first year can have no value in month 0: the second one is its start.
                    double? start = score[0] ?? (year == 0 ? score[1] : null);
                    double? end = score[CityCharts.Points - 1];
                    if (Usable(topic, start) && Usable(topic, end))
                    {
                        values.Add(new YearValue(topic, start.Value, end.Value));
                    }
                }
            }
            if (values.Count < MinValues)
            {
                return null;
            }

            int first = year * 12;
            int last = first + 12;
            Dictionary<int, CitySample> months = ByMonth(samples);
            var residents = new double?[CityCharts.Points];
            for (int i = 0; i < residents.Length; i++)
            {
                residents[i] = months.TryGetValue(first + i, out CitySample s) ? s.Population : null;
            }
            List<CitySample> inYear = months.Where(m => m.Key > first && m.Key <= last).Select(m => m.Value).ToList();
            List<CitySample> levels = inYear.Where(s => s.Levels != null).ToList();
            var problems = new int[8];
            var critical = new int[8];
            foreach (CitySample s in levels)
            {
                for (int c = 0; c < problems.Length && c < s.Levels.Count; c++)
                {
                    problems[c] += s.Levels[c] >= 3 ? 1 : 0;   // Severity.Warning
                    critical[c] += s.Levels[c] >= 4 ? 1 : 0;   // Severity.Critical
                }
            }

            List<CityEvent> all = (events ?? Enumerable.Empty<CityEvent>()).Where(e => e.Month > first && e.Month <= last).ToList();
            AddGameEvents(all, year, game);
            return new YearEdition
            {
                Year = year,
                Values = values,
                Residents = residents,
                CashStart = months.TryGetValue(first, out CitySample a) ? a.Balance : (double?)null,
                CashEnd = months.TryGetValue(last, out CitySample b) ? b.Balance : (double?)null,
                MeanFlow = inYear.Count > 0 ? inYear.Average(s => s.CashFlow) : (double?)null,
                FlowMonths = inYear.Count,
                RedMonths = inYear.Count(s => s.CashFlow < 0.0),
                Checks = levels.Count,
                ProblemChecks = problems,
                CriticalChecks = critical,
                Bankrupt = bankrupt,
                Events = all.OrderBy(e => e.Month).ToList(),
                OtherRows = (other ?? Enumerable.Empty<CityAdvisor.src.Core.Outside.OutsideYearRow>()).ToList(),
            };
        }

        /// <summary>The events that the game's history tells, also for the years before the mod.</summary>
        private static void AddGameEvents(List<CityEvent> all, int year, GameYear game)
        {
            int first = year * 12;
            int age = year + 1;
            if (age == 10 || age == 25 || age == 75 || age % 50 == 0)
            {
                all.Add(new CityEvent(first + 12, CityEventKind.Anniversary, 0, age));
            }

            for (int i = 1; !game.Cheated && i < game.Stars.Length; i++)
            {
                // The game writes a star one month late: the star of month i is in the entry of month i + 1.
                if (game.Stars[i] is int now && game.Stars[i - 1] is int before && now > before)
                {
                    all.Add(new CityEvent(first + Math.Max(1, i - 1), CityEventKind.Star, 0, now));
                }
            }

            foreach (KeyValuePair<YearTopic, double> best in game.BestBefore)
            {
                if (!game.Scores.TryGetValue(best.Key, out double?[] score) || score == null)
                {
                    continue;
                }
                int at = -1;
                for (int i = 1; i < score.Length; i++)
                {
                    if (score[i].HasValue && (at < 0 || score[i].Value > score[at].Value))
                    {
                        at = i;
                    }
                }
                if (at > 0 && score[at].Value >= best.Value + RecordStep)
                {
                    all.Add(new CityEvent(first + at, CityEventKind.Record, (int)best.Key, score[at].Value));
                }
            }
        }

        /// <summary>For the unemployment and the debt, 0 in the game's history can mean "not written".</summary>
        private static bool Usable(YearTopic topic, double? value) =>
            value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value)
            && (value.Value > 0.0 || (topic != YearTopic.Unemployment && topic != YearTopic.Debt));

        /// <summary>The samples by game month. One from before 2.1.0 has no month: it is the month before the next one.</summary>
        private static Dictionary<int, CitySample> ByMonth(IReadOnlyList<CitySample> samples)
        {
            var result = new Dictionary<int, CitySample>();
            int? next = null;
            for (int i = (samples?.Count ?? 0) - 1; i >= 0; i--)
            {
                int? month = samples[i].Month ?? next - 1;
                if (month.HasValue)
                {
                    result[month.Value] = samples[i];
                }
                next = month;
            }
            return result;
        }
    }
}
