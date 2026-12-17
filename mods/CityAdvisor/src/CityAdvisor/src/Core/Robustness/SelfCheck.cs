namespace CityAdvisor.src.Core.Robustness
{
    public enum SelfCheckResult
    {
        /// <summary>Not decided yet (skipped scan, or fewer than 3 passes and fewer than the failing streak).</summary>
        Pending,
        Passed,
        Failed,
    }

    /// <summary>
    /// A check of the mod against the game that runs at every scan. The first scans after a load are ignored (the game
    /// has not computed its alerts yet). It passes after 3 passes in a row and fails after a streak of failures,
    /// so one odd scan never turns a feature off. Once decided it stops.
    /// </summary>
    public sealed class SelfCheck
    {
        private const int PassesNeeded = 3;
        private readonly int failStreak;
        private int skip;
        private int passes;
        private int fails;
        private SelfCheckResult done = SelfCheckResult.Pending;

        public SelfCheck(int skipFirst = 2, int failStreak = 3)
        {
            skip = skipFirst;
            this.failStreak = failStreak;
        }

        public SelfCheckResult Add(bool pass)
        {
            if (done != SelfCheckResult.Pending)
            {
                return done;
            }
            if (skip > 0)
            {
                skip--;
                return SelfCheckResult.Pending;
            }
            if (pass)
            {
                fails = 0;
                passes++;
                if (passes >= PassesNeeded)
                {
                    done = SelfCheckResult.Passed;
                }
            }
            else
            {
                passes = 0;
                fails++;
                if (fails >= failStreak)
                {
                    done = SelfCheckResult.Failed;
                }
            }
            return done;
        }
    }
}
