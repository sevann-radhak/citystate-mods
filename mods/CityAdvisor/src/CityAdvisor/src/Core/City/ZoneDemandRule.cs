using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.City
{
    /// <summary>
    /// CD3k/CD3m: a class keeps its zone places only while its demand rounds to 1 or more. No demand read, or no line of the
    /// class: nothing closes it. Pure.
    /// </summary>
    public static class ZoneDemandRule
    {
        public static bool Keeps(IReadOnlyList<DemandLine> lines, TaxClass c)
        {
            if (lines == null)
            {
                return true;
            }
            DemandLine line = lines.FirstOrDefault(l => l.Class == c);
            return line == null || Rounding.Whole(line.Demand) >= 1;
        }
    }
}
