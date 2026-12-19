using System;
using System.Globalization;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>The numbers and names that the home card (P1), the class outlook (P2) and the homes at risk (P3) share.</summary>
    public static class WealthText
    {
        private const string Minus = "\u2212";

        /// <summary>One decimal, without a plus sign: "41.6". A value that rounds to 0 has no sign.</summary>
        public static string Points(float value, CultureInfo culture)
        {
            double r = Math.Round((double)value, 1, MidpointRounding.AwayFromZero);
            return (r < 0 ? Minus : string.Empty) + Math.Abs(r).ToString("0.0", culture);
        }

        /// <summary>One decimal with its sign: "+19.0", "−7.0", "0.0".</summary>
        public static string Signed(float value, CultureInfo culture)
        {
            return (Math.Round((double)value, 1, MidpointRounding.AwayFromZero) > 0 ? "+" : string.Empty) + Points(value, culture);
        }

        /// <summary>A whole number with its sign and grouping: "+1,200", "−35", "0".</summary>
        public static string SignedWhole(float value, CultureInfo culture)
        {
            int whole = Rounding.Whole(value);
            return whole > 0 ? "+" + whole.ToString("N0", culture) : whole < 0 ? Minus + (-whole).ToString("N0", culture) : "0";
        }

        /// <summary>The daily step of a demand: one decimal below 10, whole from there.</summary>
        public static string Step(float value, CultureInfo culture)
        {
            return Math.Abs(value) < 10f ? Signed(value, culture) : SignedWhole(value, culture);
        }

        /// <summary>"30 days" below 60 days, "3 months" from there.</summary>
        public static TextRef Duration(float days)
        {
            return days < 60f
                ? new TextRef(WealthKeys.ClassDays, Math.Max(1, Rounding.Whole(days)))
                : new TextRef(WealthKeys.ClassMonths, Rounding.Whole(days / 30f));
        }

        public static string RowKey(WealthRow row) => row switch
        {
            WealthRow.Jobs => WealthKeys.HomeRowJobs,
            WealthRow.Health => WealthKeys.HomeRowHealth,
            WealthRow.Housing => WealthKeys.HomeRowHousing,
            WealthRow.Taxes => WealthKeys.HomeRowTaxes,
            _ => WealthKeys.HomeRowCommute,
        };

        /// <summary>"middle income": the class inside a sentence.</summary>
        public static string NameKey(HomeClass c) => c switch
        {
            HomeClass.Low => WealthKeys.HomeNameLow,
            HomeClass.Middle => WealthKeys.HomeNameMiddle,
            _ => WealthKeys.HomeNameHigh,
        };

        public static string FixKey(HomeClass c) => c switch
        {
            HomeClass.Low => WealthKeys.ClassFixLow,
            HomeClass.Middle => WealthKeys.ClassFixMiddle,
            _ => WealthKeys.ClassFixHigh,
        };

        public static TaxClass TaxOf(HomeClass c) => c switch
        {
            HomeClass.Low => TaxClass.LowIncome,
            HomeClass.Middle => TaxClass.MiddleIncome,
            _ => TaxClass.HighIncome,
        };

        /// <summary>The home class of a demand line. Null for a business.</summary>
        public static HomeClass? HomeOf(TaxClass c) => c switch
        {
            TaxClass.LowIncome => HomeClass.Low,
            TaxClass.MiddleIncome => HomeClass.Middle,
            TaxClass.HighIncome => HomeClass.High,
            _ => (HomeClass?)null,
        };
    }
}
