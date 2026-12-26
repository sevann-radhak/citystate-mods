using CityAdvisor.src.Core.Advising;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Results
{
    /// <summary>Verdict of a follow-up: the measured value went up, stayed in the margin, or went down.</summary>
    public enum ResultVerdict
    {
        Better = 0,
        Same = 1,
        Worse = 2,
    }

    /// <summary>§3.2 rule 6: information, or "watch" when it got worse.</summary>
    public enum ResultLevel
    {
        Info = 0,
        Watch = 1,
    }

    /// <summary>
    /// What the card needs from the city now. <see cref="Name"/> is the name shown (line, service or class), already localised.
    /// <see cref="Number"/> is the line number. <see cref="Workers"/> and <see cref="Jobs"/> are the service's staff. <see cref="Income"/>
    /// is the monthly tax revenue. <see cref="StarTaxGoal"/> is the star's tax goal in % when there is one. <see cref="CurrentRate"/>
    /// is the class's tax rate now. <see cref="Mixed"/> is true when other big changes fell in the same months (§3.2 rule 4).
    /// </summary>
    public sealed record ResultInputs(string Name, int Number, int Workers, int Jobs, double Income, double? StarTaxGoal, double CurrentRate, bool Mixed)
    {
        /// <summary>2.1.0: free tickets only: the line's balance now (tickets minus cost, a month).</summary>
        public double LineBalance { get; init; }

        /// <summary>2.1.0: free tickets only: what the riders of now would pay with tickets on, a month.</summary>
        public double TicketsIfPaid { get; init; }
    }

    /// <summary>
    /// One result card: the title, the body and up to two notes, with the next step when there was no improvement. The texts are keys
    /// and arguments: the game layer formats them. Numbers in <see cref="TextRef"/> are whole numbers (money rounded).
    /// </summary>
    public sealed record ResultCard(FollowUpKind Kind, string Key, ResultVerdict Verdict, ResultLevel Level, TextRef Title, TextRef Body, IReadOnlyList<TextRef> Notes, TextRef Next);

    /// <summary>
    /// 1.6.0 §3.2: turns a follow-up and the city's values now into a card. Pure logic. It says what was measured, never why
    /// ("since…", never "because…", §3.2 rule 3).
    /// </summary>
    public static class ResultAdvisor
    {
        /// <summary>§3.2 rule 2: an improvement or a fall is 5 points or more (speed and use).</summary>
        public const double PointsMargin = 5.0;

        /// <summary>§3.2 rule 2: for the balance, an improvement is ₼100 a month and 1 % of the income.</summary>
        public const double MoneyMargin = 100.0;

        public const double IncomeShare = 0.01;

        /// <summary>2.1.0: free tickets: an improvement or a fall is 10 % of the riders before, and at least 10 riders.</summary>
        public const double FreeTicketsShare = 0.10;

        public const double FreeTicketsMinRiders = 10.0;

        /// <summary>From this use a service is full (<see cref="Rules.Thresholds.NearlyFull"/>).</summary>
        public const double FullServicePercent = Rules.Thresholds.NearlyFull * 100.0;

        /// <summary>The verdict of a measured follow-up. Balance: both the money margin and the income share must be passed.</summary>
        public static ResultVerdict VerdictOf(FollowUp f, ResultInputs input)
        {
            double delta = f.After - f.Before;
            if (f.Kind == FollowUpKind.Tax)
            {
                double threshold = Math.Max(MoneyMargin, IncomeShare * Math.Max(input.Income, 0.0));
                return delta >= threshold ? ResultVerdict.Better : delta <= -threshold ? ResultVerdict.Worse : ResultVerdict.Same;
            }

            // 2.1.0: free tickets: riders are people; a change of 10 % of the riders (at least 10) is a real change.
            if (f.Kind == FollowUpKind.FreeTickets)
            {
                double riders = Math.Max(FreeTicketsMinRiders, FreeTicketsShare * Math.Max(f.Before, 0.0));
                return delta >= riders ? ResultVerdict.Better : delta <= -riders ? ResultVerdict.Worse : ResultVerdict.Same;
            }

            // A service that was full (the mod's own "nearly full" mark) gets better when its use goes down: there are places again.
            if (f.Kind == FollowUpKind.Service && f.Before >= FullServicePercent)
            {
                delta = -delta;
            }
            return delta >= PointsMargin ? ResultVerdict.Better : delta <= -PointsMargin ? ResultVerdict.Worse : ResultVerdict.Same;
        }

        /// <summary>
        /// The card of a follow-up, or null while it waits for its first reading (or when its values are not finite). The
        /// caller decides when to show it (§3.2 rule 6 and §3.3).
        /// </summary>
        public static ResultCard Evaluate(FollowUp f, ResultInputs input)
        {
            if (f == null || input == null || f.State == FollowUpState.Waiting || !IsFinite(f.Before) || !IsFinite(f.After))
            {
                return null;
            }

            ResultVerdict verdict = VerdictOf(f, input);
            bool plan = FollowedStarPlan(f, input, verdict);
            // A service that was not full has a lower use after a new building: there are more places. That is not a failure.
            bool places = f.Kind == FollowUpKind.Service && f.Before < FullServicePercent && verdict == ResultVerdict.Worse;
            bool neutral = plan || places;
            ResultLevel level = verdict == ResultVerdict.Worse && !neutral ? ResultLevel.Watch : ResultLevel.Info;
            TextRef title = new(neutral ? ResultKeys.TitlePlan
                : f.Kind == FollowUpKind.FreeTickets ? FreeTitleKey(verdict, Money(input.LineBalance) < Money(f.BeforeAux))
                : TitleKey(verdict), input.Name);
            TextRef body;
            switch (f.Kind)
            {
                case FollowUpKind.BusLane:
                    body = new TextRef(ResultKeys.Line, (long)input.Number, Pct(f.Before), Pct(f.After));
                    break;
                case FollowUpKind.Service:
                    body = new TextRef(ResultKeys.Service, input.Name, Pct(f.Before), Pct(f.After));
                    break;
                case FollowUpKind.FreeTickets:
                    body = new TextRef(ResultKeys.Free, (long)input.Number, Pct(f.Before), Pct(f.After), Money(f.BeforeAux), Money(input.LineBalance));
                    break;
                default:
                    body = new TextRef(ResultKeys.Tax, input.Name, Pct(f.BeforeAux), Pct(input.CurrentRate), Money(f.Before), Money(f.After));
                    break;
            }

            List<TextRef> notes = new();
            if (f.Kind == FollowUpKind.Tax && input.StarTaxGoal.HasValue)
            {
                notes.Add(new TextRef(ResultKeys.TaxGoal, Pct(input.StarTaxGoal.Value), Pct(input.CurrentRate)));
            }
            if (input.Mixed)
            {
                notes.Add(new TextRef(ResultKeys.Mixed));
            }

            return new ResultCard(f.Kind, f.Key, verdict, level, title, body, notes, places ? null : NextStep(f, verdict, input));
        }

        /// <summary>
        /// 1.6.0 decisions 5 and 8 (§3.2 rule 8): a tax that fell under a star's tax goal, after the player lowered the rate, is the
        /// plan working. Its title is not a failure. The star goal exists, the old rate was above it and the rate went down.
        /// </summary>
        public static bool FollowedStarPlan(FollowUp f, ResultInputs input, ResultVerdict verdict)
        {
            return f.Kind == FollowUpKind.Tax && input.StarTaxGoal.HasValue && verdict == ResultVerdict.Worse && input.CurrentRate < f.BeforeAux
                && f.BeforeAux > input.StarTaxGoal.Value;
        }

        /// <summary>§3.2 table "Paso siguiente si no mejora". None when the card says it improved.</summary>
        private static TextRef NextStep(FollowUp f, ResultVerdict verdict, ResultInputs input)
        {
            if (verdict == ResultVerdict.Better)
            {
                return null;
            }

            switch (f.Kind)
            {
                case FollowUpKind.BusLane:
                    return new TextRef(ResultKeys.NextLine);
                case FollowUpKind.FreeTickets:
                    // 0 riders: the game is still counting after a load, or the line is empty. "Would pay about 0" helps nobody.
                    return input.TicketsIfPaid > 0.0 ? new TextRef(ResultKeys.NextFree, Money(input.TicketsIfPaid)) : null;
                case FollowUpKind.Service:
                    return input.Workers <= 0
                        ? new TextRef(ResultKeys.NextJobs, (long)input.Workers, (long)input.Jobs)
                        : new TextRef(ResultKeys.NextPlan);
                default:
                    // A lower tax for the star's goal lowers the balance on purpose: no step back is offered.
                    return verdict == ResultVerdict.Worse && !FollowedStarPlan(f, input, verdict)
                        ? new TextRef(ResultKeys.NextTax, Pct(f.BeforeAux))
                        : null;
            }
        }

        /// <summary>2.1.0: the title of a free-ticket line says what was measured: the riders, and that the balance is lower when it is.</summary>
        private static string FreeTitleKey(ResultVerdict verdict, bool lowerBalance)
        {
            switch (verdict)
            {
                case ResultVerdict.Better: return lowerBalance ? ResultKeys.TitleFreeMoreCost : ResultKeys.TitleFreeMore;
                case ResultVerdict.Worse: return ResultKeys.TitleFreeFewer;
                default: return ResultKeys.TitleFreeSame;
            }
        }

        private static string TitleKey(ResultVerdict verdict)
        {
            switch (verdict)
            {
                case ResultVerdict.Better: return ResultKeys.TitleBetter;
                case ResultVerdict.Worse: return ResultKeys.TitleWorse;
                default: return ResultKeys.TitleSame;
            }
        }

        /// <summary>Every key the result cards can use.</summary>
        public static IEnumerable<string> Keys => ResultKeys.Keys;

        private static long Pct(double value) => (long)Math.Round(value);

        private static long Money(double value) => (long)Math.Round(value);

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
