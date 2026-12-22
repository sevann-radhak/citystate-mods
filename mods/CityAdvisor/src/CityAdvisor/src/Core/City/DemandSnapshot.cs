using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.City
{
    /// <summary>
    /// The demand of one tax class (the game's Estate), read once per scan (1.3.0, C4). Demand, Max and Min are in people:
    /// residents for homes, jobs for businesses. Forecast is where the game expects the demand to go. Occupants are the
    /// people of the class now (Estate.population). TaxRate is the class's tax in percent.
    /// GameInvestment is Economy.SectorInvestment of a business class, 0 to 1 (design 2.3); null when not read.
    /// </summary>
    public sealed record DemandLine(TaxClass Class, float Demand, float Max, float Min, float Forecast, int Occupants, float TaxRate,
        float? GameInvestment = null);

    /// <summary>The demand of the nine tax classes. No game types. Null in <see cref="CityOverview.Demand"/> when not read.</summary>
    public sealed record DemandSnapshot(IReadOnlyList<DemandLine> Lines)
    {
        /// <summary>The line of a class, or null when the snapshot has none.</summary>
        public DemandLine Of(TaxClass taxClass) => Lines?.FirstOrDefault(l => l.Class == taxClass);

        /// <summary>True for the three income classes: homes. The other six are businesses.</summary>
        public static bool IsHome(TaxClass taxClass) => taxClass is TaxClass.LowIncome or TaxClass.MiddleIncome or TaxClass.HighIncome;
    }
}
