namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>
    /// Retry policy of a map layer: after an error it retries after 5 s; after 3 errors in a row the layer is hidden
    /// and it retries every 60 s. A success resets it.
    /// </summary>
    public sealed class FailGate
    {
        public const float RetryAfter = 5f;
        public const float RetryHidden = 60f;
        public const int HideAfter = 3;

        private int fails;
        private float nextTry;

        public int Fails => fails;

        public bool CanRun(float now)
        {
            return fails == 0 || now >= nextTry;
        }

        public void Success()
        {
            fails = 0;
            nextTry = 0f;
        }

        /// <summary>Records an error. True when the layer must be hidden (3 errors in a row or more).</summary>
        public bool Fail(float now)
        {
            fails++;
            nextTry = now + (fails >= HideAfter ? RetryHidden : RetryAfter);
            return fails >= HideAfter;
        }
    }
}
