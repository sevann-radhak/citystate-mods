namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>
    /// CD3m: when a panel refresh that came with a new scan is due. A change waits PanelScanRefresh seconds after the last draw,
    /// and an unchanged panel waits PanelForcedRefresh. Pure.
    /// </summary>
    public static class PanelRefresh
    {
        public static bool IsDue(bool changed, float refreshedAt, float now, float changedPause, float forcedPause)
        {
            return now - refreshedAt >= (changed ? changedPause : forcedPause);
        }

        /// <summary>The time at which the refresh is due.</summary>
        public static float DueAt(bool changed, float refreshedAt, float changedPause, float forcedPause)
        {
            return refreshedAt + (changed ? changedPause : forcedPause);
        }
    }
}
