using System.Collections.Generic;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Nature
{
    /// <summary>One pin on the map (2.6.0 D): a park with its score, or the gap (residents with no park near, a "+").</summary>
    public sealed record ParkPin(string Label, Severity Level, float X, float Y, float Z, bool Gap);

    /// <summary>The park pins of the map, one per park and one for the gap. A park without an exact score shows "…". Pure.</summary>
    public static class ParkPinModel
    {
        public static IReadOnlyList<ParkPin> Of(ParkSummary summary)
        {
            var list = new List<ParkPin>();
            if (summary == null)
            {
                return list;
            }
            foreach (ParkCard c in summary.Parks)
            {
                list.Add(new ParkPin(c.Exact ? c.Score.ToString() : "\u2026", c.Level, c.Park.X, c.Park.Y, c.Park.Z, false));
            }
            if (summary.Gap != null && summary.Gap.Residents > 0)
            {
                list.Add(new ParkPin("+", Severity.Warning, summary.Gap.X, summary.Gap.Y, summary.Gap.Z, true));
            }
            return list;
        }
    }
}
