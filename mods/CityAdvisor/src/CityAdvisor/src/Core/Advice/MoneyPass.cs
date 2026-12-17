using CityAdvisor.src.Core.City;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>Gives every card that spends money its <see cref="SpendCheck"/>, from one rule (FinanceMath.Spend).</summary>
    public static class MoneyPass
    {
        public static IReadOnlyList<Advice> Apply(IReadOnlyList<Advice> cards, FinanceSnapshot f)
        {
            if (f == null)
            {
                return cards;
            }

            return cards.Select(a => a.Plan == null
                ? a
                : a with { Spend = FinanceMath.Spend(f, a.Plan.Payment?.Price ?? 0.0, a.Plan.Building.MonthlyCost) }).ToList();
        }
    }
}
