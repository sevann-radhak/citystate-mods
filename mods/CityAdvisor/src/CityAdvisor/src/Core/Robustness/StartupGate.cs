namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>
    /// 1.7.0 A5: the welcome tour and "What's new" wait while another window (the game's or another mod's) is open, so they do not
    /// open on top of it. The wait ends after <see cref="Limit"/> seconds, counted only while no game tool is open. Then it opens anyway.
    /// Pure logic.
    /// </summary>
    public static class StartupGate
    {
        /// <summary>The longest wait, in seconds, counted while no game tool is open.</summary>
        public const float Limit = 30f;

        /// <summary>True when the startup window may open now.</summary>
        public static bool MayOpen(bool otherWindowOpen, float waited) => !otherWindowOpen || waited >= Limit;
    }
}
