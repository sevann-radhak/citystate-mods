namespace FireDepartment.Core
{
    /// <summary>
    /// Rules for public buildings (school, hospital, police station). A fire can damage them and they are
    /// repaired, but they are never lost, and a fire never jumps to them.
    /// </summary>
    public static class PublicBuildings
    {
        /// <summary>True for a public building.</summary>
        public static bool IsPublic(BuildingKind kind) => kind == BuildingKind.Public;

        /// <summary>
        /// True when a building of this kind can be lost (burn down). Public buildings are never lost: they are damaged.
        /// </summary>
        public static bool CanBeLost(BuildingKind kind) => !IsPublic(kind);

        /// <summary>
        /// Outcome of a fire at a building. A public building that would be lost is damaged instead.
        /// Saved and damaged stay as they are; so does the outcome of every private building.
        /// </summary>
        public static FireOutcome Outcome(BuildingKind kind, FireOutcome outcome)
        {
            return outcome == FireOutcome.Lost && !CanBeLost(kind) ? FireOutcome.Damaged : outcome;
        }

        /// <summary>
        /// True when a fire may jump to a building of this kind. Public buildings are never a target:
        /// a fire can still jump from them to a private building.
        /// </summary>
        public static bool IsSpreadTarget(BuildingKind kind) => !IsPublic(kind);
    }
}
