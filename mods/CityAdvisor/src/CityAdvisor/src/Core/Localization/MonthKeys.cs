using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>The forms of the texts with a number of months: "1 month" (".one") and "less than 1 month" (".zero").</summary>
    public static class MonthKeys
    {
        public const string ZeroSuffix = ".zero";

        /// <summary>The texts about how long the cash lasts: whole months, so 0 is "less than 1 month".</summary>
        private static readonly string[] WithZero =
        {
            TextKeys.CityVerdictUrgent, TextKeys.MoneyFirst, TextKeys.MoneyMonthsAfter, CoachKeys.TaxMonths,
            TextKeys.LotEventDamaged, TextKeys.LotEventHeld, // 1.8.0
        };

        private static readonly string[] WithOne = WithZero.Concat(new[]
        {
            TextKeys.TrendRising, TextKeys.CardFullIn, TextKeys.CauseFillingSoon, TextKeys.FinanceBankruptFixTax, TextKeys.FinanceBankruptFixWait,
            TextKeys.CityVerdictDeficit, TextKeys.FinanceNegativeCause, TextKeys.FinanceDebtFixRate, TextKeys.ConsequenceFinanceNegative,
            CoachKeys.DebtMonths, CoachKeys.EffectDebtSooner, CoachKeys.EffectDebtSoonerZero,
        }).ToArray();

        /// <summary>The key of the text for this number of months.</summary>
        public static string Of(string key, int months)
        {
            return months == 0 && WithZero.Contains(key) ? key + ZeroSuffix
                : months == 1 && WithOne.Contains(key) ? key + HealthKeys.OneSuffix
                : key;
        }

        /// <summary>Every key that this class adds, for the localization tests.</summary>
        public static IEnumerable<string> Keys => WithZero.Select(k => k + ZeroSuffix).Concat(WithOne.Select(k => k + HealthKeys.OneSuffix));
    }
}
