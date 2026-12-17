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

        /// <summary>
        /// Residents from which the bus advice may tell a city with no bus line to build one (the coverage card). Below it the city is a
        /// village: homes and jobs are within the 1,500 m the game lets people walk, and buses do not matter yet. At 3,500 the game starts to
        /// ask for schools (the first service in <see cref="ExpectedFrom"/>), the city has outgrown walking, and the first line pays.
        /// </summary>
        public const int BusAdviceFrom = 3500;

        /// <summary>True when the city is still too small for the service. False when the population is unknown.</summary>
        public static bool IsTooEarly(CoverageService service, int? population)
        {
            int? expected = ExpectedFrom(service);
            return expected.HasValue && population.HasValue && population.Value < expected.Value;
        }
    }
}
