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

        // City Challenges 1.7: game values, read each month like the others.
        public const string AbandonedLots = "abandonedLots";
        public const string AbandonedShare = "abandonedShare";
        public const string Utilities = "utilities";
        public const string DebtShare = "debtShare";
        public const string BusLines = "busLines";

        // City Transit (1.6). Not read like the others: a sample has them only when the transit slot exists and has counted.
        public const string FerryRiders = "ferryRiders";
        public const string FerryLines = "ferryLines";

        // 1.7: built from the bus and ferry lines, and from the lots (see the rebuilt slot). Present only when counted.
        public const string LandWaterLines = "landWaterLines";
        public const string RebuiltLots = "rebuiltLots";

        /// <summary>True for a metric whose value is a percentage.</summary>
        public static bool IsPercent(string metric)
        {
            return metric == Unemployment || metric == CarShare || metric == AbandonedShare
                || metric == DebtShare || metric == MiddleUpperShare || metric == ResidentialTaxMax;
        }

        /// <summary>The metrics of the game. Each one is read in every month.</summary>
        public static readonly string[] All =
        {
            Population, Stars, CashFlow, Debt, Reserves, Health, Education, Unemployment,
            QualityOfLife, CleanAir, BestParkScore, CarShare, TrafficFlow, GdpRank, HdiRank,
            GdpPerCapita, MiddleUpperShare, MaxFloors, ResidentialTaxMax,
            AbandonedLots, AbandonedShare, Utilities, DebtShare, BusLines
        };

        /// <summary>
        /// Metrics that are not read with <see cref="All"/>. Present in a sample only when their source has counted:
        /// the transit slot (ferries), or the bus lines and the ferry lines together (land and water), or the rebuilt slot.
        /// </summary>
        public static readonly string[] Transit = { FerryRiders, FerryLines, LandWaterLines, RebuiltLots };

        /// <summary>Every name a pack may use: the game metrics and the transit metrics.</summary>
        public static readonly string[] Known = All.Concat(Transit).ToArray();

        /// <summary>
        /// True when a month without a value for this metric is skipped: it moves no counter and hides nothing.
        /// True for the ferry metrics, the bus lines, the land and water lines and the rebuilt lots.
        /// </summary>
        public static bool SkipsMonth(string metric)
        {
            return metric == FerryRiders || metric == FerryLines || metric == BusLines
                || metric == LandWaterLines || metric == RebuiltLots;
        }
    }
}
