using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>The chip of the state line of the home card.</summary>
    public enum CardChip { None, Ok, Ready, Low }

    /// <summary>One of the five rows of the home card, as text.</summary>
    /// <summary>
    /// One of the five rows of the home card, as text. <paramref name="Share"/> is the points over the best the row can reach (0 to 1);
    /// null when the row has no best, so the card draws no bar for it.
    /// </summary>
    public sealed record HomeCardRow(WealthRow Row, string Label, string Points, string CanWin, bool IsBrake, float? Share = null);

    /// <summary>Everything the home card shows, as text (P1).</summary>
    public sealed record HomeCardModel
    {
        public HomeClass Class { get; init; }
        public string Title { get; init; }
        public string ClassLabel { get; init; }

        /// <summary>The game's own wealth: "41.6 / 100".</summary>
        public string Wealth { get; init; }

        /// <summary>0 to 100, for the bar.</summary>
        public float WealthValue { get; init; }

        /// <summary>The mark of the bar that matters for this class: 41, 71 or null.</summary>
        public int? UpMark { get; init; }

        public CardChip Chip { get; init; }
        public string Status { get; init; }
        public string StatusTooltip { get; init; }

        /// <summary>Why the rows do not add up to the wealth (their sum is below 0). Null otherwise.</summary>
        public string SumNote { get; init; }

        /// <summary>The level of the risk of the home now (P3). Null without risk.</summary>
        public Severity? RiskLevel { get; init; }
        public string RiskText { get; init; }

        public IReadOnlyList<HomeCardRow> Rows { get; init; } = Array.Empty<HomeCardRow>();

        /// <summary>"Main brake · Jobs". Null when no row can win half a point.</summary>
        public string BrakeTitle { get; init; }
        public string Cause { get; init; }

        /// <summary>The text after "Solution:". Null when there is none.</summary>
        public string Fix { get; init; }

        /// <summary>The list "why nothing is built" / "why this does not move up" of the lot (1.6.0 §4). Null: no list.</summary>
        public CityAdvisor.src.Core.Zoning.LotListView LotList { get; init; }

        /// <summary>An empty lot: no wealth, no brake. The card shows only the title and the list.</summary>
        public bool Wealthless { get; init; }

        /// <summary>The game's formula changed: only the title and <see cref="HiddenText"/> are shown.</summary>
        public bool Hidden { get; init; }
        public string HiddenText { get; init; }

        /// <summary>The key of everything shown: the card is built again only when it changes.</summary>
        public string Key { get; init; }
    }

    /// <summary>Makes the home card from the values of one home. Pure.</summary>
    public static class HomeCardBuilder
    {
        private const string Dot = " \u00B7 ";
        private const string NoMargin = "\u2014";

        /// <param name="changedBy">The mods that patch the wealth formula (design 2.2), or null/empty: the text names no mod.</param>
        public static HomeCardModel Build(HomeWealthInput h, HomeRiskLine risk, bool wealthOn, TextFormatter text, CultureInfo culture,
            IReadOnlyList<string> changedBy = null)
        {
            string title = text.Get(WealthKeys.HomeTitle);
            if (!wealthOn)
            {
                string hidden = changedBy is { Count: > 0 }
                    ? text.Get(WealthKeys.HomeFormulaChangedBy, string.Join(", ", changedBy))
                    : text.Get(WealthKeys.HomeFormulaChanged);
                return new HomeCardModel { Class = h.Class, Title = title, Hidden = true, HiddenText = hidden, Key = h.Class + "|" + title + "|" + hidden };
            }

            IReadOnlyList<WealthPart> parts = HomeWealth.Parts(h);
            WealthRow? brake = HomeWealth.MainBrake(h);
            float sum = parts.Sum(p => p.Points);
            (CardChip chip, string status) = StatusOf(h, text, culture);
            List<HomeCardRow> rows = parts.Select(p => new HomeCardRow(p.Row, text.Get(WealthText.RowKey(p.Row)), WealthText.Signed(p.Points, culture),
                p.Margin >= 0.5f ? text.Get(WealthKeys.HomeRowCanWin, WealthText.Points(p.Margin, culture)) : NoMargin, p.Row == brake,
                p.Best > 0f ? Math.Max(0f, Math.Min(1f, p.Points / p.Best)) : (float?)null)).ToList();

            string cause = text.Get(WealthKeys.HomeCauseNone);
            string fix = null;
            if (brake.HasValue)
            {
                (cause, fix) = BrakeOf(h, parts.First(p => p.Row == brake.Value), text, culture);
            }

            var model = new HomeCardModel
            {
                Class = h.Class,
                Title = title,
                ClassLabel = text.Get(h.Class == HomeClass.Low ? WealthKeys.HomeClassLow : h.Class == HomeClass.Middle ? WealthKeys.HomeClassMiddle
                    : WealthKeys.HomeClassHigh),
                Wealth = WealthText.Points(h.GameWealth, culture) + " / 100",
                WealthValue = Math.Max(0f, Math.Min(100f, h.GameWealth)),
                UpMark = HomeWealth.UpAt(h.Class),
                Chip = chip,
                Status = status,
                StatusTooltip = text.Get(WealthKeys.HomeStatusTooltip),
                SumNote = sum < 0f ? text.Get(WealthKeys.HomeStatusZero, WealthText.Signed(sum, culture)) : null,
                RiskLevel = risk?.Level,
                RiskText = RiskTextOf(h, risk, text),
                Rows = rows,
                BrakeTitle = brake.HasValue ? text.Get(WealthKeys.HomeBrake) + Dot + text.Get(WealthText.RowKey(brake.Value)) : null,
                Cause = cause,
                Fix = fix,
            };
            return model with { Key = KeyOf(model) };
        }

        private static (CardChip Chip, string Status) StatusOf(HomeWealthInput h, TextFormatter text, CultureInfo culture)
        {
            float? above = HomeWealth.PointsAboveFloor(h.Class, h.GameWealth);
            if (above < 0f)
            {
                return (CardChip.Low, text.Get(WealthKeys.HomeStatusBelow, Missing(-above.Value, culture)));
            }
            if (h.Class == HomeClass.High)
            {
                return (CardChip.Ok, text.Get(WealthKeys.HomeStatusAbove, WealthText.Points(above.Value, culture)));
            }

            bool low = h.Class == HomeClass.Low;
            return HomeWealth.ReadyToMoveUp(h.Class, h.GameWealth)
                ? (CardChip.Ready, text.Get(low ? WealthKeys.HomeStatusReadyMiddle : WealthKeys.HomeStatusReadyHigh))
                : (CardChip.None, text.Get(low ? WealthKeys.HomeStatusToMiddle : WealthKeys.HomeStatusToHigh,
                    Missing(HomeWealth.PointsToMoveUp(h.Class, h.GameWealth) ?? 0f, culture)));
        }

        /// <summary>Points that are missing: never "0.0".</summary>
        private static string Missing(float points, CultureInfo culture) => WealthText.Points(Math.Max(0.1f, points), culture);

        private static (string Cause, string Fix) BrakeOf(HomeWealthInput h, WealthPart part, TextFormatter text, CultureInfo culture)
        {
            WealthCauses c = HomeWealth.Causes(h);
            string P(float points) => WealthText.Points(points, culture);
            (string, string) Both(string cause, string fix, params object[] args) => (text.Get(cause, args), text.Get(fix));

            switch (part.Row)
            {
                case WealthRow.Jobs:
                    return c.Jobs switch
                    {
                        JobsCause.NoWorkers => Both(WealthKeys.HomeCauseNoWorkers, WealthKeys.HomeFixNoWorkers),
                        JobsCause.Unemployed => Both(WealthKeys.HomeCauseUnemployed, WealthKeys.HomeFixUnemployed,
                            Rounding.Whole((1f - c.EmployedShare) * 100f), P(c.UnemployedPoints)),
                        _ => Both(WealthKeys.HomeCauseWeakJobs, WealthKeys.HomeFixWeakJobs, Rounding.Whole(c.JobProductivity), P(c.WeakJobsPoints)),
                    };
                case WealthRow.Health:
                    return Both(WealthKeys.HomeCauseHealth, WealthKeys.HomeFixHealth, h.Health, P(-part.Points));
                case WealthRow.Housing:
                    return c.Housing switch
                    {
                        HousingCause.Land => Both(WealthKeys.HomeCauseLand, WealthKeys.HomeFixLand, Rounding.Whole(h.LandAffordable), P(c.LandPoints)),
                        HousingCause.BuildingFloors => Both(WealthKeys.HomeCauseFloors, WealthKeys.HomeFixFloors, h.Floors, P(c.FloorsPoints)),
                        HousingCause.BuildingGarage => Both(WealthKeys.HomeCauseGarage, WealthKeys.HomeFixGarage, h.Floors, P(c.GaragePoints)),
                        HousingCause.BuildingShape => Both(WealthKeys.HomeCauseShape, WealthKeys.HomeFixShape, P(c.ShapePoints)),
                        HousingCause.BuildingLivability => Both(WealthKeys.HomeCauseLivability, WealthKeys.HomeFixLivability,
                            Rounding.Whole(h.Livability), P(c.LivabilityPoints)),
                        _ => (text.Get(WealthKeys.HomeCauseHousingOther, P(part.Points), P(part.Best)), null),
                    };
                case WealthRow.Taxes:
                    string fix = text.Get(WealthKeys.HomeFixTaxes, text.Get(WealthText.NameKey(h.Class)));
                    return part.Points < 0f
                        ? (text.Get(WealthKeys.HomeCauseTaxes, P(-part.Points)), fix)
                        : (text.Get(WealthKeys.HomeCauseTaxesPlus, P(part.Points), P(part.Best)), fix);
                default:
                    return Both(WealthKeys.HomeCauseCommute, WealthKeys.HomeFixCommute, Rounding.Whole(h.CommuteSeconds), P(-part.Points));
            }
        }

        private static string RiskTextOf(HomeWealthInput h, HomeRiskLine risk, TextFormatter text)
        {
            switch (risk?.Cause)
            {
                case RiskCause.Flood: return Soon(WealthKeys.RiskShortFlood);
                case RiskCause.NoRoad: return Soon(WealthKeys.RiskShortRoad);
                case RiskCause.NoRoute: return Soon(WealthKeys.RiskShortRoute);
                case RiskCause.LowLandValue: return Soon(WealthKeys.RiskShortLand);
                case RiskCause.LowDemand: return Soon(WealthKeys.RiskShortDemand);
                case RiskCause.CannotMoveDown: return text.Get(WealthKeys.RiskBannerNoDown);
                case RiskCause.WillMoveDown:
                    return text.Get(WealthKeys.RiskBannerDown, text.Get(h.Class == HomeClass.High ? WealthKeys.HomeNameMiddle : WealthKeys.HomeNameLow));
                default: return null;
            }

            string Soon(string cause) => text.Get(WealthKeys.RiskBannerSoon, text.Get(cause));
        }

        private static string KeyOf(HomeCardModel m)
        {
            var all = new List<string>
            {
                m.Class.ToString(), m.Title, m.ClassLabel, m.Wealth, m.WealthValue.ToString("0.0", CultureInfo.InvariantCulture), m.Chip.ToString(), m.Status,
                m.StatusTooltip, m.SumNote, m.RiskLevel?.ToString(), m.RiskText, m.BrakeTitle, m.Cause, m.Fix,
            };
            foreach (HomeCardRow r in m.Rows)
            {
                all.Add(r.Label);
                all.Add(r.Points);
                all.Add(r.CanWin);
                all.Add(r.IsBrake ? "1" : "0");
            }
            return string.Join("|", all);
        }
    }
}
