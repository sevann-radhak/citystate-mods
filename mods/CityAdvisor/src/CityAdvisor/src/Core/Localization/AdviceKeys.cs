namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// Keys of the balance cards, one per service type. The texts of one card share its arguments.
    /// Every value lives in Loc/&lt;Language&gt;.json.
    /// </summary>
    public static class AdviceKeys
    {
        private const string Prefix = "cityadvisor.advice.";

        // {0} service, {1} lots, {2} demand, {3} buildings that give no service
        public const string NoServiceTitle = Prefix + "noService.title";
        public const string NoServiceCause = Prefix + "noService.cause";

        // {0} service, {1} users, {2} places, {3} building or buildings to act on, {4} building with empty jobs, {5} workers, {6} jobs
        public const string ShortageTitle = Prefix + "shortage.title";
        public const string ShortageCause = Prefix + "shortage.cause";

        // {0} service, {1} building, {2} users, {3} places with all workers
        public const string OversupplyTitle = Prefix + "oversupply.title";
        public const string OversupplyCause = Prefix + "oversupply.cause";
        public const string OversupplyFix = Prefix + "oversupply.fix";
        public const string OversupplyFixSave = Prefix + "oversupply.fixSave";

        // {0} service, {1} residents from which the game expects it, {2} residents now
        public const string NotNeededTitle = Prefix + "notNeeded.title";
        public const string NotNeededCause = Prefix + "notNeeded.cause";
        public const string NotNeededFix = Prefix + "notNeeded.fix";
        /// <summary>1.3.2 F1: the cause of the university "not needed yet" card: {1} the residents it waits for, {2} the residents now.</summary>
        public const string NotNeededCauseUniversity = Prefix + "notNeeded.causeUniversity";
        /// <summary>1.3.2 F8: "get ready" card (Watch) for a service the city will need soon: {0} the service, {1} residents it waits for, {2} residents now.</summary>
        public const string PrepareTitle = Prefix + "prepare.title";
        public const string PrepareCause = Prefix + "prepare.cause";
        public const string PrepareFix = Prefix + "prepare.fix";
        public const string PrepareStarCause = Prefix + "prepare.causeStar";
        public const string PrepareStarFix = Prefix + "prepare.fixStar";

        // Fixes of "no service" and "shortage", by action
        public const string FixRestore = Prefix + "fix.restore";
        public const string FixStaff = Prefix + "fix.staff";
        public const string FixImprove = Prefix + "fix.improve";
        public const string FixImproveNoExpand = Prefix + "fix.improveNoExpand";
        public const string FixExpand = Prefix + "fix.expand";
        /// <summary>1.3.2 F9: EXPAND is cheaper per place than a new building (Args as <see cref="FixExpand"/>).</summary>
        public const string FixExpandCheaper = Prefix + "fix.expandCheaper";
        public const string FixBuild = Prefix + "fix.build";

        // SPEC v8.5: {3} the small building to replace, {7} blocks of the new one
        public const string FixReplace = Prefix + "fix.replace";
        public const string FixWait = Prefix + "fix.wait";
        // Relief of full buildings at their maximum size. Fix: {0} service, {1} places, {2} blocks.
        // Note: {3} users that move, {4} the building they leave, {5} its usage before (%), {6} after (%), {7} lots covered
        // beyond 400 m, {8} average distance before (m), {9} after (m).
        public const string FixRelief = Prefix + "fix.relief";
        public const string NoteRelief = Prefix + "note.relief";
        public const string NoteStaffFirst = Prefix + "note.staffFirst";

        // SPEC v8.5: {0} capacity to add to a network (consumption × 1.15 − capacity)
        public const string NoteNetworkNeed = Prefix + "note.networkNeed";

        // SPEC v8.5: {0} the networks without a building (water, power, waste)
        public const string NetworksFirstTitle = Prefix + "networksFirst.title";
        public const string NetworksFirstCause = Prefix + "networksFirst.cause";
        public const string NetworksFirstFix = Prefix + "networksFirst.fix";
    }
}
