using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>Builds the diagnosis of a capacity problem, with the numbers that the fix text needs about EXPAND.</summary>
    internal static class CapacityDiagnosis
    {
        public static Diagnosis Of(Severity severity, ProblemId problem, BuildingSnapshot b, params object[] args)
        {
            return new Diagnosis(severity, problem, args, b.CanExpand, b.FundingPercent)
            {
                ExpandPlaces = b.ExpandCapacity > b.Capacity ? (b.ExpandCapacity - b.Capacity) * b.PeoplePerUnit : 0f,
                ExpandPrice = b.ExpandPrice,
                CanAffordExpand = b.CanAffordExpand,
            };
        }
    }
}
