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
    public sealed record SpendCheck(PaymentCheck Pay, double Monthly, double FlowNow, double FlowAfter, int? MonthsAfter, MoneyRisk Risk,
        bool Provisional = false);

    /// <summary>1.4.0 C1: the residential tax goal of the star (see <see cref="FinanceMath.ResidentialTaxGoal"/>).</summary>
    public sealed record TaxGoalRoom(float Target, float Rate, double PerPoint, int PointsToGoal);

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

        /// <summary>
        /// Whole months until cash + loan room is used up. Null when the cash flow is not negative. 2.7.0 C4: the flow counts the money of
        /// other mods (OtherModsIncome), so a deficit they cover has no months (see <see cref="CoveredByOtherMods"/>).
        /// </summary>
        public static int? MonthsOfCash(FinanceSnapshot f)
        {
            double flow = f.MonthlyCashFlow + f.OtherModsIncome;
            return flow >= 0 || f.Provisional
                ? (int?)null
                : (int)Math.Floor(Math.Max(0.0, f.Balance + Room(f)) / -flow);
        }

        /// <summary>
        /// 2.7.0 C4: the game's flow is negative, but the money of other mods makes it 0 or more. No months then: check this before
        /// <see cref="MonthsOfCash"/>, whose null is not "0 months".
        /// </summary>
        public static bool CoveredByOtherMods(FinanceSnapshot f) =>
            !f.Provisional && f.MonthlyCashFlow < 0 && f.MonthlyCashFlow + f.OtherModsIncome >= 0;

        /// <summary>
        /// The monthly interest rate of the debt (E10, 1.3.0): its interest over the debt. Without debt, the base game's 0.5 %.
        /// A mod that changes the interest is read from the game, not from the constant.
        /// </summary>
        public static double InterestRate(FinanceSnapshot f)
        {
            return f != null && f.DebtTotal > 0.0 ? f.DebtInterest / f.DebtTotal : DebtMonthlyInterest;
        }

        /// <summary>
        /// The spare cash advice (C1, 1.3.0). Null without advice: bankruptcy, a negative monthly balance, or no spare cash for a
        /// step when there is no fund to move. The cushion is 3 months of fixed costs (a choice of the mod).
        /// Cases, first that applies: pay back debt from the spare cash; invest the spare cash in the fund; move the fund to the debt.
        /// </summary>
        public static IdleCashAdvice IdleCash(FinanceSnapshot f, MilestoneGoalView taxGoal = null)
        {
            if (f == null || f.IsBankrupt || f.MonthlyCashFlow < 0.0 || f.ManualStep <= 0.0)
            {
                return null;
            }

            double debt = f.DebtTotal >= 1.0 ? f.DebtTotal : 0.0;   // G-08: a debt under 1 is no debt
            if (debt > 0.0 && f.DebtInterest <= 0.0)
            {
                return null;   // G-06: the tutorial waives the debt (no payment, no interest)
            }

            double cushion = IdleCushionMonths * (f.ServiceCosts + f.DebtPayment + f.DebtInterest);
            double spare = f.Balance - cushion;
            double inflationLoss = f.Balance * f.InflationRate / 100.0 / 12.0;
            double rate = InterestRate(f);

            TaxGoalRoom room = ResidentialTaxGoal(f, taxGoal);
            if (debt > 0.0 && spare >= f.ManualStep)
            {
                double amount = Math.Min(Math.Floor(spare / f.ManualStep) * f.ManualStep, debt);
                double gain = amount * (rate + f.DebtRepaymentRate / 100.0);
                return WithTax(IdleAdvice(IdleCase.Debt, amount, f.ManualStep, f, inflationLoss, gain), room, TaxPointsFor(room, gain));
            }

            // 1.4.0 C1: no debt, the residential tax goal of the star is open and the balance pays some points: lower the tax first.
            // The fund earns at most 2 % a year; the points move the city to the next star and raise the wealth of the homes.
            int taxPoints = debt <= 0.0 && spare > 0.0 ? TaxPointsFor(room, f.MonthlyCashFlow) : 0;
            if (taxPoints >= 1)
            {
                return WithTax(new IdleCashAdvice(IdleCase.Tax, 0.0, 0, 0.0, f.Balance, -taxPoints * room.PerPoint, inflationLoss,
                    rate * 12.0 * 100.0), room, taxPoints);
            }

            if (debt <= 0.0 && f.InvestStep > 0.0 && spare >= f.InvestStep && f.Reserves < f.ReserveMax)
            {
                double amount = Math.Min(Math.Floor(spare / f.InvestStep) * f.InvestStep, f.ReserveMax - f.Reserves);
                return IdleAdvice(IdleCase.Fund, amount, f.InvestStep, f, inflationLoss, 0.0);
            }

            if (debt > 0.0 && f.Reserves > 0.0 && f.WithdrawStep > 0.0)
            {
                // The fund earns up to 2 % a year (the game's reserve earnings); the debt costs its rate. Moving the money saves both.
                // The button takes min(step, fund) each time: whole presses, never more than the fund.
                double amount = Math.Min(f.Reserves, debt);
                double withdrawn = Math.Min(f.Reserves, Math.Ceiling(amount / f.WithdrawStep) * f.WithdrawStep);
                double saving = amount * (rate + (f.InflationRate - Math.Min(f.InflationRate, 2f)) / 1200.0);
                return IdleAdvice(IdleCase.FundDebt, amount, f.WithdrawStep, f, inflationLoss, saving)
                    with { PerPress = Math.Min(f.WithdrawStep, f.Reserves), Withdrawn = withdrawn };
            }

            return null;
        }

        /// <summary>Game key of the star goal "residential taxes at N % or less".</summary>
        public const string TaxGoalKey = "ms_taxes10";

        /// <summary>
        /// 1.4.0 C1: the residential tax goal of the star, when it is open: the goal's rate, the highest residential rate above it,
        /// the income of one point of the residential rates above the goal (income is in proportion to the rate) and the points
        /// to the goal. Null when the goal is met or unknown, or no residential rate is above it.
        /// </summary>
        public static TaxGoalRoom ResidentialTaxGoal(FinanceSnapshot f, MilestoneGoalView goal)
        {
            if (f?.Taxes == null || goal == null || goal.Met || goal.LabelKey != TaxGoalKey)
            {
                return null;
            }

            TaxLine[] over = f.Taxes
                .Where(t => t.Class is TaxClass.LowIncome or TaxClass.MiddleIncome or TaxClass.HighIncome && t.Rate > goal.Target && t.Rate > 0f)
                .ToArray();
            double perPoint = over.Sum(t => (double)t.Income / t.Rate);
            if (over.Length == 0 || perPoint <= 0.0)
            {
                return null;
            }

            float top = over.Max(t => t.Rate);
            return new TaxGoalRoom(goal.Target, top, perPoint, Math.Max(1, (int)Math.Ceiling(top - goal.Target - 0.001f)));
        }

        /// <summary>Whole points of residential tax that <paramref name="monthly"/> pays, at most the points to the goal.</summary>
        public static int TaxPointsFor(TaxGoalRoom room, double monthly)
        {
            return room == null || monthly <= 0.0 ? 0 : Math.Min(room.PointsToGoal, (int)Math.Floor(monthly / room.PerPoint));
        }

        private static IdleCashAdvice WithTax(IdleCashAdvice advice, TaxGoalRoom room, int points)
        {
            return room == null || points < 1
                ? advice
                : advice with { TaxPoints = points, TaxPerPoint = room.PerPoint, TaxTarget = room.Target, TaxRate = room.Rate };
        }

        /// <summary>Months of fixed costs kept as cash (the mod's choice for 1.3.0).</summary>
        public const int IdleCushionMonths = 3;

        private static IdleCashAdvice IdleAdvice(IdleCase kind, double amount, double step, FinanceSnapshot f, double inflationLoss, double monthlyGain)
        {
            return new IdleCashAdvice(kind, amount, (int)Math.Ceiling(amount / step), Math.Min(step, amount), f.Balance - amount,
                monthlyGain, inflationLoss, InterestRate(f) * 12.0 * 100.0);
        }

        public static bool IsHighDebt(FinanceSnapshot f)
        {
            return f.DebtReady && f.DebtTotal > HighDebtShare * f.DebtLimit;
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
                double loanMonthly = loan * ((f.DebtRepaymentRate / 100.0) + InterestRate(f));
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
            int? months = flowAfter < 0.0 && !f.Provisional
                ? (int)Math.Floor(Math.Max(0.0, f.Balance + Room(f) - Math.Max(0.0, price)) / -flowAfter)
                : (int?)null;
            MoneyRisk risk = pay?.Verdict == PayVerdict.CannotPay ? MoneyRisk.CannotPay
                : months.HasValue && months.Value <= WarningMonths ? MoneyRisk.Danger
                : flowAfter < 0.0 ? MoneyRisk.Strain
                : MoneyRisk.Fine;
            return new SpendCheck(pay, monthly, f.MonthlyCashFlow, flowAfter, months, risk, f.Provisional);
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

        /// <summary>
        /// Game rule (Economy.SectorInvestment, 1.5.0 P2): the investment of a business sector at a tax rate, 0 to 1.
        /// Each point above 2 % takes 1/160 of it.
        /// </summary>
        public static double SectorInvestment(double rate) => Math.Max(0.0, Math.Min(1.0, 1.0 - ((rate - 2.0) / 160.0)));

        /// <summary>Investment that one more point of a business tax takes from its sector (1/160 of it, while the sector is not at 0 or 1).</summary>
        public static double SectorInvestmentDrop(double rate) => SectorInvestment(rate) - SectorInvestment(rate + 1.0);

        /// <summary>Largest difference of the investment, 0 to 1, that still counts as the same formula (half a point).</summary>
        public const float InvestmentGap = 0.005f;

        /// <summary>
        /// Design 2.3 self-test: the game's Economy.SectorInvestment against the copy at the same tax rate. Null when the game
        /// value was not read (then the copy is the reserve).
        /// </summary>
        public static bool? InvestmentMatches(float? game, double rate)
        {
            if (game == null || float.IsNaN(game.Value))
            {
                return null;
            }

            return Math.Abs(game.Value - SectorInvestment(rate)) <= InvestmentGap;
        }

        /// <summary>
        /// Monthly income of the sovereign fund (Budget: reserveEarnings = reserves Ã— min(inflation, 2) / 100 / 12), 1.5.0 P2.
        /// </summary>
        public static double FundMonthlyGain(double reserves, double inflation) => reserves * Math.Min(inflation, 2.0) / 100.0 / 12.0;

        /// <summary>
        /// Points that the fund takes off the inflation (Budget: reserveInflationEffect = min(1, (reserves âˆ’ debt) / (6 Ã— tax revenue))).
        /// Zero while the reserves do not pass the debt. At most 1 point.
        /// </summary>
        public static double ReserveInflationEffect(double reserves, double debt, double taxRevenue)
        {
            if (reserves <= debt || taxRevenue <= 0.0)
            {
                return 0.0;
            }

            return Math.Min(1.0, (reserves - debt) / (6.0 * taxRevenue));
        }

        /// <summary>Income of one point of the rate of a tax class (income is in proportion to the rate). Zero when the rate is zero.</summary>

        public static double TaxPerPoint(FinanceSnapshot f, TaxClass c)
        {
            TaxLine line = f?.Taxes.FirstOrDefault(t => t.Class == c);
            return line != null && line.Rate > 0f ? line.Income / line.Rate : 0.0;
        }
    }
}
