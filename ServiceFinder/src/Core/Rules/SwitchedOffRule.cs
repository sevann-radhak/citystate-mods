using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>
    /// Any other closed building: switched off in the game inspector.
    /// Runs after the more specific closed rules, so it catches what is left.
    /// </summary>
    public sealed class SwitchedOffRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            return building.IsOpen ? null : Diagnosis.Critical(ProblemId.SwitchedOff);
        }
    }
}
