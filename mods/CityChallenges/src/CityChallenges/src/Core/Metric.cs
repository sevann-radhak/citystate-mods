using System.Linq;

namespace CityChallenges.Core
{
    /// <summary>
    /// Metric names used by challenge packs. The game must fill each one in <see cref="CitySample"/>.
    /// A name that is not here is rejected when the pack is read.
    /// </summary>
    public static class Metric
    {
        public const string Population = "population";
        public const string Stars = "stars";
        public const string CashFlow = "cashFlow";
        public const string Debt = "debt";
        public const string Reserves = "reserves";
        public const string Health = "health";
        public const string Education = "education";
        public const string Unemployment = "unemployment";
        public const string QualityOfLife = "qualityOfLife";
        public const string CleanAir = "cleanAir";
        public const string BestParkScore = "bestParkScore";
        public const string CarShare = "carShare";
        public const string TrafficFlow = "trafficFlow";
        public const string GdpRank = "gdpRank";
        public const string HdiRank = "hdiRank";
        public const string GdpPerCapita = "gdpPerCapita";
        public const string MiddleUpperShare = "middleUpperShare";
        public const string MaxFloors = "maxFloors";
        public const string ResidentialTaxMax = "residentialTaxMax";

        // City Transit (1.6). Not read like the others: a sample has them only when the transit slot exists and has counted.
        public const string FerryRiders = "ferryRiders";
        public const string FerryLines = "ferryLines";

        /// <summary>The metrics of the game. Each one is read in every month.</summary>
        public static readonly string[] All =
        {
            Population, Stars, CashFlow, Debt, Reserves, Health, Education, Unemployment,
            QualityOfLife, CleanAir, BestParkScore, CarShare, TrafficFlow, GdpRank, HdiRank,
            GdpPerCapita, MiddleUpperShare, MaxFloors, ResidentialTaxMax
        };

        /// <summary>The metrics of City Transit. Present in a sample only when the transit slot exists and has counted.</summary>
        public static readonly string[] Transit = { FerryRiders, FerryLines };

        /// <summary>Every name a pack may use: the game metrics and the transit metrics.</summary>
        public static readonly string[] Known = All.Concat(Transit).ToArray();

        /// <summary>True for a City Transit metric.</summary>
        public static bool IsTransit(string metric)
        {
            return metric == FerryRiders || metric == FerryLines;
        }
    }
}
