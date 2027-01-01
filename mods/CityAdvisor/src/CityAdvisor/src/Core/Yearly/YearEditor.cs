using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Yearly
{
    /// <summary>What the headline of the paper is about.</summary>
    public enum Headline
    {
        Event,
        Bankrupt,
        MoreResidents,
        FewerResidents,
        Item,
        Quiet,
    }

    /// <summary>One line of "best" or "concern": a score that moved, a service with problems, or a balance below zero.</summary>
    public sealed record PaperItem
    {
        /// <summary>Null for a service or the balance.</summary>
        public YearValue Value { get; init; }
        public Category? Service { get; init; }
        public bool Balance { get; init; }
        public bool Good { get; init; }
        public double Points { get; init; }

        /// <summary>The checks with problems (or critical ones) of the service of this item. 0: nothing to say.</summary>
        public int BadChecks { get; init; }
        public bool Critical { get; init; }
    }

    /// <summary>Some events told in one line. Count above 1: the same thing more than once.</summary>
    public sealed record PaperEvent(CityEvent First, int Count);

    /// <summary>What the paper shows, without words.</summary>
    public sealed record PaperPlan
    {
        public Headline Headline { get; init; }
        public CityEvent HeadEvent { get; init; }
        public PaperItem HeadItem { get; init; }
        public IReadOnlyList<PaperEvent> Events { get; init; }

        /// <summary>2.7.0: the news of other mods, by weight, at most <see cref="YearEditor.MaxOthers"/>, in month order. Their own box in the paper.</summary>
        public IReadOnlyList<PaperEvent> Others { get; init; } = Array.Empty<PaperEvent>();
        public IReadOnlyList<PaperItem> Good { get; init; }
        public IReadOnlyList<PaperItem> Bad { get; init; }
    }

    /// <summary>The fixed rules that choose what the paper tells. No chance: the same edition gives the same paper. Pure logic.</summary>
    public static class YearEditor
    {
        public const int MaxItems = 3;
        public const int MaxEvents = 6;

        /// <summary>2.7.0: the news of other mods in their own box.</summary>
        public const int MaxOthers = 4;

        /// <summary>Residents: this change, in %, is the headline.</summary>
        public const double ResidentsHeadline = 10.0;

        /// <summary>Checks with levels in the year before the paper talks about them.</summary>
        public const int MinChecks = 6;

        /// <summary>Checks (or months) with a problem that make it worth telling.</summary>
        public const int MinBadMonths = 3;

        /// <summary>The smallest change of a score that is worth telling.</summary>
        public static double StepOf(YearTopic topic)
        {
            switch (topic)
            {
                case YearTopic.Unemployment: return 2.0;
                case YearTopic.Debt: return 8.0;
                default: return 5.0;
            }
        }

        public static bool LowIsGood(YearTopic topic) => topic == YearTopic.Unemployment || topic == YearTopic.Debt;

        /// <summary>1 better, -1 worse, 0 when the change is smaller than <see cref="StepOf"/>.</summary>
        public static int VerdictOf(YearValue v)
        {
            double change = v.End - v.Start;
            return Math.Abs(change) < StepOf(v.Topic) ? 0 : change > 0.0 == LowIsGood(v.Topic) ? -1 : 1;
        }

        public static Category? ServiceOf(YearTopic topic)
        {
            switch (topic)
            {
                case YearTopic.Education: return Category.Education;
                case YearTopic.Health: return Category.Health;
                case YearTopic.Traffic: return Category.Transport;
                case YearTopic.Power: return Category.Energy;
                case YearTopic.Water: return Category.Water;
                default: return null;
            }
        }

        public static PaperPlan Plan(YearEdition e)
        {
            List<PaperItem> items = Items(e);
            List<CityEvent> events = WithoutRepeats(e.Events).ToList();
            (Headline headline, CityEvent headEvent, PaperItem headItem) = HeadlineOf(e, items, events);
            IEnumerable<CityEvent> rest = events.Where(x => !ReferenceEquals(x, headEvent));
            return new PaperPlan
            {
                Headline = headline,
                HeadEvent = headEvent,
                HeadItem = headItem,
                // 2.7.0: the city keeps its six lines; the news of other mods have their own box.
                Events = Grouped(rest.Where(x => x.Kind != CityEventKind.OtherMod)).Take(MaxEvents).OrderBy(x => x.First.Month).ToList(),
                Others = Grouped(rest.Where(x => x.Kind == CityEventKind.OtherMod)).Take(MaxOthers).OrderBy(x => x.First.Month).ToList(),
                Good = items.Where(i => i.Good && !ReferenceEquals(i, headItem)).Take(MaxItems).ToList(),
                Bad = items.Where(i => !i.Good && !ReferenceEquals(i, headItem)).Take(MaxItems).ToList(),
            };
        }

        /// <summary>Everything worth telling, the strongest first. Equal points keep the fixed order.</summary>
        private static List<PaperItem> Items(YearEdition e)
        {
            var items = new List<PaperItem>();
            var told = new HashSet<Category>();
            foreach (YearValue v in e.Values)
            {
                int verdict = VerdictOf(v);
                if (verdict == 0)
                {
                    continue;
                }
                var item = new PaperItem { Value = v, Good = verdict > 0, Points = Math.Abs(v.End - v.Start) / StepOf(v.Topic) };
                if (verdict < 0 && ServiceOf(v.Topic) is Category service && BadChecks(e, service) is (int bad, bool critical))
                {
                    item = item with { BadChecks = bad, Critical = critical };
                    told.Add(service);   // One card for the score and its service
                }
                items.Add(item);
            }
            if (e.RedMonths >= MinBadMonths)
            {
                items.Add(new PaperItem { Balance = true, BadChecks = e.RedMonths, Points = e.RedMonths / (double)MinBadMonths });
            }
            foreach (Category c in Enum.GetValues(typeof(Category)))
            {
                if (!told.Contains(c) && BadChecks(e, c) is (int bad, bool critical))
                {
                    items.Add(new PaperItem { Service = c, BadChecks = bad, Critical = critical, Points = bad / (double)MinBadMonths });
                }
            }
            return items.OrderByDescending(i => i.Points).ToList();   // Stable
        }

        private static (int Bad, bool Critical)? BadChecks(YearEdition e, Category c)
        {
            int i = (int)c;
            if (e.Checks < MinChecks || i >= e.ProblemChecks.Count || i >= e.CriticalChecks.Count)
            {
                return null;
            }
            return e.CriticalChecks[i] >= MinBadMonths ? (e.CriticalChecks[i], true)
                : e.ProblemChecks[i] >= MinBadMonths ? (e.ProblemChecks[i], false) : ((int, bool)?)null;
        }

        /// <summary>
        /// 2.7.0: a news of another mod that repeats one of the city's own news of the same edition is left out. The topic is the mod's
        /// "same": star, residents, debt or line. Other topics are never compared.
        /// </summary>
        public static IEnumerable<CityEvent> WithoutRepeats(IEnumerable<CityEvent> all)
        {
            List<CityEvent> list = all.ToList();
            List<CityEvent> own = list.Where(x => x.Kind != CityEventKind.OtherMod).ToList();
            return list.Where(x => !(x.Kind == CityEventKind.OtherMod && Repeats(x.Same, own)));
        }

        private static bool Repeats(string same, List<CityEvent> own)
        {
            bool Has(params CityEventKind[] kinds) => own.Any(x => kinds.Contains(x.Kind));
            switch (same)
            {
                case "star": return Has(CityEventKind.Star);
                case "residents": return Has(CityEventKind.Residents);
                case "debt": return Has(CityEventKind.DebtPaid);
                case "line": return Has(CityEventKind.NewLine, CityEventKind.NewFerry, CityEventKind.NewCableCar, CityEventKind.NewOtherLine);
                default: return false;
            }
        }

        private static (Headline, CityEvent, PaperItem) HeadlineOf(YearEdition e, List<PaperItem> items, List<CityEvent> events)
        {
            CityEvent Last(CityEventKind kind, Func<CityEvent, bool> when = null) => events.LastOrDefault(x => x.Kind == kind && (when == null || when(x)));

            CityEvent big = Last(CityEventKind.Anniversary, x => x.Value >= 50.0) ?? Last(CityEventKind.Star);
            if (big != null)
            {
                return (Headline.Event, big, null);
            }
            if (e.Bankrupt)
            {
                return (Headline.Bankrupt, Last(CityEventKind.Bankrupt), null);
            }
            double? change = ResidentsPercent(e);
            if (change <= -ResidentsHeadline)
            {
                return (Headline.FewerResidents, null, null);   // Before a round number: the year ended with fewer
            }
            CityEvent good = Last(CityEventKind.Residents, x => x.Value >= 10_000.0) ?? Last(CityEventKind.OtherMod, x => x.Value >= 3.0);
            if (good != null)
            {
                return (Headline.Event, good, null);
            }
            if (change >= ResidentsHeadline)
            {
                return (Headline.MoreResidents, null, null);
            }
            CityEvent next = Last(CityEventKind.FirstBuilding) ?? Last(CityEventKind.DebtPaid);
            if (next != null)
            {
                return (Headline.Event, next, null);
            }
            return items.Count > 0 ? (Headline.Item, null, items[0]) : (Headline.Quiet, null, null);
        }

        /// <summary>The change of the residents in the year, in %. Null without both ends.</summary>
        public static double? ResidentsPercent(YearEdition e) =>
            e.ResidentsStart > 0.0 && e.ResidentsEnd.HasValue ? (e.ResidentsEnd.Value - e.ResidentsStart.Value) / e.ResidentsStart.Value * 100.0 : null;

        /// <summary>The events, the most important first. The same thing more than once is one line.</summary>
        public static IEnumerable<PaperEvent> Grouped(IEnumerable<CityEvent> events)
        {
            return events
                .GroupBy(x => (x.Kind, Key: Groups(x.Kind) ? x.Subject.ToString() : x.Month + "|" + x.Subject + "|" + x.Value + "|" + x.Text))
                .Select(g => new PaperEvent(g.OrderBy(x => x.Month).First(), g.Count()))
                .OrderByDescending(p => WeightOf(p.First));
        }

        private static bool Groups(CityEventKind kind) => kind is CityEventKind.NewBuilding or CityEventKind.Expanded or CityEventKind.Removed;

        private static int WeightOf(CityEvent e)
        {
            switch (e.Kind)
            {
                case CityEventKind.Anniversary: return 100;
                case CityEventKind.Star: return 90;
                case CityEventKind.Bankrupt: return 85;
                case CityEventKind.Residents: return 80;
                case CityEventKind.OtherMod: return 45 + (10 * (int)Math.Max(1.0, Math.Min(3.0, e.Value)));
                case CityEventKind.FirstBuilding: return 70;
                case CityEventKind.DebtPaid: return 60;
                case CityEventKind.Record: return 50;
                case CityEventKind.BackInBlack: return 48;
                case CityEventKind.NewBuilding: return 40;
                case CityEventKind.NewLine:
                case CityEventKind.NewFerry:
                case CityEventKind.NewCableCar:
                case CityEventKind.NewOtherLine: return 35;
                case CityEventKind.Expanded: return 30;
                default: return 20;
            }
        }
    }
}
