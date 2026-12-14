using CityAdvisor.src.Core.Coverage;

namespace CityAdvisor.src.Core.Planning
{
    /// <summary>The population from which the game starts to ask for a service (GAME-MECHANICS §7 and §8).</summary>
    public static class CityStage
    {
        /// <summary>Residents from which the service is expected. Null = the game gives no number for it.</summary>
        public static int? ExpectedFrom(CoverageService service)
        {
            switch (service)
            {
                case CoverageService.Elementary: return 3500;
                case CoverageService.HighSchool: return 12000;
                case CoverageService.Hospital: return 15000;
                default: return null;
            }
        }

        /// <summary>True when the city is still too small for the service. False when the population is unknown.</summary>
        public static bool IsTooEarly(CoverageService service, int? population)
        {
            int? expected = ExpectedFrom(service);
            return expected.HasValue && population.HasValue && population.Value < expected.Value;
        }
    }
}
