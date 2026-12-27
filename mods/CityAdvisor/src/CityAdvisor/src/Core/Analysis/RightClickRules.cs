namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>2.2.1: when a right click closes the City Advisor window. Pure rules, no Unity.</summary>
    public static class RightClickRules
    {
        /// <summary>The right click that closes a game tool must not close the window that comes back with it.</summary>
        public const int AfterToolFrames = 10;

        /// <summary>
        /// True when this right click closes the window: nothing else was cleared by it (<paramref name="stepDone"/> false), it is a
        /// click and not a drag (<paramref name="isClick"/>), no game tool was open for the last <see cref="AfterToolFrames"/> frames,
        /// the window is visible, and no other window of this mod is open.
        /// </summary>
        public static bool ClosesWindow(bool stepDone, bool isClick, int framesSinceBusy, bool windowVisible, bool otherModWindow)
        {
            return !stepDone && isClick && framesSinceBusy > AfterToolFrames && windowVisible && !otherModWindow;
        }
    }
}
