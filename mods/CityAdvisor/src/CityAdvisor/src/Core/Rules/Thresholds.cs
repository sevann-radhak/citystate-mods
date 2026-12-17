namespace CityAdvisor.src.Core.Rules
{
    /// <summary>Numeric limits used by the diagnosis rules. One place to tune them.</summary>
    public static class Thresholds
    {
        // SPEC v8.3 (Opus), service buildings (users / places). The game draws its gold icon from 0.95, lowers the
        // quality of the service above 1.00 (LotUnit.GetServiceUtilization, used by LotUtils.GetServiceScore) and
        // reports "overcrowded" from 1.2; its lot alerts come at 1.5 and 2.0 (MainInterface.FindLotAlert).

        /// <summary>Usage at or above this value is "watch": not a problem yet.</summary>
        public const float Watch = 0.80f;

        /// <summary>Usage at or above this value is "nearly full" (warning, "Alert").</summary>
        public const float NearlyFull = 0.95f;

        /// <summary>Usage at or above this value is "full" (warning): the game still serves every user, with less quality.</summary>
        public const float Full = 1.00f;

        /// <summary>The game's security alert: a home with security below this value (realtime.security).</summary>
        public const float SecurityAlert = 20f;

        /// <summary>Average education (0 to 100) below this value is "low": it raises crime.</summary>
        public const float LowEducation = 50f;

        /// <summary>Usage at or above this value is "over capacity" (critical, "saturated").</summary>
        public const float OverCapacity = 1.20f;

        /// <summary>A building that will be full within this many months at its current pace is "filling soon" (warning).</summary>
        public const int FillingSoonMonths = 3;

        /// <summary>Full within this many months (but not within <see cref="FillingSoonMonths"/>) is "watch".</summary>
        public const int WatchMonths = 6;

        // SPEC v8.3 (Opus), utility networks (city load). The game: OverloadWarning above 0.96 on the utility building
        // (MainInterface.FindLotAlert); above 1.0 homes lose the service and the reliability falls
        // (PowerWaterWaste.ReliabilityTarget).

        /// <summary>Network load at or above this value is "watch".</summary>
        public const float NetworkWatch = 0.80f;

        /// <summary>Network load at or above this value is a warning ("Alert").</summary>
        public const float NetworkWarning = 0.90f;

        /// <summary>Network load at or above this value is critical: the game's own overload warning.</summary>
        public const float NetworkCritical = 0.96f;

        /// <summary>New capacity asked for a network: consumption times this, minus the capacity.</summary>
        public const float NetworkBuildMargin = 1.15f;

        /// <summary>Workers below this share of jobs is "missing workers" (watch).</summary>
        public const float StaffingRatio = 0.8f;

        /// <summary>Workers below this share of jobs: the game's NoWorkforce alert (MainInterface.cs:438), critical.</summary>
        public const float StaffCritical = 0.2f;

        /// <summary>Workers below this share of jobs: the game's NoWorkforceWarning alert (MainInterface.cs:474), warning.</summary>
        public const float StaffWarning = 0.5f;

        /// <summary>Workers below this share of jobs with failed path searches: the game's NoRoute alert (MainInterface.cs:403-415).</summary>
        public const float StaffNoRoute = 0.66f;

        /// <summary>Usage from this value up is "good" (green band) rather than "low".</summary>
        public const float GoodUsage = 0.5f;

        /// <summary>Road or flood checks at this count or more mean the building is blocked.</summary>
        public const int BlockedChecks = 5;

        /// <summary>Building budget (LotData.budget, 0 to 100) below this value is a warning: cost and quality fall with it.</summary>
        public const float BuildingBudgetWarning = 75f;

        /// <summary>Building budget below this value (and from the warning mark) is "watch".</summary>
        public const float BuildingBudgetWatch = 100f;

        /// <summary>Funding value with no funding hint in the fix text.</summary>
        public const float FullFunding = 100f;

        /// <summary>Bus fleet load above this value: the lines need more buses than the depots have (critical).</summary>
        public const float BusFleetShort = 1.05f;

        /// <summary>Bus fleet load at or above this value is a warning ("Alert").</summary>
        public const float BusFleetWarning = 0.95f;

        /// <summary>Bus fleet load at or above this value is "watch".</summary>
        public const float BusFleetWatch = 0.85f;

        /// <summary>Scans in a row with no bus in use before a depot is "not used".</summary>
        public const int DepotIdleScans = 2;

        /// <summary>Nature at or above this value is good (green). Residents below it are counted on the card.</summary>
        public const float NatureGood = 50f;

        /// <summary>Nature below this value is low (red): warning, and a marker on the home.</summary>
        public const float NatureLow = 35f;

        /// <summary>Homes with low nature drawn on the map.</summary>
        public const int MaxNatureMarkers = 2000;
    }
}
