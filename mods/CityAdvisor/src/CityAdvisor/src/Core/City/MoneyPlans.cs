using System;
using System.Linq;

namespace CityAdvisor.src.Core.City
{
    /// <summary>Raise every tax by <see cref="Points"/>: the monthly gain, and what is still missing when the raise is at its maximum.</summary>
    public sealed record TaxRaise(int Points, double Gain, double Missing);

    /// <summary>A change of the debt payment rate: from, to (percent), and the money per month that it frees or costs.</summary>
    public sealed record DebtRateChange(int From, int To, double Monthly);

    /// <summary>
    /// "How much" and "what it gives" of the money advice. Pure. Every number comes from the game's rules
    /// (GAME-MECHANICS-economy.md §1, §2 and §4): the income of a tax is in proportion to its rate, and the debt payment is debt × rate.
    /// The people of today are assumed: a higher tax later lowers the wealth and the jobs.
    /// </summary>
    public static class MoneyPlans
    {
        /// <summary>The most points that one piece of advice asks for (a choice of the mod): more at once hurts the homes and the businesses.</summary>
        public const int MaxTaxRaise = 5;

        /// <summary>At this rate the real income of a business is 0 (GetTaxMultiplier).</summary>
        public const float TaxCeiling = 45f;

        /// <summary>A bankrupt city aims at a positive cash within these months (a choice of the mod).</summary>
        public const int RecoveryMonths = 12;

        /// <summary>The points to add to every tax to get <paramref name="need"/> more each month. Null without tax data or without room.</summary>
        public static TaxRaise RaiseFor(FinanceSnapshot f, double need)
        {
            if (f == null || need <= 0.0)
            {
                return null;
            }

            TaxLine[] paid = f.Taxes.Where(t => t.Rate > 0f && t.Income > 0f).ToArray();
            double perPoint = paid.Sum(t => (double)t.Income / t.Rate);
            int room = paid.Length == 0 ? 0 : Math.Min(MaxTaxRaise, (int)Math.Floor(TaxCeiling - paid.Max(t => t.Rate)));
            if (perPoint <= 0.0 || room < 1)
            {
                return null;
            }

            int points = (int)Math.Min(room, Math.Ceiling(need / perPoint));
            double gain = points * perPoint;
            return new TaxRaise(points, gain, Math.Max(0.0, need - gain));
        }

        /// <summary>The payment rate that frees <paramref name="need"/> each month, or 0 % when it is not enough. Null when nothing is paid now.</summary>
        public static DebtRateChange LowerDebtRate(FinanceSnapshot f, double need)
        {
            if (f == null || need <= 0.0 || f.DebtRepaymentRate < 1 || f.DebtPayment <= 0.0)
            {
                return null;
            }

            double perPoint = f.DebtPayment / f.DebtRepaymentRate;
            int points = (int)Math.Min(f.DebtRepaymentRate, Math.Ceiling(need / perPoint));
            return new DebtRateChange(f.DebtRepaymentRate, f.DebtRepaymentRate - points, points * perPoint);
        }

        /// <summary>
        /// A higher payment rate that takes about half of the positive monthly balance, and 1 point at least. Null when the balance
        /// cannot pay 1 point.
        /// </summary>
        public static DebtRateChange RaiseDebtRate(FinanceSnapshot f)
        {
            double perPoint = (f?.DebtTotal ?? 0.0) / 100.0;
            if (perPoint <= 0.0 || f.Provisional || perPoint >= f.MonthlyCashFlow || f.DebtRepaymentRate >= 100)
            {
                return null;
            }

            int points = (int)Math.Min(100 - f.DebtRepaymentRate, Math.Max(1.0, Math.Floor(f.MonthlyCashFlow / 2.0 / perPoint)));
            return new DebtRateChange(f.DebtRepaymentRate, f.DebtRepaymentRate + points, points * perPoint);
        }

        /// <summary>Months until the debt is at <paramref name="share"/> (0 to 1) of today, at a payment rate. Null at 0 %: it never gets there.</summary>
        public static int? MonthsToShare(double share, int rate)
        {
            if (rate <= 0 || share <= 0.0)
            {
                return null;
            }

            return rate >= 100 || share >= 1.0
                ? 1
                : Math.Max(1, (int)Math.Ceiling(Math.Log(share) / Math.Log(1.0 - (rate / 100.0))));
        }

        /// <summary>
        /// Wealth that each point less of a home tax gives to a home of this productivity: the rate weighs 0.6 of the tax score
        /// (the work place has the rest), 45 % is a score of 0, and the wealth takes 0.7 × productivity of the score.
        /// </summary>
        public static float WealthPerTaxPoint(float productivity) => 0.7f * (0.6f * 100f / 45f) * productivity / 100f;
    }
}
