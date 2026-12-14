using ServiceFinder.src.Core.Analysis;
using System;

namespace ServiceFinder.src.Core.Localization
{
    /// <summary>Texts of the trend, cost and sort/filter controls, built from keys. Pure logic.</summary>
    public sealed class InsightTexts
    {
        private readonly TextFormatter text;

        public InsightTexts(TextFormatter text)
        {
            this.text = text ?? throw new ArgumentNullException(nameof(text));
        }

        /// <summary>Glyphs for the trend arrows. The game decides which set its font can show.</summary>
        public readonly struct ArrowSet
        {
            public ArrowSet(string up, string down, string flat)
            {
                Up = up;
                Down = down;
                Flat = flat;
            }

            public string Up { get; }
            public string Down { get; }
            public string Flat { get; }

            public static ArrowSet Unicode => new("↑", "↓", "→");
            public static ArrowSet Ascii => new("+", "-", "=");
        }

        /// <summary>Arrows used by <see cref="Arrow"/>. Unicode unless the game font lacks the glyphs.</summary>
        public ArrowSet Arrows { get; set; } = ArrowSet.Unicode;

        /// <summary>Arrow next to the usage of a building: up = filling, down = emptying, flat = stable.</summary>
        public string Arrow(UsageTrend trend)
        {
            if (!trend.Known)
            {
                return string.Empty;
            }

            return trend.IsRising ? Arrows.Up : trend.IsFalling ? Arrows.Down : Arrows.Flat;
        }

        /// <summary>Trend line, e.g. "+8 %/month · full in ~2 months", "Stable", or "Needs 2 months of data".</summary>
        public string Trend(UsageTrend trend)
        {
            if (!trend.Known)
            {
                return text.Get(TextKeys.TrendUnknown);
            }

            if (trend.IsStable)
            {
                return text.Get(TextKeys.TrendStable);
            }

            string percent = SignedPercent(trend.ChangePerMonth);
            return trend.IsRising && trend.MonthsToFull.HasValue
                ? trend.MonthsToFull.Value == 0
                    ? text.Get(TextKeys.TrendRisingNow, percent)
                    : text.Get(TextKeys.TrendRising, percent, trend.MonthsToFull.Value)
                : text.Get(TextKeys.TrendFalling, percent);
        }

        /// <summary>Cost line; the caller formats the money values with the game's money format.</summary>
        public string Cost(string monthly, string perUser)
        {
            return text.Get(TextKeys.CostValue, monthly, perUser);
        }

        public string Expensive()
        {
            return text.Get(TextKeys.InsightExpensive);
        }

        /// <summary>Short text of a category card: "full in ~3 mo".</summary>
        public string FullIn(int months)
        {
            return text.Get(TextKeys.CardFullIn, months);
        }

        public string SortName(BuildingSort sort)
        {
            return text.Get(sort switch
            {
                BuildingSort.Cost => TextKeys.SortCost,
                BuildingSort.Trend => TextKeys.SortTrend,
                BuildingSort.Name => TextKeys.SortName,
                _ => TextKeys.SortUsage,
            });
        }

        public string FilterName(BuildingFilter filter)
        {
            return text.Get(filter switch
            {
                BuildingFilter.Problems => TextKeys.FilterProblems,
                BuildingFilter.Full => TextKeys.FilterFull,
                BuildingFilter.Closed => TextKeys.FilterClosed,
                _ => TextKeys.FilterAll,
            });
        }

        public string SortLabel => text.Get(TextKeys.SortLabel);
        public string FilterLabel => text.Get(TextKeys.FilterLabel);

        /// <summary>The change as a signed whole percent, e.g. "+8" or "-3".</summary>
        private string SignedPercent(float share)
        {
            int percent = (int)Math.Round(share * 100f, MidpointRounding.AwayFromZero);
            return (percent > 0 ? "+" : string.Empty) + percent.ToString(text.Culture);
        }
    }
}
