namespace FireDepartment.Core
{
    /// <summary>Where a lot stands, as the game says it: a free lot, a building in work, a ready one or an abandoned one.</summary>
    internal enum LotStage { Empty, InWork, Ready, Abandoned }

    /// <summary>
    /// Why the fire safety panel has no card for a building that the player clicked. Without a line that says why, a click on such a
    /// building looks like a fault of the mod.
    /// </summary>
    internal static class NoCardRules
    {
        /// <summary>The text key of the reason, or null for a building that gets a card.</summary>
        internal static string Why(LotStage stage, bool service, bool publicService, bool publicBurns, bool landmarkOff = false)
        {
            if (stage == LotStage.Empty) return "fd_nocard_empty";
            if (stage == LotStage.InWork) return "fd_nocard_unfinished";
            if (stage == LotStage.Abandoned) return "fd_nocard_abandoned";
            if (landmarkOff) return "fd_nocard_landmark_off";
            if (!service) return null;
            if (!publicService) return "fd_nocard_service";
            return publicBurns ? null : "fd_nocard_public_off";
        }
    }
}
