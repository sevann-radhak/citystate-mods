using System;
using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Game
{
    /// <summary>
    /// Reads the game's own numbers for a service and sizes a new building from them (pure formula in Core).
    /// Each value is read on its own: a value the game does not give falls back to a neutral default.
    /// </summary>
    public static class GameAdvice
    {
        public static BuildingAdvice For(CoverageService service, float coveredDemand, bool trendRisingOrUnknown, float totalServiceCost)
        {
            ServiceType type = ServiceTypes.ToServiceType(service);
            Category category = service.Category();

            float capacityPerWorker = Read(() => (float)EstateUtils.ServiceCapacityPerWorker((int)type), 1f);
            float workersPerBlock = Read(() => (float)EstateUtils.ServiceWorkersPerBlock((int)type), 1f);
            int maxFloors = Read(() => (int)EstateUtils.ServiceMaxFloors((int)type), 1);
            float costPerWorker = Read(() => (float)EstateUtils.ServiceCostPerWorker((int)type), 0f);
            float costLot = Read(() => (float)EstateUtils.ServiceCostLot((int)type), 0f);
            float wageIndex = Read(() => (float)Budget._.WageIndex(), 1f);
            float funding = GameServices.FundingOf(category);

            return BuildingAdvisor.Plan(coveredDemand, trendRisingOrUnknown, capacityPerWorker, workersPerBlock, maxFloors,
                costPerWorker, costLot, funding, wageIndex, totalServiceCost);
        }

        private static T Read<T>(Func<T> read, T fallback)
        {
            try
            {
                return read();
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
