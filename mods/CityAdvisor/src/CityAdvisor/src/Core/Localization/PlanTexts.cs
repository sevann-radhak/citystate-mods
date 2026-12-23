using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// Texts of the "Plan" proposal of a service card: why the site, the distance gain, what to build, the cost
    /// and the effect on the budget. Numbers are whole numbers. Pure logic, so the tests cover it.
    /// </summary>
    public sealed class PlanTexts
    {
        private readonly TextFormatter text;
        private readonly Func<CoverageService, string> nameOf;
        private readonly Func<float, string> money;

        /// <param name="text">Formatter with the current language.</param>
        /// <param name="nameOf">The game's name of a service.</param>
        /// <param name="money">The game's money text of a value.</param>
        public PlanTexts(TextFormatter text, Func<CoverageService, string> nameOf, Func<float, string> money)
        {
            this.text = text ?? throw new ArgumentNullException(nameof(text));
            this.nameOf = nameOf;
            this.money = money ?? throw new ArgumentNullException(nameof(money));
        }

        public string ShowButton => text.Get(CoverageKeys.PlanShow);

        public string HideButton => text.Get(CoverageKeys.PlanHide);

        /// <summary>Marker label of the proposed place, e.g. "Build Elementary School here".</summary>
        public string BuildHere(CoverageService service)
        {
            return text.Get(CoverageKeys.BuildHere, ServiceName(service));
        }

        /// <summary>The proposal lines: title, why, distance, what to build, cost, cash flow and its warning.</summary>
        public IReadOnlyList<string> Lines(CoverageService service, AdvicePlan plan)
        {
            string name = ServiceName(service);
            bool fire = service == CoverageService.Fire;   // 1.7.1: buildings, not people
            SitePlan site = plan.Site;
            BuildingAdvice building = plan.Building;
            var lines = new List<string>
            {
                text.Get(CoverageKeys.PlanTitle, name),
                plan.Relief != null
                    ? text.Get(CoverageKeys.PlanRelief, Rounding.Whole(plan.Relief.NewUsage * 100f))
                    : text.Get(FireKeys.Of(plan.ForUnserved ? CoverageKeys.PlanWhy : CoverageKeys.PlanWhyFull, fire),
                        site.CoveredLots, site.TotalGapLots, name, Rounding.Whole(site.CoveredShare * 100f)),
            };

            // Without any building there is no distance to compare.
            if (site.AvgDistanceBefore > 0f)
            {
                lines.Add(text.Get(CoverageKeys.PlanDistance, Rounding.Whole(site.AvgDistanceBefore), Rounding.Whole(site.AvgDistanceAfter), name));
            }

            lines.Add(text.Get(FireKeys.Of(CoverageKeys.PlanBuild, fire), building.People, building.Workers, building.Blocks));
            lines.Add(text.Get(CoverageKeys.PlanCost, money(building.MonthlyCost), Rounding.Whole(building.ShareOfServiceSpend * 100f)));
            if (plan.CashFlow.HasValue)
            {
                float after = plan.CashFlow.Value - building.MonthlyCost - (float)(plan.Payment?.LoanMonthly ?? 0.0);
                lines.Add(text.Get(CoverageKeys.PlanCashFlow, money(plan.CashFlow.Value), money(after)));
                if (after < 0f)
                {
                    lines.Add(text.Get(plan.CashFlow.Value < 0f ? CoverageKeys.PlanStillNegative : CoverageKeys.PlanNegative));
                }
            }

            AddPayment(lines, plan.Payment);
            return lines;
        }

        /// <summary>The price of the building (a minimum: the text says "about") and how it would be paid.</summary>
        private void AddPayment(List<string> lines, PaymentCheck payment)
        {
            if (payment == null)
            {
                return;
            }

            lines.Add(text.Get(TextKeys.PlanPrice, money((float)payment.Price)));
            switch (payment.Verdict)
            {
                case PayVerdict.Cash:
                    lines.Add(text.Get(TextKeys.PlanPayCash));
                    break;
                case PayVerdict.Loan:
                    lines.Add(text.Get(TextKeys.PlanPayLoan, money((float)payment.DebtAfter),
                        payment.DebtToGdpAfter.HasValue ? Rounding.Whole((float)payment.DebtToGdpAfter.Value).ToString() : "\u2014",
                        money((float)payment.LoanMonthly)));
                    break;
                default:
                    lines.Add(text.Get(TextKeys.PlanPayNo, money((float)payment.Missing)));
                    break;
            }
        }

        private string ServiceName(CoverageService service)
        {
            string name = nameOf?.Invoke(service);
            return string.IsNullOrEmpty(name) ? service.ToString() : name;
        }
    }
}
