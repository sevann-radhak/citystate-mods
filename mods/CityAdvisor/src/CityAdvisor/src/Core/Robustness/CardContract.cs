using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>
    /// Takes away the cards that need a formula of the game which no longer matches. The four causes with a counter (flood, road, route,
    /// land) do not need the wealth formula: they stay.
    /// </summary>
    public static class CardContract
    {
        private static readonly string[] NeedClasses = { ClassOutlookAdvisor.IdPrefix };
        private static readonly string[] NeedWealth = { HomeRiskAdvisor.IdPrefix + "noDown|", HomeRiskAdvisor.IdPrefix + "down|" };

        public static IReadOnlyList<Advice> Apply(IReadOnlyList<Advice> cards, ContractState contract)
        {
            return cards == null || (contract.Classes && contract.Wealth)
                ? cards
                : cards.Where(a => !((!contract.Classes && Starts(a, NeedClasses)) || (!contract.Wealth && Starts(a, NeedWealth)))).ToList();
        }

        private static bool Starts(Advice a, string[] prefixes) => a.Id != null && prefixes.Any(p => a.Id.StartsWith(p, StringComparison.Ordinal));
    }
}
