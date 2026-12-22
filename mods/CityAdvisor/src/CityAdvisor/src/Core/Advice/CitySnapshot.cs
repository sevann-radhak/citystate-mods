using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Planning;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>Everything the advisors can read: one scan of the city, without game types.</summary>
    public sealed class CitySnapshot
    {
        public CitySnapshot(CityReport report, CityState state, IReadOnlyDictionary<CoverageService, ServiceNumbers> services,
            CityAdvisor.src.Core.Zoning.ZoneGuide zone = null)
        {
            Report = report;
            State = state;
            Services = services;
            Zone = zone;
        }

        public CityReport Report { get; }

        public CityState State { get; }

        /// <summary>The game's numbers per service type. A service without numbers gets no balance.</summary>
        public IReadOnlyDictionary<CoverageService, ServiceNumbers> Services { get; }

        /// <summary>1.6.0 §4.3: where to zone for jobs. Null when not known.</summary>
        public CityAdvisor.src.Core.Zoning.ZoneGuide Zone { get; }
    }
}
