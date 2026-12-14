using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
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

        /// <summary>The sub-type chip of a game service type. None for types without a chip.</summary>
        public static ServiceKind KindOf(ServiceType type)
        {
            switch (type)
            {
                case ServiceType.Elementary: return ServiceKind.Elementary;
                case ServiceType.HighSchool: return ServiceKind.HighSchool;
                case ServiceType.University: return ServiceKind.University;
                case ServiceType.Police: return ServiceKind.Police;
                case ServiceType.Fire: return ServiceKind.Fire;
                case ServiceType.Prison: return ServiceKind.Prison;
                case ServiceType.Landfill: return ServiceKind.Landfill;
                case ServiceType.Recycling: return ServiceKind.Recycling;
            }
            return ServiceKind.None;
        }

        /// <summary>The game's service type of a sub-type chip. Null for kinds without a game type.</summary>
        public static ServiceType? TypeOf(ServiceKind kind)
        {
            switch (kind)
            {
                case ServiceKind.Elementary: return ServiceType.Elementary;
                case ServiceKind.HighSchool: return ServiceType.HighSchool;
                case ServiceKind.University: return ServiceType.University;
                case ServiceKind.Police: return ServiceType.Police;
                case ServiceKind.Fire: return ServiceType.Fire;
                case ServiceKind.Prison: return ServiceType.Prison;
                case ServiceKind.Landfill: return ServiceType.Landfill;
                case ServiceKind.Recycling: return ServiceType.Recycling;
            }
            return null;
        }
    }
}
