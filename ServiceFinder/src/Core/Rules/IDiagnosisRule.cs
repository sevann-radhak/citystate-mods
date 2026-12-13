using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>
    /// One diagnosis rule. Returns a <see cref="Diagnosis"/> when the rule applies,
    /// or null when it does not. The engine uses the first rule that applies.
    /// </summary>
    public interface IDiagnosisRule
    {
        Diagnosis Evaluate(BuildingSnapshot building, CityState city);
    }
}
