namespace ServiceFinder.src.Core.Localization
{
    /// <summary>
    /// Keys of the coverage texts: problem cards for lots without a service or with it too far away.
    /// Every value lives in Loc/&lt;Language&gt;.json.
    /// </summary>
    public static class CoverageKeys
    {
        private const string Prefix = "servicefinder.";

        public const string UncoveredHomesTitle = Prefix + "coverage.uncovered.homes.title";
        public const string UncoveredBusinessesTitle = Prefix + "coverage.uncovered.businesses.title";
        public const string UncoveredCause = Prefix + "coverage.uncovered.cause";
        public const string UncoveredFix = Prefix + "coverage.uncovered.fix";
        public const string FarHomesTitle = Prefix + "coverage.far.homes.title";
        public const string FarBusinessesTitle = Prefix + "coverage.far.businesses.title";
        public const string FarCause = Prefix + "coverage.far.cause";
        public const string FarFix = Prefix + "coverage.far.fix";
        public const string BuildHere = Prefix + "coverage.buildHere";
        public const string PlanShow = Prefix + "plan.show";
        public const string PlanHide = Prefix + "plan.hide";
        public const string PlanTitle = Prefix + "plan.title";
        public const string PlanWhy = Prefix + "plan.why";
        public const string PlanDistance = Prefix + "plan.distance";
        public const string PlanBuild = Prefix + "plan.build";
        public const string PlanSplit = Prefix + "plan.split";
        public const string PlanCost = Prefix + "plan.cost";
        public const string PlanNone = Prefix + "plan.none";
    }
}
