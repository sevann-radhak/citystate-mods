using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>2.3.0 §6.2: the numbers of the stops of a line, found by their streets.</summary>
    public static class StopNumbers
    {
        /// <summary>
        /// The numbers (from 1) of two stops that follow each other on the line, found by their streets. Null when they are not clear.
        /// </summary>
        public static (int From, int To)? Between(IReadOnlyList<int> stopRoads, int fromRoad, int toRoad)
        {
            if (stopRoads == null || stopRoads.Count < 2)
            {
                return null;
            }
            (int, int)? found = null;
            for (int i = 0; i < stopRoads.Count; i++)
            {
                int next = (i + 1) % stopRoads.Count;
                if (stopRoads[i] == fromRoad && stopRoads[next] == toRoad)
                {
                    if (found != null)
                    {
                        return null;   // Two places fit: no number is better than a wrong one
                    }
                    found = (i + 1, next + 1);
                }
            }
            return found;
        }
    }
}
