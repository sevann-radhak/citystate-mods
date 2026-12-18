using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>
    /// Advice about the money of the city: bankruptcy, a negative monthly balance and high debt. It reads only the
    /// finance snapshot (see <see cref="FinanceMath"/>). Without finance data it gives no card.
    /// </summary>
    public sealed class FinanceAdvisor : IAdvisor
    {
        public IReadOnlyList<Advice> Evaluate(CitySnapshot city)
        {
            List<Advice> result = new();
            FinanceSnapshot f = city?.State?.Overview?.Finance;
            if (f == null)
            {
                return result;
            }

            if (f.IsBankrupt)
            {
                result.Add(Card("bankrupt", Severity.Critical, Impact.CityWide, TextKeys.FinanceBankruptTitle,
                    TextKeys.FinanceBankruptCause, TextKeys.FinanceBankruptFix, new MoneyArg((float)f.Balance)));
            }
            else if (f.MonthlyCashFlow < 0)
            {
                int months = FinanceMath.MonthsOfCash(f) ?? 0;
                Severity severity = months < FinanceMath.WarningMonths ? Severity.Warning : Severity.Watch;
                // When the taxes pay the services, the loss is the debt (payment and interest), not the taxes.
                string fix = f.TaxRevenue - f.ServiceCosts >= 0.0 ? TextKeys.FinanceNegativeFixDebt : TextKeys.FinanceNegativeFix;
                // G-13: with less than a month of cash the text says so, and the cause is not "0 months".
                string causeKey = f.Provisional ? TextKeys.FinanceNegativeCauseProvisional
                    : months == 0 ? TextKeys.FinanceNegativeCauseNow : TextKeys.FinanceNegativeCause;
                if (f.Provisional)
                {
                    severity = Severity.Watch;   // 1.3.0: no months of cash before the first new month after a load
                }
                result.Add(Card("negative", severity, Impact.Economy, TextKeys.FinanceNegativeTitle,
                    causeKey, fix, new MoneyArg((float)-f.MonthlyCashFlow), months,
                    new MoneyArg((float)f.DebtPayment), new MoneyArg((float)f.DebtInterest)) with
                {
                    ConsequenceKey = f.Provisional ? TextKeys.ConsequenceFinanceNegativeProvisional
                        : months == 0 ? TextKeys.ConsequenceFinanceNegativeNow : TextKeys.ConsequenceFinanceNegative,
                    NoteKey = TextKeys.FinanceNegativeNote,   // practice 3: stop in time
                });
            }

            if (FinanceMath.IsHighDebt(f))
            {
                result.Add(Card("debt", Severity.Warning, Impact.Economy, TextKeys.FinanceDebtTitle, TextKeys.FinanceDebtCause,
                    TextKeys.FinanceDebtFix, Rounding.Whole((float)(f.DebtTotal / f.DebtLimit * 100.0)),
                    new MoneyArg((float)f.DebtTotal), new MoneyArg((float)f.DebtLimit)) with { ConsequenceKey = TextKeys.ConsequenceFinanceDebt });
            }

            // At most one card about the spare cash (1.3.0, C1). Watch level: not a problem.
            IdleCashAdvice idle = FinanceMath.IdleCash(f);
            if (idle != null)
            {
                result.Add(IdleCard(f, idle));
            }
            return result;
        }

        private static Advice IdleCard(FinanceSnapshot f, IdleCashAdvice idle)
        {
            switch (idle.Case)
            {
                case IdleCase.Debt:
                    return Card("idleDebt", Severity.Watch, Impact.Economy, TextKeys.FinanceIdleDebtTitle, TextKeys.FinanceIdleDebtCause,
                        TextKeys.FinanceIdleDebtFix, new MoneyArg((float)idle.Amount), new MoneyArg((float)f.Balance),
                        new MoneyArg((float)f.DebtTotal), new MoneyArg((float)f.DebtInterest), new MoneyArg((float)idle.InflationLoss),
                        idle.Presses, new MoneyArg((float)idle.PerPress), new MoneyArg((float)idle.MonthlyGain),
                        new MoneyArg((float)idle.KeptCash), new GameTextRef("repay")) with { ConsequenceKey = TextKeys.FinanceIdleDebtConsequence };
                case IdleCase.Fund:
                    return Card("idleFund", Severity.Watch, Impact.Economy, TextKeys.FinanceIdleFundTitle, TextKeys.FinanceIdleFundCause,
                        TextKeys.FinanceIdleFundFix, new MoneyArg((float)idle.Amount), new MoneyArg((float)f.Balance),
                        Rounding.Whole(f.InflationRate), new MoneyArg((float)idle.InflationLoss), new MoneyArg((float)(idle.InflationLoss * 12.0)),
                        idle.Presses, new MoneyArg((float)idle.PerPress), new MoneyArg((float)idle.KeptCash), new GameTextRef("invest"))
                        with { ConsequenceKey = TextKeys.FinanceIdleFundConsequence };
                default:
                    return Card("fundDebt", Severity.Watch, Impact.Economy, TextKeys.FinanceFundDebtTitle, TextKeys.FinanceFundDebtCause,
                        TextKeys.FinanceFundDebtFix, new MoneyArg((float)f.Reserves), new MoneyArg((float)f.DebtTotal),
                        Rounding.Whole((float)idle.DebtRatePerYear), new MoneyArg((float)idle.Withdrawn), new MoneyArg((float)idle.MonthlyGain),
                        new GameTextRef("liquidate"), new MoneyArg((float)idle.Amount), new GameTextRef("repay"));
            }
        }

        private static Advice Card(string name, Severity severity, Impact impact, string title, string cause, string fix, params object[] args)
        {
            return new Advice
            {
                Id = "finance|" + name,
                Domain = AdviceDomain.Services,
                Severity = severity,
                TitleKey = title,
                CauseKey = cause,
                FixKey = fix,
                Args = args,
                AnyCategory = true,
                Impact = impact,
            };
        }
    }
}
