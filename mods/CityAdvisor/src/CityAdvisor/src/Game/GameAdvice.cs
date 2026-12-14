using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Planning;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// Reads the game's own numbers of each service type. The formulas are in Core.
    /// Each value is read on its own: a value the game does not give falls back to a neutral default.
    /// </summary>
    public static class GameAdvice
    {
        public static IReadOnlyDictionary<CoverageService, ServiceNumbers> Read()
        {
            Dictionary<CoverageService, ServiceNumbers> result = new();
            float wageIndex = Read(() => Budget._.WageIndex(), 1f);
            foreach (CoverageService service in Enum.GetValues(typeof(CoverageService)))
            {
                int type = (int)ServiceTypes.ToServiceType(service);
                result[service] = new ServiceNumbers
                {
                    CapacityPerWorker = Read(() => EstateUtils.ServiceCapacityPerWorker(type), 0f),
                    WorkersPerBlock = Read(() => EstateUtils.ServiceWorkersPerBlock(type), 0f),
                    CostPerWorker = Read(() => EstateUtils.ServiceCostPerWorker(type), 0f),
                    CostPerLot = Read(() => EstateUtils.ServiceCostLot(type), 0f),
                    FundingPercent = GameServices.FundingOf(service.Category()),
                    WageIndex = wageIndex,
                };
            }
            return result;
        }

        private static float Read(Func<float> read, float fallback)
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
