using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>
    /// A closed service in a bankrupt city. The game closes services when the city is in debt.
    /// Utilities are not closed by bankruptcy, so they are skipped.
    /// </summary>
    public sealed class BankruptRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            bool closed = !building.IsOpen;
            bool applies = closed && city.IsBankrupt && !building.Category.IsUtility();
            return applies ? Diagnosis.Critical(ProblemId.Bankrupt) : null;
        }
    }
}
