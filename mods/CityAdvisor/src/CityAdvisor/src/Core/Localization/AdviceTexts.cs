using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>Texts of the advice cards, built from their keys and arguments. Pure logic, so the tests cover it.</summary>
    public sealed class AdviceTexts
    {
        private const int MaxNames = 3;   // Longer lists of buildings end with "…"

        private readonly TextFormatter text;
        private readonly ProblemTexts problems;
        private readonly Func<CoverageService, string> nameOf;
        private readonly Func<float, string> money;
        private readonly Func<float, string> cents;
        private readonly Func<string, string> gameText;

        /// <param name="text">Formatter with the current language.</param>
        /// <param name="problems">Texts of the building problems, and the building names.</param>
        /// <param name="nameOf">The game's name of a service, e.g. "Elementary School".</param>
        /// <param name="money">The game's money text of a value. Null: the whole number with grouping.</param>
        /// <param name="gameText">The game's text of a localization key (its own language). Null: the key itself.</param>
        public AdviceTexts(TextFormatter text, ProblemTexts problems, Func<CoverageService, string> nameOf, Func<float, string> money = null,
            Func<string, string> gameText = null, Func<float, string> cents = null)
        {
            this.gameText = gameText;
            this.money = money ?? (v => Rounding.Whole(v).ToString("N0", text.Culture));
            this.cents = cents ?? (v => v.ToString("0.00", text.Culture));   // 2.7.0 G: the game's cents when it is given
            this.text = text ?? throw new ArgumentNullException(nameof(text));
            this.problems = problems ?? throw new ArgumentNullException(nameof(problems));
            this.nameOf = nameOf;
        }

        public string Title(Advice advice)
        {
            if (advice.Group != null)
            {
                return problems.Title(advice.Group);
            }

            string title = Get(advice.TitleKey, advice);
            // English: "{1} homes that will move down…" starts with the name of the class, which is written for the middle of a sentence.
            return title.Length > 0 && advice.Id != null && advice.Id.StartsWith(HomeRiskAdvisor.IdPrefix, StringComparison.Ordinal)
                ? char.ToUpper(title[0], text.Culture) + title.Substring(1)
                : title;
        }

        public string Cause(Advice advice)
        {
            return advice.Group != null ? problems.Cause(advice.Group) : Get(advice.CauseKey, advice.CauseArgs ?? advice.Args);
        }

        public string Fix(Advice advice)
        {
            // A relief plan replaces the group's generic fix with the new building to build.
            // 1.3.2 F2: the expansion of a network has its own text, with the building and the numbers of the card.
            bool expand = advice.FixKey == ProblemKeys.NetworkExpand;
            string fix = advice.Group != null && advice.Plan?.Relief == null && !expand ? problems.Fix(advice.Group) : Get(advice.FixKey, advice);
            // Buildings of the service that are off: switch them on first, build after.
            if (advice.FixFirst != null && advice.FixFirst.Count > 0)
            {
                string first = string.Join("\n", advice.FixFirst.Select(Name));
                fix = fix.Length == 0 ? first : first + "\n" + fix;   // 1.6.0 §4.3: a card may have only these lines
            }
            return advice.FixAfter == null || advice.FixAfter.Count == 0 ? fix : fix + "\n" + string.Join("\n", advice.FixAfter.Select(Name));
        }

        /// <summary>
        /// 2.3.0: the text of a step of the bus guide, on the map. Fix: the fix of the card, with its own arguments, through the same path
        /// as the panel. The other steps: {0} the line, {1} the game's bus line list.
        /// </summary>
        public string GuideStep(Transit.GuideText step, Advice card, string busList)
        {
            object[] args = Transit.BusGuide.ArgsOf(card.Guide.LineNumber, busList);
            return step switch
            {
                Transit.GuideText.Fix => Get(card.FixKey, card),
                Transit.GuideText.Lanes => text.Get(TextKeys.GuideLanes, args),
                Transit.GuideText.ToStop => text.Get(TextKeys.GuideToStop, args),
                Transit.GuideText.Drag => text.Get(TextKeys.GuideDrag, args),
                _ => text.Get(TextKeys.GuideDone, args),
            };
        }

        /// <summary>The line that comes before the fix. Empty when there is none.</summary>
        public string Note(Advice advice)
        {
            return advice.NoteKey == null ? string.Empty : Get(advice.NoteKey, advice);
        }

        /// <summary>The "If you do nothing" line: what the problem puts at stake. Empty when the card has none.</summary>
        public string Consequence(Advice advice)
        {
            return advice.ConsequenceKey == null ? string.Empty : Get(advice.ConsequenceKey, advice.ConsequenceArgs ?? advice.Args);
        }

        /// <summary>
        /// The money of a card that spends: price and how it is paid, the monthly cost with the balance before and after, and
        /// the months the cash lasts when the balance turns negative. Empty when the card spends nothing.
        /// </summary>
        public string Money(Advice advice)
        {
            SpendCheck s = advice.Spend;
            if (s == null)
            {
                return string.Empty;
            }

            var parts = new List<string>();
            PaymentCheck pay = s.Pay;
            if (pay != null)
            {
                switch (pay.Verdict)
                {
                    case PayVerdict.Cash:
                        parts.Add(text.Get(TextKeys.MoneyCash, money((float)pay.Price)));
                        break;
                    case PayVerdict.Loan:
                        parts.Add(text.Get(TextKeys.MoneyLoan, money((float)pay.Price), money((float)pay.LoanAmount),
                            pay.DebtToGdpAfter.HasValue ? Rounding.Whole((float)pay.DebtToGdpAfter.Value).ToString() : "\u2014"));
                        break;
                    default:
                        parts.Add(text.Get(TextKeys.MoneyNo, money((float)pay.Price), money((float)pay.Missing)));
                        break;
                }
            }

            parts.Add(s.Provisional
                ? text.Get(TextKeys.MoneyMonthlyOnly, money((float)(s.Monthly + (pay?.LoanMonthly ?? 0.0))))
                : text.Get(TextKeys.MoneyMonthly, money((float)(s.Monthly + (pay?.LoanMonthly ?? 0.0))), money((float)s.FlowNow), money((float)s.FlowAfter)));
            if (s.MonthsAfter.HasValue)
            {
                parts.Add(text.Get(MonthKeys.Of(TextKeys.MoneyMonthsAfter, s.MonthsAfter.Value), s.MonthsAfter.Value));
            }
            return string.Join(" ", parts);
        }

        /// <summary>A text reference with its arguments resolved (names, money, game texts).</summary>
        public string Text(TextRef reference)
        {
            return (string)Name(reference);
        }

        /// <summary>The short name of a card on the map ("unsafe area"), or its title when it has none.</summary>
        public string FocusName(Advice advice)
        {
            TextRef name = FocusNames.NameOf(advice, c => new TextRef(ProblemKeys.CategoryName(c)));
            return name != null ? Text(name) : Title(advice);
        }

        /// <summary>The name of a card with its places on the map: "unsafe area (11)".</summary>
        public string FocusItem(Advice advice)
        {
            return text.Get(TextKeys.FocusItem, FocusName(advice), FocusPlaces.PlacesOf(advice).Count);
        }

        /// <summary>What to do, for one action of "Do this".</summary>
        public string Do(CoachAction action)
        {
            return Text(action.Do);
        }

        /// <summary>The effect of an action and its cost on one line: "Up to +4 wealth per home. · Free".</summary>
        public string EffectAndCost(CoachAction action)
        {
            var parts = new List<string>();
            if (action.Effect != null)
            {
                parts.Add(Text(action.Effect));
            }
            TextRef cost = GoalCoach.CostText(action.Cost);
            if (cost != null)
            {
                parts.Add(Text(cost));
            }
            return string.Join(" \u00B7 ", parts);
        }

        /// <summary>The text of one step of a goal plan.</summary>
        public string Text(CoachStep step)
        {
            return text.Get(step.Key, step.Args.Select(Name).ToArray());
        }

        private string Get(string key, Advice advice)
        {
            return Get(key, advice.Args);
        }

        private string Get(string key, IReadOnlyList<object> args)
        {
            // 1.5.0: a card may have no fix line (the corridor card): no key, no text. The game's Loc throws on a null key.
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }
            return text.Get(key, (args ?? System.Array.Empty<object>()).Select(Name).ToArray());
        }

        private object Name(object arg)
        {
            return arg switch
            {
                CoverageService service => ServiceName(service),
                MoneyArg amount => money(amount.Value),
                CentsArg cent => cents(cent.Value),
                DecimalArg number => WealthText.Points(number.Value, text.Culture),
                GameTextRef game => gameText != null ? gameText(game.Key) : game.Key,
                TextRef reference => text.Get(reference.Key, (reference.Args ?? new object[0]).Select(Name).ToArray()),
                NumberedSteps steps => string.Concat(steps.Lines.Select((l, i) => (i + 1) + ". " + Name(l.Text) + (l.End != null ? Name(l.End) : string.Empty) + "\n")),
                IReadOnlyList<TextRef> references => string.Join(" · ", references.Select(Name)),
                LineList list => string.Join("\n", list.Items.Select(i => (string)Name(i))),
                BuildingReport building => problems.BuildingName(building),
                IReadOnlyList<BuildingReport> buildings => string.Join(", ", buildings.Take(MaxNames).Select(problems.BuildingName))
                    + (buildings.Count > MaxNames ? ", …" : string.Empty),
                _ => arg,
            };
        }

        private string ServiceName(CoverageService service)
        {
            string name = nameOf?.Invoke(service);
            return string.IsNullOrEmpty(name) ? service.ToString() : name;
        }
    }
}
