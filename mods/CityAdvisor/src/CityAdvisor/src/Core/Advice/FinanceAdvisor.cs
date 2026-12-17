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
                result.Add(Card("negative", severity, Impact.Economy, TextKeys.FinanceNegativeTitle,
                    TextKeys.FinanceNegativeCause, fix, new MoneyArg((float)-f.MonthlyCashFlow), months,
                    new MoneyArg((float)f.DebtPayment), new MoneyArg((float)f.DebtInterest)));
            }

            if (FinanceMath.IsHighDebt(f))
            {
                result.Add(Card("debt", Severity.Warning, Impact.Economy, TextKeys.FinanceDebtTitle, TextKeys.FinanceDebtCause,
                    TextKeys.FinanceDebtFix, Rounding.Whole((float)(f.DebtTotal / f.DebtLimit * 100.0)),
                    new MoneyArg((float)f.DebtTotal), new MoneyArg((float)f.DebtLimit)));
            }
            return result;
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
