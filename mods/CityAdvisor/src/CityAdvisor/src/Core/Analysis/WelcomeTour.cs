namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// The step of the welcome tour: five short steps, first to last, 30 seconds at most (see TutorialTime). Pure logic: the window reads it.
    /// Next on the last step returns false: the tour is finished.
    /// </summary>
    public sealed class WelcomeTour
    {
        public const int StepCount = 5;

        /// <summary>0 .. StepCount - 1.</summary>
        public int Step { get; private set; }

        public bool IsFirst => Step == 0;

        public bool IsLast => Step == StepCount - 1;

        public void Restart() => Step = 0;

        /// <summary>Clamps to 0 .. StepCount - 1.</summary>
        public void GoTo(int step)
        {
            Step = System.Math.Max(0, System.Math.Min(StepCount - 1, step));
        }

        /// <summary>True when it moved; false on the last step (= finished).</summary>
        public bool Next()
        {
            if (IsLast)
            {
                return false;
            }

            Step++;
            return true;
        }

        /// <summary>True when it moved; false on the first step.</summary>
        public bool Back()
        {
            if (IsFirst)
            {
                return false;
            }

            Step--;
            return true;
        }
    }
}
