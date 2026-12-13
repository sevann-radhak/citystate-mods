using DomainCategory = ServiceFinder.src.Core.Domain.Category;

namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>Service types with a service area: each lot is served by one building of each type.</summary>
    public enum CoverageService
    {
        Elementary,
        HighSchool,
        University,
        Hospital,
        Police,
        Fire,
    }

    /// <summary>Helpers for <see cref="CoverageService"/>.</summary>
    public static class CoverageServiceExtensions
    {
        /// <summary>The panel category of the service: education, health or security.</summary>
        public static DomainCategory Category(this CoverageService service)
        {
            switch (service)
            {
                case CoverageService.Hospital: return DomainCategory.Health;
                case CoverageService.Police:
                case CoverageService.Fire: return DomainCategory.Security;
                default: return DomainCategory.Education;
            }
        }
    }
}
