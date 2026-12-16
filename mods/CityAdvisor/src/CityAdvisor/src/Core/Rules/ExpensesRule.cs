using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Planning;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// The game's Expenses alert (MainInterface.FindLotAlert): users plus one block below a quarter of the capacity with
    /// all workers, and at least one home subscribed. Money only: nobody loses service. Utilities have their own check.
    /// </summary>
    public sealed class ExpensesRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot b, CityState city)
        {
            if (!b.IsOpen || b.IsFleet || b.Category.IsUtility() || !b.HasSubscribers || b.ExpectedCapacity <= 0f)
            {
                return null;
            }

            return GameRules.IsOversized(b.Users, b.BlockCapacity, b.ExpectedCapacity)
                ? Diagnosis.Warning(ProblemId.Expenses, Rounding.Whole(b.ShownUsers), Rounding.Whole(b.ExpectedCapacity * b.PeoplePerUnit))
                : null;
        }
    }
}
