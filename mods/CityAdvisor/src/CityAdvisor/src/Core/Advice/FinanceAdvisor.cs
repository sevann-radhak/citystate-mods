using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using System;
using System.Collections.Generic;
using System.Linq;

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
                (string bankruptFix, object[] numbers) = BankruptFix(f);
                result.Add(Card("bankrupt", Severity.Critical, Impact.CityWide, TextKeys.FinanceBankruptTitle,
                    TextKeys.FinanceBankruptCause, bankruptFix, new object[] { new MoneyArg((float)f.Balance) }.Concat(numbers).ToArray()));
            }
            else if (f.MonthlyCashFlow < 0 && !f.Provisional)   // 1.3.0: no card before the game confirms the balance
            {
                int months = FinanceMath.MonthsOfCash(f) ?? 0;
                Severity severity = months < FinanceMath.WarningMonths ? Severity.Warning : Severity.Watch;
                // 1.3.2 F11: with no residents nobody pays the taxes: a tax rise is no fix. Only with population 0 read (null: as before).
                (string fix, object[] numbers) = city.State.Population == 0
                    ? (TextKeys.FinanceNegativeFixEmpty, Array.Empty<object>())
                    : NegativeFix(f);
                // G-13: with less than a month of cash the text says so, and the cause is not "0 months".
                string causeKey = months == 0 ? TextKeys.FinanceNegativeCauseNow : MonthKeys.Of(TextKeys.FinanceNegativeCause, months);
                result.Add(Card("negative", severity, Impact.Economy, TextKeys.FinanceNegativeTitle,
                    causeKey, fix, new object[] { new MoneyArg((float)-f.MonthlyCashFlow), months,
                    new MoneyArg((float)f.DebtPayment), new MoneyArg((float)f.DebtInterest) }.Concat(numbers).ToArray()) with
                {
                    ConsequenceKey = months == 0 ? TextKeys.ConsequenceFinanceNegativeNow : MonthKeys.Of(TextKeys.ConsequenceFinanceNegative, months),
                    NoteKey = TextKeys.FinanceNegativeNote,   // practice 3: stop in time
                });
            }

            if (FinanceMath.IsHighDebt(f))
            {
                DebtRateChange raise = MoneyPlans.RaiseDebtRate(f);
                int toHalf = raise == null ? 0 : MoneyPlans.MonthsToShare(FinanceMath.HighDebtShare * f.DebtLimit / f.DebtTotal, raise.To) ?? 0;
                object[] numbers = raise == null ? Array.Empty<object>() : new object[] { raise.From, raise.To, new MoneyArg((float)raise.Monthly), toHalf };
                result.Add(Card("debt", Severity.Warning, Impact.Economy, TextKeys.FinanceDebtTitle, TextKeys.FinanceDebtCause,
                    raise == null ? TextKeys.FinanceDebtFix : MonthKeys.Of(TextKeys.FinanceDebtFixRate, toHalf), new object[] { Rounding.Whole((float)(f.DebtTotal / f.DebtLimit * 100.0)),
                    new MoneyArg((float)f.DebtTotal), new MoneyArg((float)f.DebtLimit) }.Concat(numbers).ToArray()) with { ConsequenceKey = TextKeys.ConsequenceFinanceDebt });
            }

            // At most one card about the spare cash (1.3.0, C1). Watch level: not a problem.
            MilestoneGoalView taxGoal = city.State.Overview.Milestones?.Goals?.FirstOrDefault(g => g.LabelKey == FinanceMath.TaxGoalKey);
            IdleCashAdvice idle = FinanceMath.IdleCash(f, taxGoal);
            if (idle != null)
            {
                result.Add(IdleCard(f, idle));
            }
            return result;
        }

        /// <summary>
        /// The fix of a negative balance and its numbers, from {4}. When the taxes pay the services, the loss is the debt: a lower
        /// payment rate. Else, the points to raise. Without those data, the texts without numbers.
        /// </summary>
        private static (string Key, object[] Args) NegativeFix(FinanceSnapshot f)
        {
            double need = -f.MonthlyCashFlow;
            bool debtLoss = f.TaxRevenue - f.ServiceCosts >= 0.0;
            DebtRateChange lower = debtLoss ? MoneyPlans.LowerDebtRate(f, need) : null;
            if (lower != null)
            {
                var after = new MoneyArg((float)(f.MonthlyCashFlow + lower.Monthly));
                int? slower = MoneyPlans.MonthsToShare(0.5, lower.To);
                return slower.HasValue
                    ? (TextKeys.FinanceNegativeFixDebtRate, new object[] { lower.From, lower.To, after, slower.Value, MoneyPlans.MonthsToShare(0.5, lower.From) ?? 0 })
                    : (TextKeys.FinanceNegativeFixDebtStop, new object[] { lower.From, after });
            }

            TaxRaise raise = MoneyPlans.RaiseFor(f, need);
            if (raise == null)
            {
                return (debtLoss ? TextKeys.FinanceNegativeFixDebt : TextKeys.FinanceNegativeFix, Array.Empty<object>());
            }

            return raise.Missing > 0.0
                ? (TextKeys.FinanceNegativeFixTaxPart, new object[] { raise.Points, new MoneyArg((float)raise.Gain), new MoneyArg((float)raise.Missing) })
                : (TextKeys.FinanceNegativeFixTax, new object[] { raise.Points, new MoneyArg((float)(f.MonthlyCashFlow + raise.Gain)) });
        }

        /// <summary>The fix of a bankrupt city and its numbers, from {1}: a positive cash within <see cref="MoneyPlans.RecoveryMonths"/> months.</summary>
        private static (string Key, object[] Args) BankruptFix(FinanceSnapshot f)
        {
            if (f.Provisional)
            {
                return (TextKeys.FinanceBankruptFix, Array.Empty<object>());   // No numbers before the game confirms the balance
            }

            double hole = Math.Max(0.0, -f.Balance);
            double need = (hole / MoneyPlans.RecoveryMonths) - f.MonthlyCashFlow;
            if (need <= 0.0 && f.MonthlyCashFlow > 0.0)
            {
                int wait = MonthsFor(hole, f.MonthlyCashFlow);
                return (MonthKeys.Of(TextKeys.FinanceBankruptFixWait, wait), new object[] { new MoneyArg((float)f.MonthlyCashFlow), wait });
            }

            TaxRaise raise = MoneyPlans.RaiseFor(f, need);
            if (raise == null)
            {
                return (TextKeys.FinanceBankruptFix, Array.Empty<object>());
            }

            double after = f.MonthlyCashFlow + raise.Gain;
            return raise.Missing > 0.0
                ? (TextKeys.FinanceBankruptFixTaxPart, new object[] { raise.Points, new MoneyArg((float)raise.Gain), new MoneyArg((float)raise.Missing), MoneyPlans.RecoveryMonths })
                : (MonthKeys.Of(TextKeys.FinanceBankruptFixTax, MonthsFor(hole, after)), new object[] { raise.Points, new MoneyArg((float)after), MonthsFor(hole, after) });
        }

        private static int MonthsFor(double hole, double flow) => flow <= 0.0 ? MoneyPlans.RecoveryMonths : Math.Max(1, (int)Math.Ceiling(hole / flow));

        private static Advice IdleCard(FinanceSnapshot f, IdleCashAdvice idle)
        {
            switch (idle.Case)
            {
                case IdleCase.Debt:
                    // 1.4.0 C1: with the residential tax goal open, the fix says how many points the monthly gain pays (one model).
                    return Card("idleDebt", Severity.Watch, Impact.Economy, TextKeys.FinanceIdleDebtTitle, TextKeys.FinanceIdleDebtCause,
                        idle.TaxPoints >= 1 ? HealthKeys.Counted(TextKeys.FinanceIdleDebtFixTax, idle.TaxPoints) : TextKeys.FinanceIdleDebtFix,
                        new MoneyArg((float)idle.Amount), new MoneyArg((float)f.Balance),
                        new MoneyArg((float)f.DebtTotal), new MoneyArg((float)f.DebtInterest), new MoneyArg((float)idle.InflationLoss),
                        idle.Presses, new MoneyArg((float)idle.PerPress), new MoneyArg((float)idle.MonthlyGain),
                        new MoneyArg((float)idle.KeptCash), new GameTextRef("repay"), idle.TaxPoints, new MoneyArg((float)idle.TaxPerPoint),
                        Rounding.Whole(idle.TaxTarget)) with { ConsequenceKey = TextKeys.FinanceIdleDebtConsequence };
                case IdleCase.Tax:
                    return Card("idleTax", Severity.Watch, Impact.Economy, TextKeys.FinanceIdleTaxTitle, TextKeys.FinanceIdleTaxCause,
                        HealthKeys.Counted(TextKeys.FinanceIdleTaxFix, idle.TaxPoints), new MoneyArg((float)f.Balance),
                        new MoneyArg((float)f.MonthlyCashFlow), Rounding.Whole(idle.TaxRate), Rounding.Whole(idle.TaxTarget), idle.TaxPoints,
                        new MoneyArg((float)idle.TaxPerPoint), new MoneyArg((float)(f.MonthlyCashFlow + idle.MonthlyGain)));
                case IdleCase.Fund:
                    // 1.5.0 P2e: the monthly gain of the fund with the money moved in, and the inflation it takes off (up to 1 point).
                    double reservesAfter = f.Reserves + idle.Amount;
                    return Card("idleFund", Severity.Watch, Impact.Economy, TextKeys.FinanceIdleFundTitle, TextKeys.FinanceIdleFundCause,
                        TextKeys.FinanceIdleFundFix, new MoneyArg((float)idle.Amount), new MoneyArg((float)f.Balance),
                        Rounding.Whole(f.InflationRate), new MoneyArg((float)idle.InflationLoss), new MoneyArg((float)(idle.InflationLoss * 12.0)),
                        idle.Presses, new MoneyArg((float)idle.PerPress), new MoneyArg((float)idle.KeptCash), new GameTextRef("invest"))
                        with
                        {
                            ConsequenceKey = TextKeys.FinanceIdleFundConsequence,
                            FixAfter = new List<TextRef>
                            {
                                new TextRef(TextKeys.FinanceIdleFundGain, new MoneyArg((float)reservesAfter),
                                    new MoneyArg((float)FinanceMath.FundMonthlyGain(reservesAfter, f.InflationRate)), Rounding.Whole(Math.Min(f.InflationRate, 2f))),
                            },
                        };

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
