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
    /// 2.2.1: with a pass number, a whole pass of the game counts as one scan. The game writes its numbers once per pass, so while
    /// it is paused or slow every scan sees the same old number: that is one observation, not a streak.
    /// </summary>
    public sealed class SelfCheck
    {
        private const int PassesNeeded = 3;
        private readonly int failStreak;
        private int skip;
        private int passes;
        private int fails;
        private SelfCheckResult done = SelfCheckResult.Pending;
        private int? openPass;
        private bool openAgrees;

        public SelfCheck(int skipFirst = 2, int failStreak = 3)
        {
            skip = skipFirst;
            this.failStreak = failStreak;
        }

        /// <summary>
        /// One scan made during the game's pass <paramref name="gamePass"/>. The pass counts once, when a scan of another pass arrives,
        /// and it agrees when any of its scans agreed: a wrong formula never agrees, an old number does as soon as the game writes it again.
        /// Null (the game's counter was not read): each scan counts, as before 2.2.1.
        /// </summary>
        public SelfCheckResult Add(int? gamePass, bool agrees)
        {
            if (gamePass == null)
            {
                return Add(agrees);
            }
            if (openPass == gamePass)
            {
                openAgrees |= agrees;
                return done;
            }

            SelfCheckResult result = openPass == null ? done : Add(openAgrees);
            openPass = gamePass;
            openAgrees = agrees;
            return result;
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
