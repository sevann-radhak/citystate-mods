namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>
    /// Delays a save so a burst of changes (a slider drag, a few clicks) writes the file once (R-08). The save is due
    /// <see cref="Delay"/> seconds after the last change, and never later than <see cref="MaxWait"/> after the first one, so a
    /// long drag still saves. A flush (scene unload, game save, quit) takes the pending save at once. Pure logic: the caller gives the time.
    /// </summary>
    public sealed class SaveDebounce
    {
        public const float Delay = 0.5f;
        public const float MaxWait = 3f;

        private bool pending;
        private float firstAt;
        private float lastAt;

        public bool Pending => pending;

        /// <summary>A change was made: a save is wanted.</summary>
        public void Request(float now)
        {
            if (!pending)
            {
                pending = true;
                firstAt = now;
            }
            lastAt = now;
        }

        /// <summary>True when a save is pending and its time has come.</summary>
        public bool IsDue(float now)
        {
            return pending && (now - lastAt >= Delay || now - firstAt >= MaxWait);
        }

        /// <summary>Takes the pending save: true when there was one (the caller writes the file), and nothing is pending after.</summary>
        public bool Take()
        {
            bool was = pending;
            pending = false;
            return was;
        }
    }
}
