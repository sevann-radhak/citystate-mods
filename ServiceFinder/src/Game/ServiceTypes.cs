using ServiceFinder.src.Core.Coverage;
using System;

namespace ServiceFinder.src.Game
{
    /// <summary>The one mapping between the game's service types and the coverage services.</summary>
    public static class ServiceTypes
    {
        /// <summary>The game service type of a coverage service.</summary>
        public static ServiceType ToServiceType(CoverageService service)
        {
            switch (service)
            {
                case CoverageService.Elementary: return ServiceType.Elementary;
                case CoverageService.HighSchool: return ServiceType.HighSchool;
                case CoverageService.University: return ServiceType.University;
                case CoverageService.Hospital: return ServiceType.Hospital;
                case CoverageService.Police: return ServiceType.Police;
                case CoverageService.Fire: return ServiceType.Fire;
            }
            throw new ArgumentOutOfRangeException(nameof(service));
        }

        /// <summary>
        /// The coverage service of a game service type. Null for types without a service area
        /// (utilities, prisons, parks, transport).
        /// </summary>
        public static CoverageService? CoverageOf(ServiceType type)
        {
            switch (type)
            {
                case ServiceType.Elementary: return CoverageService.Elementary;
                case ServiceType.HighSchool: return CoverageService.HighSchool;
                case ServiceType.University: return CoverageService.University;
                case ServiceType.Hospital: return CoverageService.Hospital;
                case ServiceType.Police: return CoverageService.Police;
                case ServiceType.Fire: return CoverageService.Fire;
            }
            return null;
        }
    }
}
