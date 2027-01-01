using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Outside
{
    /// <summary>
    /// 2.7.0 C4 (rev 1): the money a month that the other mods bring in, from the status rows they send. Pure: no game types.
    /// Per mod: the total of its "mod" row when it sends one; else the sum of its positive money rows. A negative total counts as 0.
    /// </summary>
    public static class OutsideIncome
    {
        public static double Of(IReadOnlyList<StatusRow> rows)
        {
            if (rows == null || rows.Count == 0)
            {
                return 0.0;
            }

            double sum = 0.0;
            foreach (IGrouping<string, StatusRow> group in rows.GroupBy(r => r.ModId))
            {
                StatusRow mod = group.FirstOrDefault(r => r.Kind == "mod" && r.Total.HasValue);
                double part = mod != null
                    ? mod.Total.Value
                    : group.Where(r => r.Money.HasValue && r.Money.Value > 0.0).Sum(r => r.Money.Value);
                if (part > 0.0)
                {
                    sum += part;
                }
            }
            return sum;
        }
    }
}
