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
                // 1.3.2 F1: a choice of the mod (the game gives no number). The university takes at most 3 % of the residents and
                // costs 2 000 a month at base: below 15 000 it is not needed yet.
                case CoverageService.University: return 15000;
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

        /// <summary>1.3.2 F8: from this population the police card is a Warning (a choice of the mod, not a game number).</summary>
        public const int PoliceWarningFrom = 3500;

        /// <summary>
        /// 1.3.2 F8: "get ready". The service is still not needed, but the city is close to its mark: 80 % of it, or the population
        /// that six months of the current growth (change in 30 days, times 6) would add reaches it. False when not too early.
        /// </summary>
        public static bool IsSoon(CoverageService service, int? population, int? change30)
        {
            int? expected = ExpectedFrom(service);
            if (!expected.HasValue || !population.HasValue || population.Value >= expected.Value)
            {
                return false;
            }

            double growth = 6.0 * System.Math.Max(0, change30 ?? 0);
            return population.Value >= 0.8 * expected.Value || population.Value + growth >= expected.Value;
        }

        /// <summary>
        /// The change of the population since a past day. Null when the past day is 0 in a city with residents: the history is empty
        /// (just after a load, or a city in its first month), and "everybody came this month" is not true.
        /// </summary>
        public static int? ChangeFrom(int now, int past) => past <= 0 && now > 0 ? (int?)null : now - past;

        /// <summary>True when the city is still too small for the service. False when the population is unknown.</summary>
        public static bool IsTooEarly(CoverageService service, int? population)
        {
            int? expected = ExpectedFrom(service);
            return expected.HasValue && population.HasValue && population.Value < expected.Value;
        }
    }
}
