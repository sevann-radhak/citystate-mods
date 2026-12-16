using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The "City" tab: the goals of the next star, the finances and the pulse of the city. It draws the data of the last
    /// scan (<c>Report.Overview</c>); it never reads the game and never changes it.
    /// </summary>
    internal sealed class CityTab
    {
        private const float RowHeight = 48f;
        private const float HeadingHeight = 64f;
        private const float LabelWidth = 540f;
        private const float ArrowSize = 24f;
        private const float HelpX = 60f;       // Distance of the (?) sign from the right edge of a row

        private readonly IPanelHost host;
        private readonly Func<string, float, int, float> measure;
        private readonly Action<RectTransform, string, string, string, float, float> help;

        /// <param name="host">What the panel needs from the mod.</param>
        /// <param name="measure">Height of a wrapped text at a width and font size.</param>
        /// <param name="help">Draws a (?) sign: parent, stable id, help key, optional body that replaces the key's text, x, y.</param>
        public CityTab(IPanelHost host, Func<string, float, int, float> measure, Action<RectTransform, string, string, string, float, float> help)
        {
            this.host = host;
            this.measure = measure;
            this.help = help;
        }

        private void Help(RectTransform parent, string id, string key, float x, float y, string body = null)
        {
            help?.Invoke(parent, id, key, body, x, y);
        }

        private static Color MoodColour(Mood mood)
        {
            switch (mood)
            {
                case Mood.Good: return Palette.InkGreen;
                case Mood.Fair: return Palette.ChipWarning;
                case Mood.Bad: return Palette.InkRed;
                default: return Palette.InkMuted;
            }
        }

        private static Color MoodInk(Mood mood)
        {
            return mood == Mood.Fair ? Palette.InkAmber : MoodColour(mood);
        }

        /// <summary>A trend arrow (or a flat bar) of 24 px. Nothing when the direction is unknown.</summary>
        private static void Arrow(RectTransform parent, float x, float y, TrendDirection direction, Mood mood)
        {
            if (direction == TrendDirection.Unknown)
            {
                return;
            }

            Sprite sprite = direction == TrendDirection.Up ? UiSprites.ArrowUp : direction == TrendDirection.Down ? UiSprites.ArrowDown : UiSprites.Flat;
            _ = ServicePanel.Box(parent, x, y, ArrowSize, ArrowSize, MoodColour(mood), null, sprite);
        }

        /// <summary>A bar: grey track, coloured fill of a share from 0 to 1.</summary>
        private static void Bar(RectTransform parent, float x, float y, float width, float height, float share, Color colour)
        {
            _ = ServicePanel.Box(parent, x, y, width, height, Palette.Track);
            float fill = Mathf.Clamp01(share) * width;
            if (fill >= 1f)
            {
                _ = ServicePanel.Box(parent, x, y, fill, height, colour);
            }
        }

        private static float WidthOf(TMPro.TextMeshProUGUI label, string text)
        {
            return label.GetPreferredValues(text, 10000f, 0f).x;
        }

        public void Fill(RectTransform rows, float width)
        {
            CityOverview overview = host.Report?.Overview;
            if (overview == null || (overview.Finance == null && overview.Milestones == null && overview.Pulse == null))
            {
                RectTransform row = SGModUIResources.AddRow(rows, 80f);
                _ = ServicePanel.Text(row, ServicePanel.Muted(host.Text.Get(TextKeys.CityNoData)), 20, 16, (int)width - 40, 50, 33);
                return;
            }

            if (overview.Milestones != null)
            {
                Stars(rows, width, overview.Milestones);
            }
            if (overview.Finance != null)
            {
                Finance(rows, width, overview.Finance);
            }
            if (overview.Pulse != null)
            {
                Pulse(rows, width, overview.Pulse);
            }
        }

        // ---- Next star ----

        private void Stars(RectTransform rows, float width, MilestoneSnapshot stars)
        {
            if (stars.Cheated)
            {
                Heading(rows, width, host.Text.Get(TextKeys.CityStarsCheated), Palette.InkAmber);
                return;
            }
            if (stars.Stars >= 5)
            {
                Heading(rows, width, host.Text.Get(TextKeys.CityStarsAll), Palette.InkGreen);
                return;
            }

            Heading(rows, width, host.Text.Get(TextKeys.CityStarsTitle, stars.Stars + 1), Palette.Ink);
            foreach (MilestoneGoalView goal in stars.Goals)
            {
                Goal(rows, width, goal);
            }
        }

        private void Goal(RectTransform rows, float width, MilestoneGoalView goal)
        {
            string title = "<b>" + host.GameText(goal.LabelKey) + "</b>";
            float titleWidth = width - 188f;
            float titleHeight = measure(title, titleWidth, 32);
            string advice = ServicePanel.Muted(host.GameText(goal.AdviceKey));
            float adviceHeight = measure(advice, width - 48f, 27);
            float line2 = 8f + titleHeight + 6f;
            float adviceTop = line2 + 48f;
            float height = adviceTop + adviceHeight + 14f;

            RectTransform row = SGModUIResources.AddRow(rows, height + 8f);
            RectTransform card = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, height, Palette.RowBackground).transform;

            // The chip: done (green) or missing (amber). A goal that could not be read is never "done".
            Image chip = ServicePanel.Box(card, 16f, 10f, 140f, 44f, goal.Met ? Palette.InkGreen : Palette.InkAmber);
            _ = ServicePanel.Text((RectTransform)chip.transform, "<b>" + host.Text.Get(goal.Met ? TextKeys.CityGoalDone : TextKeys.CityGoalMissing) + "</b>",
                0, 0, 140, 44, 28, TMPro.TextAlignmentOptions.Center).color = Palette.InkOnActive;

            // The title in full, wrapped; the numbers, the bar and the trend under it.
            _ = Para(card, title, 172f, 8f, titleWidth, 32, titleHeight);
            string now = goal.Value.HasValue ? MilestoneRules.Format(goal.Value.Value, goal.Unit, host.Text.Culture) : "—";
            string numbers = host.Text.Get(goal.AtMost ? TextKeys.CityGoalAtMost : TextKeys.CityGoalAtLeast,
                now, MilestoneRules.Format(goal.Target, goal.Unit, host.Text.Culture));
            _ = ServicePanel.Text(card, numbers, 172, line2, 560, 44, 29);

            const float barWidth = 300f;
            Bar(card, width - 560f, line2 + 14f, barWidth, 14f, MilestoneRules.Progress(goal), goal.Met ? Palette.InkGreen : Palette.ChipWarning);

            if (goal.Change3.HasValue)
            {
                bool? toward = MilestoneRules.Toward(goal);
                Mood mood = toward == true ? Mood.Good : toward == false ? Mood.Bad : Mood.Neutral;
                Arrow(card, width - 240f, line2 + 10f, Trend.Of(goal.Change3, 0.05), mood);
                string trend = host.Text.Get(TextKeys.CityTrend3, Signed(goal.Change3.Value));
                _ = ServicePanel.Text(card, mood == Mood.Neutral ? ServicePanel.Muted(trend) : Colored(trend, MoodInk(mood)), (int)width - 208, (int)line2 + 6, 190, 40, 26);
            }

            _ = Para(card, advice, 24f, adviceTop, width - 48f, 27, adviceHeight);
        }

        // ---- Finances ----

        private void Finance(RectTransform rows, float width, FinanceSnapshot f)
        {
            Heading(rows, width, host.Text.Get(TextKeys.CityFinanceTitle), Palette.Ink);
            Verdict(rows, width, f);

            FinanceVerdict verdict = FinanceView.Verdict(f);
            Mood cashMood = verdict == FinanceVerdict.Surplus ? Mood.Good : verdict == FinanceVerdict.Deficit ? Mood.Fair : Mood.Bad;
            TrendDirection flowDirection = f.MonthlyCashFlow > 0 ? TrendDirection.Up : f.MonthlyCashFlow < 0 ? TrendDirection.Down : TrendDirection.Flat;
            Mood flowMood = f.MonthlyCashFlow >= 0 ? Mood.Good : Mood.Bad;
            Row(rows, width, host.Text.Get(TextKeys.CityBalance), Money(f.Balance), "city.cash", TextKeys.HelpCityCash, cashMood, flowDirection, Trend.MoodOf(flowDirection, true));
            string flow = Money(f.MonthlyCashFlow);
            Row(rows, width, host.Text.Get(TextKeys.CityCashFlow), f.MonthlyCashFlow >= 0 ? ServicePanel.Green("<b>" + flow + "</b>") : Colored("<b>" + flow + "</b>", Palette.InkRed),
                "city.flow", TextKeys.HelpCityFlow, flowMood);
            Row(rows, width, host.Text.Get(TextKeys.CityTaxRevenue), Money(f.TaxRevenue), "city.tax", TextKeys.HelpCityTax, Mood.Neutral);
            Row(rows, width, host.Text.Get(TextKeys.CityServiceCosts), Money(f.ServiceCosts), "city.costs", TextKeys.HelpCityCosts, Mood.Neutral);

            TrendDirection debtDirection = Trend.Of(f.DebtTrend12, 0.05);
            Row(rows, width, host.Text.Get(TextKeys.CityDebt), f.DebtToGdp.HasValue
                ? host.Text.Get(TextKeys.CityDebtValue, Money(f.DebtTotal), Rounding.Whole((float)f.DebtToGdp.Value))
                : Money(f.DebtTotal), "city.debt", TextKeys.HelpCityDebt, FinanceView.DebtLevel(f), debtDirection, Trend.MoodOf(debtDirection, false));
            float? debtShare = FinanceView.DebtShareOfLimit(f);
            Row(rows, width, host.Text.Get(TextKeys.CityDebtLimit), Money(f.DebtLimit), "city.limit", TextKeys.HelpCityLimit, Mood.Neutral,
                bar: debtShare, barColour: MoodColour(FinanceView.DebtLevel(f)));
            string loan = f.AutoLoan ? Money(f.AutoLoanRoom) : ServicePanel.Muted(host.Text.Get(TextKeys.CityLoanOff));
            if (!f.AutoLoan && f.MonthlyCashFlow < 0)
            {
                loan = ServicePanel.Amber(host.Text.Get(TextKeys.CityLoanOff));
            }
            Row(rows, width, host.Text.Get(TextKeys.CityLoanRoom), loan, "city.loan", TextKeys.HelpCityLoan, Mood.Neutral);
            Row(rows, width, host.Text.Get(TextKeys.CityRepayment), host.Text.Get(TextKeys.CityRepaymentValue, Money(f.DebtPayment), f.DebtRepaymentRate),
                "city.repayment", TextKeys.HelpCityRepayment, Mood.Neutral);
            Row(rows, width, host.Text.Get(TextKeys.CityInterest), Money(f.DebtInterest), "city.interest", TextKeys.HelpCityInterest, Mood.Neutral);
            Row(rows, width, host.Text.Get(TextKeys.CityReserves), Money(f.Reserves), "city.reserves", TextKeys.HelpCityReserves, Mood.Neutral);
            Row(rows, width, host.Text.Get(TextKeys.CityInflation), host.Text.Get(TextKeys.CityInflationValue,
                f.InflationRate.ToString("0.0", host.Text.Culture), Money(f.InflationLoss)), "city.inflation", TextKeys.HelpCityInflation, Mood.Neutral);

            Heading(rows, width, host.Text.Get(TextKeys.CitySpendTitle), Palette.Ink, 52f, 31, "city.spending", TextKeys.HelpCitySpending);
            foreach (SpendLine line in f.Spending)
            {
                Category category = line.Group == SpendGroup.Parks ? Category.Nature : CategoryOf(line.Group);
                string name = line.Group == SpendGroup.Parks
                    ? host.Text.Get(TextKeys.CitySpendParks)
                    : host.Text.Get(ProblemKeys.CategoryName(category));
                float share = f.ServiceCosts > 0 ? (float)(line.Amount / f.ServiceCosts) : 0f;
                PairText(rows, width, name, Money(line.Amount), null, share, Palette.ForCategory(category));
            }

            Heading(rows, width, host.Text.Get(TextKeys.CityTaxTitle), Palette.Ink, 52f, 31, "city.taxes", TextKeys.HelpCityTaxes);
            foreach (TaxLine tax in f.Taxes)
            {
                string value = host.Text.Get(TextKeys.CityTaxValue, Rounding.Whole(tax.Rate), Money(tax.Income));
                bool nobody = tax.Rate > 0f && tax.Income <= 0f;
                PairText(rows, width, host.Text.Get(TaxKey(tax.Class)), value, nobody ? host.Text.Get(TextKeys.CityTaxNobody) : null,
                    FinanceView.TaxShare(f, tax), Palette.ActiveButton);
            }
        }

        /// <summary>The first card of the finances: a sentence on whether the city earns or loses money, then how much the taxes cover.</summary>
        private void Verdict(RectTransform rows, float width, FinanceSnapshot f)
        {
            FinanceVerdict verdict = FinanceView.Verdict(f);
            int months = FinanceMath.MonthsOfCash(f) ?? 0;
            string sentence;
            Color colour;
            Sprite sprite;
            switch (verdict)
            {
                case FinanceVerdict.Surplus:
                    sentence = host.Text.Get(TextKeys.CityVerdictSurplus, Money(f.MonthlyCashFlow));
                    colour = Palette.InkGreen;
                    sprite = UiSprites.ArrowUp;
                    break;
                case FinanceVerdict.Deficit:
                    sentence = host.Text.Get(TextKeys.CityVerdictDeficit, Money(-f.MonthlyCashFlow), months);
                    colour = Palette.ChipWarning;
                    sprite = UiSprites.ArrowDown;
                    break;
                default:
                    sentence = host.Text.Get(TextKeys.CityVerdictUrgent, months);
                    colour = Palette.InkRed;
                    sprite = UiSprites.ArrowDown;
                    break;
            }

            int? cover = FinanceView.TaxCover(f);
            string coverText = cover.HasValue ? ServicePanel.Muted(host.Text.Get(TextKeys.CityTaxCover, cover.Value)) : null;
            float textWidth = width - 76f - 80f;
            string bold = "<b>" + sentence + "</b>";
            float sentenceHeight = measure(bold, textWidth, 30);
            float coverHeight = coverText != null ? measure(coverText, textWidth, 27) : 0f;
            float height = 16f + sentenceHeight + (coverText != null ? 8f + coverHeight : 0f) + 14f;

            RectTransform row = SGModUIResources.AddRow(rows, height + 8f);
            RectTransform card = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, height, Palette.RowBackground).transform;
            _ = ServicePanel.Box(card, 0f, 0f, 10f, height, colour);
            _ = ServicePanel.Box(card, 28f, 14f, 28f, 28f, colour, null, sprite);
            _ = Para(card, bold, 76f, 14f, textWidth, 30, sentenceHeight);
            if (coverText != null)
            {
                _ = Para(card, coverText, 76f, 14f + sentenceHeight + 8f, textWidth, 27, coverHeight);
            }
            Help(card, "city.verdict", TextKeys.HelpCityVerdict, width - HelpX, 14f);
        }

        private static Category CategoryOf(SpendGroup group)
        {
            switch (group)
            {
                case SpendGroup.Education: return Category.Education;
                case SpendGroup.Health: return Category.Health;
                case SpendGroup.Security: return Category.Security;
                case SpendGroup.Energy: return Category.Energy;
                case SpendGroup.Water: return Category.Water;
                case SpendGroup.Waste: return Category.Waste;
                default: return Category.Transport;
            }
        }

        private static string TaxKey(TaxClass taxClass)
        {
            switch (taxClass)
            {
                case TaxClass.LowIncome: return TextKeys.CityTaxLowIncome;
                case TaxClass.MiddleIncome: return TextKeys.CityTaxMiddleIncome;
                case TaxClass.HighIncome: return TextKeys.CityTaxHighIncome;
                case TaxClass.BasicRetail: return TextKeys.CityTaxBasicRetail;
                case TaxClass.AdvancedRetail: return TextKeys.CityTaxAdvancedRetail;
                case TaxClass.BasicOffice: return TextKeys.CityTaxBasicOffice;
                case TaxClass.AdvancedOffice: return TextKeys.CityTaxAdvancedOffice;
                case TaxClass.BasicIndustry: return TextKeys.CityTaxBasicIndustry;
                default: return TextKeys.CityTaxAdvancedIndustry;
            }
        }

        // ---- Pulse ----

        private void Pulse(RectTransform rows, float width, PulseSnapshot pulse)
        {
            Heading(rows, width, host.Text.Get(TextKeys.CityPulseTitle), Palette.Ink, HeadingHeight, 34, "pulse", TextKeys.HelpPulse);

            // Productivity: not a score of 0 to 100 like the others, but it reads the same way.
            {
                RectTransform row = SGModUIResources.AddRow(rows, RowHeight + 10f);
                RectTransform card = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, RowHeight + 4f, Palette.RowBackground).transform;
                _ = ServicePanel.Text(card, "<b>" + host.Text.Get(TextKeys.CityPulseProductivityLabel) + "</b>", 24, 8, 300, 40, 29);
                IndicatorRow(card, width, pulse.Productivity, pulse.ProductivityChange12, null, "pulse.productivity", TextKeys.HelpPulseProductivity, null);
            }

            foreach (PulseIndicator indicator in pulse.Indicators)
            {
                // Two lines: name, value, bar and trend on top; the "Improve" text on its own full-width line below.
                float cardHeight = indicator.WeakestKey != null ? 92f : 56f;
                RectTransform row = SGModUIResources.AddRow(rows, cardHeight + 6f);
                RectTransform card = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, cardHeight, Palette.RowBackground).transform;
                _ = ServicePanel.Text(card, host.GameText(indicator.NameKey), 24, 8, 300, 40, 29);

                string fix = null;
                if (indicator.WeakestKey != null)
                {
                    string weakest = Rounding.Whole(indicator.WeakestValue).ToString();
                    if (indicator.WeakestValue < 40f)
                    {
                        weakest = Colored(weakest, Palette.InkRed);
                    }
                    fix = ServicePanel.Muted(host.Text.Get(TextKeys.CityPulseFix, host.GameText(indicator.WeakestKey), weakest));
                }

                // The (?) lists every part of the indicator, weakest first, after the fixed explanation.
                string body = host.Text.Get(HelpKeyOf(indicator.Variable));
                if (indicator.Parts != null && indicator.Parts.Count > 0)
                {
                    body += "\n\n" + host.Text.Get(TextKeys.CityPulseParts);
                    foreach (PulsePart part in indicator.Parts)
                    {
                        string value = Rounding.Whole(part.Value).ToString();
                        body += "\n" + host.GameText(part.Key) + " " + (part.Value < 40f ? Colored(value, Palette.InkRed) : value);
                    }
                }
                IndicatorRow(card, width, indicator.Value, indicator.Change12, fix, "pulse." + indicator.Variable, HelpKeyOf(indicator.Variable), body);
            }
        }

        /// <summary>Value, bar, arrow with the 12-month change, the optional "Improve" text and the (?) of a pulse row.</summary>
        private void IndicatorRow(RectTransform card, float width, float value, float? change12, string fix, string helpId, string helpKey, string body)
        {
            Mood band = PulseCatalog.BandOf(value);
            string text = "<b>" + Rounding.Whole(value) + "</b>";
            text = band == Mood.Good ? ServicePanel.Green(text) : band == Mood.Bad ? Colored(text, Palette.InkRed) : Colored(text, Palette.InkAmber);
            _ = ServicePanel.Text(card, text, 330, 8, 70, 40, 31);
            Bar(card, 410f, 20f, 200f, 14f, value / 100f, MoodColour(band));
            if (change12.HasValue)
            {
                TrendDirection direction = Trend.Of(change12, 0.5);
                Arrow(card, 624f, 14f, direction, Trend.MoodOf(direction, true));
                _ = ServicePanel.Text(card, ServicePanel.Muted(host.Text.Get(TextKeys.CityTrend12, Signed(change12.Value))), 654, 12, (int)width - 654 - 80, 38, 26);
            }
            if (fix != null)
            {
                _ = ServicePanel.Text(card, fix, 24, 52, (int)width - 24 - 80, 36, 26);
            }
            Help(card, helpId, helpKey, width - HelpX, 10f, body);
        }

        private static string HelpKeyOf(int variable)
        {
            switch (variable)
            {
                case 0: return TextKeys.HelpPulseEdulvl;
                case 8: return TextKeys.HelpPulseCol;
                case 14: return TextKeys.HelpPulseQol;
                case 21: return TextKeys.HelpPulseEnviron;
                case 26: return TextKeys.HelpPulseInfrast;
                default: return TextKeys.HelpPulseBcondi;
            }
        }

        // ---- Rows ----

        private void Heading(RectTransform rows, float width, string text, Color colour, float height = HeadingHeight, int size = 34,
            string helpId = null, string helpKey = null)
        {
            RectTransform row = SGModUIResources.AddRow(rows, height);
            _ = ServicePanel.Text(row, "<b>" + Colored(text, colour) + "</b>", 12, height > 56f ? 14 : 8, (int)width - 24 - (helpId != null ? 80 : 0), (int)height - 12, size);
            if (helpId != null)
            {
                Help(row, helpId, helpKey, width - HelpX, height > 56f ? 16f : 10f);
            }
        }

        /// <summary>
        /// A finance row: a mood bar at the left edge, label, value, an optional arrow after the value, an optional bar of the
        /// share of the debt limit, and the (?) sign at the right.
        /// </summary>
        private void Row(RectTransform rows, float width, string label, string value, string helpId, string helpKey, Mood mood,
            TrendDirection arrow = TrendDirection.Unknown, Mood arrowMood = Mood.Neutral, float? bar = null, Color? barColour = null)
        {
            RectTransform row = SGModUIResources.AddRow(rows, RowHeight + 6f);
            RectTransform card = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, RowHeight, Palette.RowBackground).transform;
            _ = ServicePanel.Box(card, 0f, 0f, 6f, RowHeight, mood == Mood.Neutral ? Palette.Track : MoodColour(mood));
            _ = ServicePanel.Text(card, label, 24, 6, (int)LabelWidth, 40, 29);
            TMPro.TextMeshProUGUI text = ServicePanel.Text(card, value, 580, 6, (int)width - 700, 40, 29);
            if (arrow != TrendDirection.Unknown)
            {
                Arrow(card, 580f + Mathf.Min(WidthOf(text, value), width - 760f) + 12f, 12f, arrow, arrowMood);
            }
            if (bar.HasValue)
            {
                Bar(card, 900f, 18f, 200f, 12f, bar.Value, barColour ?? Palette.ActiveButton);
            }
            Help(card, helpId, helpKey, width - HelpX, 7f);
        }

        private void PairText(RectTransform rows, float width, string label, string value, string note = null, float? share = null, Color? shareColour = null)
        {
            float height = RowHeight + (note != null ? 36f : 0f);
            RectTransform row = SGModUIResources.AddRow(rows, height + 6f);
            RectTransform card = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, height, Palette.RowBackground).transform;
            _ = ServicePanel.Text(card, label, 24, 6, (int)LabelWidth, 40, 29);
            _ = ServicePanel.Text(card, value, 580, 6, share.HasValue ? 300 : (int)width - 604, 40, 29);
            if (share.HasValue)
            {
                // The % sits inside the right edge of the card; the bar takes the space between the value and the %.
                const float shareTextWidth = 100f;
                float shareTextX = width - shareTextWidth - 20f;
                float barWidth = Mathf.Max(60f, shareTextX - 16f - 900f);
                Bar(card, 900f, 17f, barWidth, 14f, share.Value, shareColour ?? Palette.ActiveButton);
                _ = ServicePanel.Text(card, ServicePanel.Muted(Rounding.Whole(share.Value * 100f) + " %"), shareTextX, 8, (int)shareTextWidth, 38, 26,
                    TMPro.TextAlignmentOptions.TopRight);
            }
            if (note != null)
            {
                _ = ServicePanel.Text(card, ServicePanel.Muted(note), 580, 44, (int)width - 604, 34, 26);
            }
        }

        private void Line(RectTransform rows, float width, string text)
        {
            float height = measure(text, width - 48f, 28);
            RectTransform row = SGModUIResources.AddRow(rows, height + 12f);
            _ = Para(row, text, 24f, 4f, width - 48f, 28, height);
        }

        private string Money(double value)
        {
            return host.Money((float)value);
        }

        private string Signed(float value)
        {
            return (value >= 0f ? "+" : "−") + Math.Abs(value).ToString("0.0", host.Text.Culture);
        }

        private static string Colored(string text, Color colour)
        {
            return ServicePanel.Colored(text, colour);
        }

        /// <summary>A wrapped text in full: it keeps its size and has the measured height.</summary>
        private static TMPro.TextMeshProUGUI Para(RectTransform parent, string s, float x, float y, float width, int size, float height)
        {
            TMPro.TextMeshProUGUI label = ServicePanel.Text(parent, s, x, y, (int)width, (int)Mathf.Ceil(height), size, wrap: true);
            label.enableAutoSizing = false;
            label.fontSize = ServicePanel.Scaled(size);
            label.overflowMode = TMPro.TextOverflowModes.Overflow;
            return label;
        }
    }
}
