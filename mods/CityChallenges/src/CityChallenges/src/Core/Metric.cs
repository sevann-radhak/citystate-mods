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

        public static readonly string[] All =
        {
            Population, Stars, CashFlow, Debt, Reserves, Health, Education, Unemployment,
            QualityOfLife, CleanAir, BestParkScore, CarShare, TrafficFlow, GdpRank, HdiRank,
            GdpPerCapita, MiddleUpperShare, MaxFloors, ResidentialTaxMax
        };
    }
}
