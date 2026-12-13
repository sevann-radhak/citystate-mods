namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>Limits of the service areas. There is no hard radius in the game.</summary>
    public static class CoverageThresholds
    {
        /// <summary>Up to this distance the game adds no cost. Exactly this distance is not far.</summary>
        public const float FreeDistanceMeters = 400f;
    }
}
