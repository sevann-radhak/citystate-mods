using System.Collections.Generic;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>The first call of a key passes; after it at most one per 60 s, with the number of calls skipped.</summary>
    public sealed class LogLimiter
    {
        public const float Interval = 60f;

        private readonly Dictionary<string, (float Last, int Skipped)> state = new();

        public bool Allow(string key, float now, out int skipped)
        {
            if (!state.TryGetValue(key, out var s))
            {
                state[key] = (now, 0);
                skipped = 0;
                return true;
            }
            if (now - s.Last >= Interval)
            {
                skipped = s.Skipped;
                state[key] = (now, 0);
                return true;
            }
            state[key] = (s.Last, s.Skipped + 1);
            skipped = 0;
            return false;
        }
    }
}
