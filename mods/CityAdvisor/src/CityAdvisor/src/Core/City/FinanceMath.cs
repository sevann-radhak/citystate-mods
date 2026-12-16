using System;

namespace CityAdvisor.src.Core.City
{
    public enum PayVerdict { Cash, Loan, CannotPay }

    /// <summary>How a price would be paid: with the cash, with an automatic loan, or not at all.</summary>
    public sealed record PaymentCheck(double Price, PayVerdict Verdict, double LoanAmount, double DebtAfter, double? DebtToGdpAfter, double Missing);

    /// <summary>Pure finance rules of the game, for the City tab and the plan texts.</summary>
    public static class FinanceMath
    {
        /// <summary>MainInterface.UpdateBalance: the debt icon shows above 50 % of the limit.</summary>
        public const double HighDebtShare = 0.5;

        /// <summary>A negative cash flow with less cash than this many months is a warning.</summary>
        public const int WarningMonths = 6;

        /// <summary>Loan room the game can still give: zero when the automatic loan is off.</summary>
        public static double Room(FinanceSnapshot f) => f.AutoLoan ? f.AutoLoanRoom : 0.0;

        /// <summary>Whole months until cash + loan room is used up. Null when the cash flow is not negative.</summary>
        public static int? MonthsOfCash(FinanceSnapshot f)
        {
            return f.MonthlyCashFlow >= 0
                ? (int?)null
                : (int)Math.Floor(Math.Max(0.0, f.Balance + Room(f)) / -f.MonthlyCashFlow);
        }

        public static bool IsHighDebt(FinanceSnapshot f)
        {
            return f.DebtLimit > 0 && f.DebtTotal > HighDebtShare * f.DebtLimit;
        }

        /// <summary>The game's CanAfford and TriggerAutoLoan. Null when f is null or the price is not positive.</summary>
        public static PaymentCheck Check(FinanceSnapshot f, double price)
        {
            if (f == null || price <= 0.0)
            {
                return null;
            }

            if (price <= f.Balance)
            {
                return new PaymentCheck(price, PayVerdict.Cash, 0.0, f.DebtTotal, f.DebtToGdp, 0.0);
            }

            if (f.AutoLoan && price <= f.Balance + f.AutoLoanRoom)
            {
                double step = Math.Max(f.AutoLoanStep, 1.0);
                double loan = Math.Min(Math.Ceiling((price - f.Balance) / step), Math.Floor(f.AutoLoanRoom / step)) * step;
                double debtAfter = f.DebtTotal + loan;
                double? ratio = f.ModeledGdp > 0 ? debtAfter / f.ModeledGdp * 100.0 : (double?)null;
                return new PaymentCheck(price, PayVerdict.Loan, loan, debtAfter, ratio, 0.0);
            }

            return new PaymentCheck(price, PayVerdict.CannotPay, 0.0, f.DebtTotal, f.DebtToGdp, price - (f.Balance + Room(f)));
        }
    }
}
