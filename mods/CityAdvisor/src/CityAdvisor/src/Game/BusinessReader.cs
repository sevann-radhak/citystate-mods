using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Game;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// Reads the game's own numbers of a built business for its productivity line (1.7.0 C3). Main thread, only for the selected lot.
    /// Reads only: no call changes the game.
    /// </summary>
    public static class BusinessReader
    {
        /// <summary>The facts of the business, or null when the lot is not a built business or the city is warming up.</summary>
        public static BusinessFacts Read(LotUnit lu)
        {
            if (lu == null || lu.data == null || World.cityWarmingUp || lu.data.state != LotState.Built || !LotCheckReader.IsSector(lu.estate))
            {
                return null;
            }
            LotRealtime r = lu.realtime;
            LotData d = lu.data;
            return new BusinessFacts
            {
                Workers = d.workers,
                Jobs = d.jobs,
                Productivity = d.productivity,
                UtilityMultiplier = r.utilityMultiplier,
                LaborSupply = r.laborSupply,
                Education = r.workforceEducation,
                WageAffordability = r.workforceWageAffordability,
                Quality = r.workforceQoL,
                Cost = r.cost,
                Tax = r.tax,
                Environment = r.environment,
                Rent = r.propertyRent,
                Security = r.security,
                DeliverySeconds = r.deliverySeconds,
                Workforce = r.workforce,
                GameHindrance = r.productivityHindrance,
            };
        }
    }
}
