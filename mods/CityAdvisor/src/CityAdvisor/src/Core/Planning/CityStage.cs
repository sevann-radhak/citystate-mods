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

        /// <summary>
        /// The population to use (1.3.0): the game's number, or, when the game still says 0 just after a load, the residents of the
        /// homes the mod read. Null when neither is known (the panel says it is reading the city).
        /// </summary>
        public static int? PopulationOf(int? game, System.Collections.Generic.IEnumerable<CityAdvisor.src.Core.Outcomes.HomeHealthInput> homes)
        {
            if (game.HasValue && game.Value > 0)
            {
                return game;
            }
            int residents = 0;
            if (homes != null)
            {
                foreach (CityAdvisor.src.Core.Outcomes.HomeHealthInput h in homes)
                {
                    residents += System.Math.Max(0, h.Residents);
                }
            }
            return residents > 0 ? residents : (int?)null;
        }

        /// <summary>True when the city is still too small for the service. False when the population is unknown.</summary>
        public static bool IsTooEarly(CoverageService service, int? population)
        {
            int? expected = ExpectedFrom(service);
            return expected.HasValue && population.HasValue && population.Value < expected.Value;
        }
    }
}
