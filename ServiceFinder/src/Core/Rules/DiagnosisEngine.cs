using ServiceFinder.src.Core.Domain;
using System.Collections.Generic;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>Runs the ordered rules. The first rule that applies decides the result.</summary>
    public sealed class DiagnosisEngine
    {
        private readonly IReadOnlyList<IDiagnosisRule> rules;

        public DiagnosisEngine(IEnumerable<IDiagnosisRule> rules)
        {
            this.rules = new List<IDiagnosisRule>(rules);
        }

        /// <summary>The rules of Service Finder v3, in priority order.</summary>
        public static DiagnosisEngine Default => new(DefaultRules.Create());

        public Diagnosis Diagnose(BuildingSnapshot building, CityState city)
        {
            foreach (IDiagnosisRule rule in rules)
            {
                Diagnosis result = rule.Evaluate(building, city);
                if (result != null)
                {
                    return result;
                }
            }
            return Diagnosis.Ok;
        }
    }
}
