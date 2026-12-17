using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Planning;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>Builds the diagnosis of a capacity problem, with the numbers that the fix text needs about EXPAND.</summary>
    internal static class CapacityDiagnosis
    {
        public static Diagnosis Of(Severity severity, ProblemId problem, BuildingSnapshot b, params object[] args)
        {
            return new Diagnosis(severity, problem, args, b.CanExpand, b.FundingPercent)
            {
                // The game's EXPAND window shows the expected capacity now and after (Census.FillExpansionPrompt): the gain is the difference.
                ExpandPlaces = b.ExpandCapacity > b.ExpectedCapacity ? (b.ExpandCapacity - b.ExpectedCapacity) * b.PeoplePerUnit : 0f,
                MissingWorkers = b.Jobs > b.Workers ? (int)System.Math.Round(b.Jobs - b.Workers) : 0,
                ExpandWaste = b.CanExpand && !GameRules.ExpandIsSafe(b),
                ExpandPrice = b.ExpandPrice,
                CanAffordExpand = b.CanAffordExpand,
                ExpandWithLoan = b.ExpandWithLoan,
                // The game's cost of a lot is staff x cost per worker x budget; it grows with the places, so the new part is proportional.
                ExpandMonthly = b.ExpectedCapacity > 0f && b.ExpandCapacity > b.ExpectedCapacity ? b.MonthlyCost * (b.ExpandCapacity - b.ExpectedCapacity) / b.ExpectedCapacity : 0f,
                // LotData.GetServiceCost scales with budget / 100: from F to 100 it costs MonthlyCost x (100 - F) / F more.
                FundingMonthly = b.FundingPercent > 0f && b.FundingPercent < 100f ? b.MonthlyCost * (100f - b.FundingPercent) / b.FundingPercent : 0f,
            };
        }
    }
}
