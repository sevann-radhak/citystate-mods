using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>
    /// An open utility building. Utilities are judged by the city network load
    /// (see the grouper), not by their own users, so it is fine here.
    /// </summary>
    public sealed class OpenUtilityRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            return building.IsOpen && building.Category.IsUtility() ? Diagnosis.Ok : null;
        }
    }
}
