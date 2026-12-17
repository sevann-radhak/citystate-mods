using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// An open building with jobs empty, whose users still fit when every job is filled (users up to the expected
    /// capacity): fill the jobs first, not EXPAND. It runs before the capacity rules. Levels follow the game's alerts:
    /// below 50 % of the jobs or full is a warning, usage from 120 % is critical, else watch.
    /// </summary>
    public sealed class FewWorkersRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot b, CityState city)
        {
            if (!b.IsOpen || b.IsFleet || b.Jobs <= 0f || b.Workers >= b.Jobs
                || (b.ExpectedCapacity > 0f && b.Users > b.ExpectedCapacity))
            {
                return null;
            }

            float usage = UsageCalculator.For(b, city);
            if (!(b.Workers < b.Jobs * Thresholds.StaffingRatio || usage >= Thresholds.NearlyFull))
            {
                return null;
            }

            Severity severity = usage >= Thresholds.OverCapacity
                ? Severity.Critical
                : (b.Workers < b.Jobs * Thresholds.StaffWarning || usage >= Thresholds.Full ? Severity.Warning : Severity.Watch);
            return new Diagnosis(severity, ProblemId.FewWorkers,
                new object[] { Rounding.Whole(b.Workers), Rounding.Whole(b.Jobs), Rounding.Whole(b.ExpectedCapacity * b.PeoplePerUnit), Rounding.Whole(b.ShownUsers) });
        }
    }
}
