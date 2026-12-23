using System.Collections.Generic;
using CityAdvisor.src.Core.Coverage;

namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// Native sub-types of a category that the game separates clearly (education levels, police and fire,
    /// landfill and recycling). Categories without such a split have no kinds. Values are saved in settings: keep them.
    /// </summary>
    public enum ServiceKind
    {
        None = 0,
        Elementary = 1,
        HighSchool = 2,
        University = 3,
        Police = 4,
        Fire = 5,
        Prison = 6,
        Landfill = 7,
        Recycling = 8,
    }

    /// <summary>The sub-type chips of each category, in display order.</summary>
    public static class ServiceKinds
    {
        private static readonly IReadOnlyList<ServiceKind> NoKinds = new ServiceKind[0];
        private static readonly IReadOnlyList<ServiceKind> Education = new[] { ServiceKind.Elementary, ServiceKind.HighSchool, ServiceKind.University };
        private static readonly IReadOnlyList<ServiceKind> Security = new[] { ServiceKind.Police, ServiceKind.Fire, ServiceKind.Prison };
        private static readonly IReadOnlyList<ServiceKind> Waste = new[] { ServiceKind.Landfill, ServiceKind.Recycling };

        /// <summary>The sub-types a category offers as chips. Empty when the category has none.</summary>
        public static IReadOnlyList<ServiceKind> Of(Category category)
        {
            switch (category)
            {
                case Category.Education: return Education;
                case Category.Security: return Security;
                case Category.Waste: return Waste;
                default: return NoKinds;
            }
        }

        /// <summary>The category a kind belongs to.</summary>
        public static Category CategoryOf(ServiceKind kind)
        {
            switch (kind)
            {
                case ServiceKind.Police:
                case ServiceKind.Fire:
                case ServiceKind.Prison: return Category.Security;
                case ServiceKind.Landfill:
                case ServiceKind.Recycling: return Category.Waste;
                default: return Category.Education;
            }
        }

        /// <summary>1.7.1: a fire station. Only the game's service type decides: it does not matter which mod adds the station.</summary>
        public static bool IsFire(BuildingSnapshot b) => b != null && (b.Kind == ServiceKind.Fire || b.Service == CoverageService.Fire);

        /// <summary>The kind of a coverage service: its chip. None for services without a chip.</summary>
        public static ServiceKind KindOf(CoverageService? service)
        {
            if (!service.HasValue)
            {
                return ServiceKind.None;
            }

            switch (service.Value)
            {
                case CoverageService.Elementary: return ServiceKind.Elementary;
                case CoverageService.HighSchool: return ServiceKind.HighSchool;
                case CoverageService.University: return ServiceKind.University;
                case CoverageService.Police: return ServiceKind.Police;
                case CoverageService.Fire: return ServiceKind.Fire;
                default: return ServiceKind.None;
            }
        }
    }
}
