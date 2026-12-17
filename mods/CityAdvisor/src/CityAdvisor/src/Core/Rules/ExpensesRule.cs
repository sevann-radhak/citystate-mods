using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Localization;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// The game's Expenses alert (MainInterface.FindLotAlert): users plus one block below a quarter of the capacity with
    /// all workers, and at least one home subscribed. Money only: nobody loses service. Utilities have their own check.
    /// When the building is also short of workers, the text says to fill the jobs first (not EXPAND).
    /// </summary>
    public sealed class ExpensesRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot b, CityState city)
        {
            if (!city.Contract.Expenses || !b.IsOpen || b.IsFleet || b.Category.IsUtility() || !b.HasSubscribers || b.ExpectedCapacity <= 0f)
            {
                return null;
            }

            if (!GameRules.IsOversized(b.Users, b.BlockCapacity, b.ExpectedCapacity))
            {
                return null;
            }

            if (b.Jobs > 0f && b.Workers < b.Jobs * Thresholds.StaffWarning)
            {
                return new Diagnosis(Severity.Warning, ProblemId.Expenses,
                    new object[] { Rounding.Whole(b.ShownUsers), Rounding.Whole(b.ExpectedCapacity * b.PeoplePerUnit), Rounding.Whole(b.Workers), Rounding.Whole(b.Jobs) })
                {
                    CauseKey = TextKeys.CauseExpensesStaff,
                    FixKey = TextKeys.FixExpensesStaff,
                };
            }

            return Diagnosis.Warning(ProblemId.Expenses, Rounding.Whole(b.ShownUsers), Rounding.Whole(b.ExpectedCapacity * b.PeoplePerUnit));
        }
    }
}
