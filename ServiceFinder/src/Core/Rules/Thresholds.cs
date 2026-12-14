namespace ServiceFinder.src.Core.Rules
{
    /// <summary>Numeric limits used by the diagnosis rules. One place to tune them.</summary>
    public static class Thresholds
    {
        /// <summary>Usage at or above this value is "nearly full" (warning).</summary>
        public const float NearlyFull = 0.95f;

        /// <summary>Usage above this value is "over capacity" (critical).</summary>
        public const float OverCapacity = 1.05f;

        /// <summary>A building that will be full within this many months at its current pace is "filling soon".</summary>
        public const int FillingSoonMonths = 3;

        /// <summary>Workers below this share of jobs is "missing workers" (warning).</summary>
        public const float StaffingRatio = 0.8f;

        /// <summary>Usage from this value up is "good" (green band) rather than "low".</summary>
        public const float GoodUsage = 0.5f;

        /// <summary>Road or flood checks at this count or more mean the building is blocked.</summary>
        public const int BlockedChecks = 5;

        /// <summary>Funding value with no funding hint in the fix text.</summary>
        public const float FullFunding = 100f;
    }
}
