using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>What a problem puts at stake. A higher value comes first among problems of one severity.</summary>
    public enum Impact
    {
        /// <summary>Comfort and the rest: nature, transport.</summary>
        Comfort = 10,

        /// <summary>Money only: a building much larger than its users. Nobody loses service.</summary>
        Economy = 20,

        /// <summary>Social stability: education and health of the homes (GAME-MECHANICS §5).</summary>
        Social = 30,

        /// <summary>Danger: crime, flood, a building that nobody can reach, one building of a utility.</summary>
        Danger = 40,

        /// <summary>The whole city at once: power, water or waste network, and bankruptcy, which closes every service.</summary>
        CityWide = 50,
    }

    /// <summary>
    /// The one place with the order of the problems. The list is sorted by severity, then by these fixed weights,
    /// then by the number of homes affected. The weights are a choice of this mod, not numbers of the game.
    /// </summary>
    public static class ImpactRules
    {
        /// <summary>Weight of a building problem. Some problems weigh the same everywhere, the others by their service.</summary>
        public static Impact Of(ProblemId problem, Category category)
        {
            return problem switch
            {
                ProblemId.Bankrupt or ProblemId.NetworkOverloaded or ProblemId.NetworkNearLimit or ProblemId.NetworkWatch => Impact.CityWide,
                ProblemId.Flooded or ProblemId.NoRoad or ProblemId.FloodRisk or ProblemId.NoRoadRisk => Impact.Danger,
                ProblemId.Expenses or ProblemId.NetworkExpenses => Impact.Economy,
                _ => Of(category),
            };
        }

        /// <summary>
        /// 1.7.1: weight of a fire station problem. The game does nothing with the fire service (no crime, no land value), so it comes
        /// after the police. Flood, no road and bankruptcy weigh the same as for every building.
        /// </summary>
        public static Impact OfFire(ProblemId problem)
        {
            Impact impact = Of(problem, Category.Security);
            return problem is ProblemId.Flooded or ProblemId.NoRoad or ProblemId.FloodRisk or ProblemId.NoRoadRisk || impact != Impact.Danger
                ? impact
                : Impact.Social;
        }

        /// <summary>1.7.1: weight of a service that is missing, full or not working. As its category, but fire is not danger (see <see cref="OfFire"/>).</summary>
        public static Impact Of(CoverageService service)
        {
            return service == CoverageService.Fire ? Impact.Social : Of(service.Category());
        }

        /// <summary>Weight of a service that is missing, full or not working.</summary>
        public static Impact Of(Category category)
        {
            return category switch
            {
                Category.Security => Impact.Danger,
                Category.Energy or Category.Water or Category.Waste => Impact.Danger,
                Category.Health or Category.Education => Impact.Social,
                _ => Impact.Comfort,
            };
        }
    }
}
