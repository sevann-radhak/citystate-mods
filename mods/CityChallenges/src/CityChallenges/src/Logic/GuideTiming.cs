namespace CityChallenges.Logic
{
    /// <summary>
    /// Decides when the welcome guide may open: the city must be on screen, with no other window, for 4 seconds in a row.
    /// If the condition breaks, the wait starts again. Pure rules: the caller passes the time and the condition each frame.
    /// </summary>
    public sealed class GuideTiming
    {
        /// <summary>Seconds the condition must hold before the guide opens.</summary>
        public const float WaitSeconds = 4f;

        private bool waiting;
        private float since;

        /// <summary>
        /// Called each frame. Returns true once the condition has held for WaitSeconds. It keeps returning true
        /// until the condition breaks or Reset is called, so the caller must stop calling it after it opens the guide.
        /// </summary>
        public bool Step(float now, bool canOpen)
        {
            if (!canOpen)
            {
                waiting = false;
                return false;
            }
            if (!waiting)
            {
                waiting = true;
                since = now;
            }
            return now - since >= WaitSeconds;
        }

        /// <summary>Starts the wait again from the next call.</summary>
        public void Reset()
        {
            waiting = false;
        }
    }
}
