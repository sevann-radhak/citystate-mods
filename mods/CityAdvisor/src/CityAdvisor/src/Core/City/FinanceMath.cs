using System;
using System.Linq;

namespace CityAdvisor.src.Core.City
{
    public enum PayVerdict { Cash, Loan, CannotPay }

    /// <summary>How a price would be paid: with the cash, with an automatic loan, or not at all.</summary>
    public sealed record PaymentCheck(double Price, PayVerdict Verdict, double LoanAmount, double DebtAfter, double? DebtToGdpAfter, double Missing,
        double LoanMonthly = 0.0);

    /// <summary>How a spending weighs on the money: fine, the monthly balance turns negative, the cash lasts 6 months or less, or it cannot be paid.</summary>
    public enum MoneyRisk { Fine, Strain, Danger, CannotPay }

    /// <summary>The check of one spending: price and how it is paid, the monthly cost, the balance before and after, and the months of cash after.</summary>
    public sealed record SpendCheck(PaymentCheck Pay, double Monthly, double FlowNow, double FlowAfter, int? MonthsAfter, MoneyRisk Risk);

    /// <summary>Pure finance rules of the game, for the City tab and the plan texts.</summary>
    public static class FinanceMath
    {
        /// <summary>Budget: the interest of the debt each month is 0.5 % of it.</summary>
        public const double DebtMonthlyInterest = 0.005;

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
                double loanMonthly = loan * ((f.DebtRepaymentRate / 100.0) + DebtMonthlyInterest);
                return new PaymentCheck(price, PayVerdict.Loan, loan, debtAfter, ratio, 0.0, loanMonthly);
            }

            return new PaymentCheck(price, PayVerdict.CannotPay, 0.0, f.DebtTotal, f.DebtToGdp, price - (f.Balance + Room(f)));
        }

        /// <summary>
        /// The one rule of the mod for a spending: price and payment, monthly cost (plus what the new loan costs), the balance
        /// after and the months the cash and the loan room last. Null without finances or without any cost.
        /// </summary>
        public static SpendCheck Spend(FinanceSnapshot f, double price, double monthly)
        {
            if (f == null || (price <= 0.0 && monthly <= 0.0))
            {
                return null;
            }

            PaymentCheck pay = price > 0.0 ? Check(f, price) : null;
            double flowAfter = f.MonthlyCashFlow - monthly - (pay?.LoanMonthly ?? 0.0);
            int? months = flowAfter < 0.0
                ? (int)Math.Floor(Math.Max(0.0, f.Balance + Room(f) - Math.Max(0.0, price)) / -flowAfter)
                : (int?)null;
            MoneyRisk risk = pay?.Verdict == PayVerdict.CannotPay ? MoneyRisk.CannotPay
                : months.HasValue && months.Value <= WarningMonths ? MoneyRisk.Danger
                : flowAfter < 0.0 ? MoneyRisk.Strain
                : MoneyRisk.Fine;
            return new SpendCheck(pay, monthly, f.MonthlyCashFlow, flowAfter, months, risk);
        }

        /// <summary>
        /// How the monthly balance is made (Budget.CalculateMonthlyCashFlow): taxes minus services, debt payment, interest,
        /// inflation (the last three negative) and the fund, which is what is left.
        /// </summary>
        public static (double TaxesMinusServices, double DebtPayment, double Interest, double Inflation, double Fund) Parts(FinanceSnapshot f)
        {
            double taxes = f.TaxRevenue - f.ServiceCosts;
            double payment = -f.DebtPayment;
            double interest = -f.DebtInterest;
            double inflation = -f.InflationLoss;
            return (taxes, payment, interest, inflation, f.MonthlyCashFlow - (taxes + payment + interest + inflation));
        }

        /// <summary>Income of one point of the rate of a tax class (income is in proportion to the rate). Zero when the rate is zero.</summary>
        public static double TaxPerPoint(FinanceSnapshot f, TaxClass c)
        {
            TaxLine line = f?.Taxes.FirstOrDefault(t => t.Class == c);
            return line != null && line.Rate > 0f ? line.Income / line.Rate : 0.0;
        }
    }
}
