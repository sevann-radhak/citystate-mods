using System.Collections.Generic;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>The default rule list. The order is the priority: keep it in one place.</summary>
    public static class DefaultRules
    {
        public static IEnumerable<IDiagnosisRule> Create()
        {
            yield return new UnderConstructionRule();
            yield return new UpgradingRule();
            yield return new VacantRule();
            yield return new AbandonedRule();
            yield return new BankruptRule();
            yield return new NoRoadRule();
            yield return new FloodedRule();
            yield return new ClosingRiskRule();
            yield return new SwitchedOffRule();
            yield return new OpenUtilityRule();
            yield return new FleetRule();
            yield return new NoWorkerRouteRule();
            yield return new ExpensesRule();
            yield return new NoWorkersRule();
            yield return new FewWorkersRule();
            yield return new OverCapacityRule();
            yield return new FullRule();
            yield return new NearlyFullRule();
            yield return new FillingSoonRule();
            yield return new LowBuildingBudgetRule();
            yield return new WatchRule();
        }
    }
}
