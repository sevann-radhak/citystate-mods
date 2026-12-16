using System;

namespace CityAdvisor.src.Core.City
{
    public enum FinanceVerdict { Surplus, Deficit, Urgent }

    /// <summary>How the finances read at a glance: earns or loses money, and how big the debt is. Pure logic.</summary>
    public static class FinanceView
    {
        /// <summary>Urgent: bankrupt, or a negative flow and money for 6 months or less. Deficit: a negative flow. Else Surplus.</summary>
        public static FinanceVerdict Verdict(FinanceSnapshot f)
        {
            if (f.IsBankrupt)
            {
                return FinanceVerdict.Urgent;
            }

            if (f.MonthlyCashFlow >= 0)
            {
                return FinanceVerdict.Surplus;
            }

            int? months = FinanceMath.MonthsOfCash(f);
            return months.HasValue && months.Value <= FinanceMath.WarningMonths ? FinanceVerdict.Urgent : FinanceVerdict.Deficit;
        }

        /// <summary>Percent of the service costs that the taxes pay. Null when the service costs are not positive.</summary>
        public static int? TaxCover(FinanceSnapshot f)
        {
            return f.ServiceCosts <= 0 ? (int?)null : (int)Math.Round(f.TaxRevenue / f.ServiceCosts * 100.0);
        }

        /// <summary>Share of the debt limit in use: under 30 % good, under 50 % fair, else bad (the game warns above 50 %).</summary>
        public static Mood DebtLevel(FinanceSnapshot f)
        {
            float? share = DebtShareOfLimit(f);
            return !share.HasValue ? Mood.Neutral : share.Value < 0.3f ? Mood.Good : share.Value < 0.5f ? Mood.Fair : Mood.Bad;
        }

        /// <summary>Debt over the debt limit, 0 to 1 or more. Null without a limit.</summary>
        public static float? DebtShareOfLimit(FinanceSnapshot f)
        {
            return f.DebtLimit <= 0 ? (float?)null : (float)(f.DebtTotal / f.DebtLimit);
        }

        /// <summary>Share of the tax income that one class pays. 0 without tax income.</summary>
        public static float TaxShare(FinanceSnapshot f, TaxLine tax)
        {
            return f.TaxRevenue <= 0 ? 0f : (float)(tax.Income / f.TaxRevenue);
        }
    }
}
