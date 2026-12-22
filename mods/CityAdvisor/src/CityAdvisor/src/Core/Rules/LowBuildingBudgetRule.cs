using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// The budget of one building (LotData.budget, set in the inspector) is below 100 %: its monthly cost and the quality of
    /// its service fall with it (G-03). Below 75 % is a warning, below 100 % is "watch". Utilities and depots do not use
    /// the budget. It comes after the staffing and capacity rules, so a missing worker or a full building is said first.
    /// The numbers are the building budget and the city funding of its group.
    /// </summary>
    public sealed class LowBuildingBudgetRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot b, CityState city)
        {
            if (!b.IsOpen || b.IsFleet || b.Category.IsUtility() || b.BuildingBudget >= Thresholds.BuildingBudgetWatch || b.BuildingBudget < 0f)
            {
                return null;
            }

            // 1.3.0: a budget of 75 % or more on a building that uses at most half of its places is a choice that saves money (the
            // budget advice may propose it): not a problem.
            if (b.BuildingBudget >= Thresholds.BuildingBudgetWarning && b.Capacity > 0f && b.Users <= b.Capacity * 0.5f)
            {
                return null;
            }

            object[] args = { Rounding.Whole(b.BuildingBudget), Rounding.Whole(b.FundingPercent) };
            Severity severity = b.BuildingBudget < Thresholds.BuildingBudgetWarning ? Severity.Warning : Severity.Watch;
            return new Diagnosis(severity, ProblemId.LowBuildingBudget, args)
            {
                // The cost is in proportion to the budget (LotData.GetServiceCost). At 0 % the full cost is unknown.
                BudgetMonthly = b.BuildingBudget > 0f ? b.MonthlyCost * (100f - b.BuildingBudget) / b.BuildingBudget : 0f,
            };
        }
    }
}
