using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Yearly
{
    /// <summary>A title and its sentence.</summary>
    public sealed record PaperLine(string Title, string Body);

    /// <summary>One row of "the year in numbers". Mood: 1 better, -1 worse, 0 a small change or no judgement.</summary>
    public sealed record PaperRow(string Name, string Start, string End, string Change, int Mood);

    /// <summary>The paper in words, ready for the window.</summary>
    public sealed record Paper
    {
        public string Name { get; init; }
        public string Headline { get; init; }
        public string Lead { get; init; }
        public IReadOnlyList<PaperLine> Events { get; init; }
        /// <summary>2.7.0: the news of other mods, in their own box after "What happened". Empty when there are none.</summary>
        public IReadOnlyList<PaperLine> Others { get; init; } = Array.Empty<PaperLine>();
        public IReadOnlyList<PaperLine> Good { get; init; }
        public IReadOnlyList<PaperLine> Bad { get; init; }
        public IReadOnlyList<PaperRow> Rows { get; init; }

        /// <summary>The mean balance and where the numbers come from.</summary>
        public string Note { get; init; }
        public bool HasResidents { get; init; }
    }

    /// <summary>The text keys of the paper.</summary>
    public static class PaperKeys
    {
        private const string P = "cityadvisor.paper.";
        public const string Button = P + "button";
        public const string NameOf = P + "name";
        public const string NamePlain = P + "namePlain";
        public const string City = P + "city";
        public const string Edition = P + "edition";
        public const string TabFront = P + "tabFront";
        public const string TabNumbers = P + "tabNumbers";
        public const string OutTitle = P + "outTitle";
        public const string Read = P + "read";
        public const string FirstProblem = P + "firstProblem";
        public const string Setting = P + "setting";
        public const string Happened = P + "happened";
        public const string Best = P + "best";
        public const string Concern = P + "concern";
        public const string NoBest = P + "noBest";
        public const string NoConcern = P + "noConcern";
        public const string NoEvents = P + "noEvents";
        /// <summary>2.7.0: the title of the box of the news of other mods.</summary>
        public const string Others = P + "others";
        public const string None = P + "none";
        public const string Month = P + "month";
        public const string YearStart = P + "yearStart";
        public const string YearEnd = P + "yearEnd";
        public const string Change = P + "change";
        public const string Cash = P + "cash";
        public const string MeanFlow = P + "meanFlow";
        public const string Source = P + "source";
        public const string NoMoney = P + "noMoney";
        public const string HeadAnniversary = P + "head.anniversary";
        public const string HeadStar = P + "head.star";
        public const string HeadBankrupt = P + "head.bankrupt";
        public const string HeadMark = P + "head.mark";
        public const string HeadMore = P + "head.more";
        public const string HeadFewer = P + "head.fewer";
        public const string HeadFirst = P + "head.first";
        public const string HeadDebtPaid = P + "head.debtPaid";
        public const string HeadQuiet = P + "head.quiet";
        public const string LeadMore = P + "lead.more";
        public const string LeadFewer = P + "lead.fewer";
        public const string LeadSame = P + "lead.same";
        public const string Moves = P + "moves";
        public const string BalanceTitle = P + "balance.title";
        public const string BalanceBody = P + "balance.body";
        public const string ServiceTitle = P + "service.title";
        public const string ChecksProblem = P + "checks.problem";
        public const string ChecksCritical = P + "checks.critical";
        public const string EventAnniversary = P + "event.anniversary";
        public const string EventStar = P + "event.star";
        public const string EventMark = P + "event.mark";
        public const string EventFirst = P + "event.first";
        public const string EventNew = P + "event.new";
        public const string EventNewMany = P + "event.new.many";
        public const string EventExpanded = P + "event.expanded";
        public const string EventExpandedMany = P + "event.expanded.many";
        public const string EventRemoved = P + "event.removed";
        public const string EventRemovedMany = P + "event.removed.many";
        public const string EventLine = P + "event.line";
        public const string EventFerry = P + "event.ferry";

        /// <summary>2.5.1: a new cable car line.</summary>
        public const string EventCable = P + "event.cable";

        /// <summary>2.5.1: a new line of a kind this version does not know.</summary>
        public const string EventOtherLine = P + "event.otherLine";
        public const string EventDebtPaid = P + "event.debtPaid";
        public const string EventBlack = P + "event.black";
        public const string EventBankrupt = P + "event.bankrupt";
        public const string EventRecord = P + "event.record";

        private static readonly string[] TopicNames = { "education", "health", "qol", "air", "traffic", "power", "water", "unemployment", "debt" };

        public static string TopicName(YearTopic t) => P + "topic." + TopicNames[(int)t];
        public static string TopicGood(YearTopic t) => TopicName(t) + ".good";
        public static string TopicBad(YearTopic t) => TopicName(t) + ".bad";

        /// <summary>Every key of the paper, for the tests of the language files.</summary>
        public static IEnumerable<string> Keys => typeof(PaperKeys).GetFields().Where(f => f.IsLiteral && f.IsPublic).Select(f => (string)f.GetRawConstantValue())
            .Concat(Enum.GetValues(typeof(YearTopic)).Cast<YearTopic>().SelectMany(t => new[] { TopicName(t), TopicGood(t), TopicBad(t) }));
    }

    /// <summary>Writes the paper from the facts of an edition. Every sentence is whole in each language: no parts are joined. Pure logic.</summary>
    public sealed class PaperTexts
    {
        private readonly TextFormatter text;
        private readonly Func<float, string> money;
        private readonly Func<int, string> buildingName;

        /// <param name="money">Writes an amount as the game does.</param>
        /// <param name="buildingName">The game's name of a service type.</param>
        public PaperTexts(TextFormatter text, Func<float, string> money, Func<int, string> buildingName)
        {
            this.text = text;
            this.money = money;
            this.buildingName = buildingName;
        }

        public string PaperName(string city) => string.IsNullOrWhiteSpace(city) ? text.Get(PaperKeys.NamePlain) : text.Get(PaperKeys.NameOf, city);

        public Paper Write(YearEdition e, string city)
        {
            PaperPlan plan = YearEditor.Plan(e);
            bool residents = e.ResidentsStart.HasValue && e.ResidentsEnd.HasValue;
            return new Paper
            {
                Name = PaperName(city),
                Headline = HeadlineOf(plan, string.IsNullOrWhiteSpace(city) ? text.Get(PaperKeys.City) : city),
                Lead = LeadOf(e, plan, residents),
                Events = plan.Events.Select(x => new PaperLine(text.Get(PaperKeys.Month, MonthOf(e, x.First)), EventText(x))).ToList(),
                Others = plan.Others.Select(x => new PaperLine(text.Get(PaperKeys.Month, MonthOf(e, x.First)), EventText(x))).ToList(),
                Good = plan.Good.Select(i => ItemText(e, i)).ToList(),
                Bad = plan.Bad.Select(i => ItemText(e, i)).ToList(),
                Rows = Rows(e, residents),
                Note = Note(e, residents),
                HasResidents = residents,
            };
        }

        /// <summary>1 to 12.</summary>
        private static int MonthOf(YearEdition e, CityEvent x) => Math.Max(1, Math.Min(12, x.Month - e.StartMonth));

        private string HeadlineOf(PaperPlan plan, string city)
        {
            switch (plan.Headline)
            {
                case Headline.Bankrupt: return text.Get(PaperKeys.HeadBankrupt, city);
                case Headline.MoreResidents: return text.Get(PaperKeys.HeadMore, city);
                case Headline.FewerResidents: return text.Get(PaperKeys.HeadFewer, city);
                case Headline.Item: return TitleOf(plan.HeadItem);
                case Headline.Quiet: return text.Get(PaperKeys.HeadQuiet, city);
            }

            CityEvent e = plan.HeadEvent;
            switch (e.Kind)
            {
                case CityEventKind.Anniversary: return text.Get(PaperKeys.HeadAnniversary, city, (int)e.Value);
                case CityEventKind.Star: return text.Get(PaperKeys.HeadStar, city, (int)e.Value);
                case CityEventKind.Residents: return text.Get(PaperKeys.HeadMark, city, (int)e.Value);
                case CityEventKind.FirstBuilding: return text.Get(PaperKeys.HeadFirst, city, buildingName(e.Subject));
                case CityEventKind.DebtPaid: return text.Get(PaperKeys.HeadDebtPaid, city);
                default: return e.Text ?? text.Get(PaperKeys.HeadQuiet, city);
            }
        }

        private string LeadOf(YearEdition e, PaperPlan plan, bool residents)
        {
            var parts = new List<string>();
            if (residents)
            {
                int now = (int)e.ResidentsEnd.Value;
                int change = now - (int)e.ResidentsStart.Value;
                parts.Add(change > 0 ? text.Get(PaperKeys.LeadMore, now, change) : change < 0 ? text.Get(PaperKeys.LeadFewer, now, -change) : text.Get(PaperKeys.LeadSame, now));
            }
            if (plan.HeadItem != null)
            {
                parts.Add(BodyOf(e, plan.HeadItem));
            }
            return string.Join(" ", parts);
        }

        private PaperLine ItemText(YearEdition e, PaperItem i) => new(TitleOf(i), BodyOf(e, i));

        private string TitleOf(PaperItem i) =>
            i.Balance ? text.Get(PaperKeys.BalanceTitle)
            : i.Service.HasValue ? text.Get(PaperKeys.ServiceTitle, text.Get(ProblemKeys.CategoryName(i.Service.Value)))
            : text.Get(i.Good ? PaperKeys.TopicGood(i.Value.Topic) : PaperKeys.TopicBad(i.Value.Topic));

        private string BodyOf(YearEdition e, PaperItem i)
        {
            if (i.Balance)
            {
                return text.Get(PaperKeys.BalanceBody, i.BadChecks, e.FlowMonths);
            }
            string checks = i.BadChecks > 0 ? text.Get(i.Critical ? PaperKeys.ChecksCritical : PaperKeys.ChecksProblem, i.BadChecks, e.Checks) : null;
            string moves = i.Value != null ? text.Get(PaperKeys.Moves, Score(i.Value.Topic, i.Value.Start), Score(i.Value.Topic, i.Value.End)) : null;
            return moves == null ? checks : checks == null ? moves : moves + " " + checks;
        }

        private string EventText(PaperEvent x)
        {
            CityEvent e = x.First;
            bool many = x.Count > 1;
            switch (e.Kind)
            {
                case CityEventKind.Star: return text.Get(PaperKeys.EventStar, (int)e.Value);
                case CityEventKind.Anniversary: return text.Get(PaperKeys.EventAnniversary, (int)e.Value);
                case CityEventKind.Residents: return text.Get(PaperKeys.EventMark, (int)e.Value);
                case CityEventKind.FirstBuilding: return text.Get(PaperKeys.EventFirst, buildingName(e.Subject));
                case CityEventKind.NewBuilding: return text.Get(many ? PaperKeys.EventNewMany : PaperKeys.EventNew, buildingName(e.Subject), x.Count);
                case CityEventKind.Expanded: return text.Get(many ? PaperKeys.EventExpandedMany : PaperKeys.EventExpanded, buildingName(e.Subject), x.Count);
                case CityEventKind.Removed: return text.Get(many ? PaperKeys.EventRemovedMany : PaperKeys.EventRemoved, buildingName(e.Subject), x.Count);
                case CityEventKind.NewLine: return text.Get(PaperKeys.EventLine, e.Subject.ToString());
                case CityEventKind.NewFerry: return text.Get(PaperKeys.EventFerry, e.Text ?? e.Subject.ToString());
                case CityEventKind.NewCableCar: return text.Get(PaperKeys.EventCable, e.Text ?? e.Subject.ToString());
                case CityEventKind.NewOtherLine: return text.Get(PaperKeys.EventOtherLine, e.Text ?? e.Subject.ToString());
                case CityEventKind.DebtPaid: return text.Get(PaperKeys.EventDebtPaid);
                case CityEventKind.BackInBlack: return text.Get(PaperKeys.EventBlack);
                case CityEventKind.Bankrupt: return text.Get(PaperKeys.EventBankrupt);
                case CityEventKind.Record: return text.Get(PaperKeys.EventRecord, text.Get(PaperKeys.TopicName((YearTopic)e.Subject)), Score((YearTopic)e.Subject, e.Value));
                default: return e.Text ?? string.Empty;
            }
        }

        private List<PaperRow> Rows(YearEdition e, bool residents)
        {
            var rows = new List<PaperRow>();
            if (residents)
            {
                double percent = YearEditor.ResidentsPercent(e) ?? 0.0;
                rows.Add(new PaperRow(text.Get(TextKeys.ChartResidents), Whole(e.ResidentsStart.Value), Whole(e.ResidentsEnd.Value),
                    Signed(percent, "0.0") + "%", Math.Abs(percent) < 5.0 ? 0 : percent > 0.0 ? 1 : -1));
            }
            if (e.CashStart.HasValue && e.CashEnd.HasValue)
            {
                // No judgement: the cash also goes down when the player builds.
                rows.Add(new PaperRow(text.Get(PaperKeys.Cash), money((float)e.CashStart.Value), money((float)e.CashEnd.Value), SignedMoney(e.CashEnd.Value - e.CashStart.Value), 0));
            }
            foreach (YearValue v in e.Values)
            {
                bool percent = YearEditor.LowIsGood(v.Topic);
                double change = percent ? Math.Round(v.End, 1) - Math.Round(v.Start, 1) : Math.Round(v.End) - Math.Round(v.Start);
                rows.Add(new PaperRow(text.Get(PaperKeys.TopicName(v.Topic)), Score(v.Topic, v.Start), Score(v.Topic, v.End), Signed(change, percent ? "0.0" : "0"),
                    YearEditor.VerdictOf(v)));
            }
            // 2.7.0: the figures of other mods. Only the value: no start and no end. Colour only for a figure that is good.
            foreach (CityAdvisor.src.Core.Outside.OutsideYearRow r in e.OtherRows)
            {
                string value = r.Unit == "money" ? money((float)r.Value) : Whole(r.Value);
                rows.Add(new PaperRow(r.Name, string.Empty, string.Empty, value, r.Good ? 1 : 0));
            }
            return rows;
        }

        private string Note(YearEdition e, bool residents)
        {
            var parts = new List<string>();
            if (e.MeanFlow.HasValue && e.FlowMonths >= YearEditor.MinChecks)
            {
                parts.Add(text.Get(PaperKeys.MeanFlow, SignedMoney(e.MeanFlow.Value)));
            }
            parts.Add(text.Get(residents ? PaperKeys.Source : PaperKeys.NoMoney));
            return string.Join(" ", parts);
        }

        private string Score(YearTopic topic, double value) =>
            YearEditor.LowIsGood(topic) ? value.ToString("0.0", text.Culture) + "%" : value.ToString("0", text.Culture);

        private string Whole(double value) => value.ToString("N0", text.Culture);

        private string Signed(double value, string format) => (value > 0.0 ? "+" : value < 0.0 ? "−" : string.Empty) + Math.Abs(value).ToString(format, text.Culture);

        private string SignedMoney(double value) => (value > 0.0 ? "+" : value < 0.0 ? "−" : string.Empty) + money((float)Math.Abs(value));
    }
}
