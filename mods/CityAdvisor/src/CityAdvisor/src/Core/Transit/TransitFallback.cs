using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// 1.7.0 A2: what a transit analysis keeps of a line whose read failed. The line of the last analysis stands in for it, for up to
    /// <see cref="MaxFailures"/> analyses in a row; then it is dropped. A line that is gone from the game is in neither list, so it
    /// is forgotten at once and its follow-up closes. Pure logic.
    /// </summary>
    public sealed class TransitFallback
    {
        /// <summary>Failed analyses in a row after which the old line is dropped.</summary>
        public const int MaxFailures = 3;

        private readonly Dictionary<int, int> failures = new();

        /// <summary>
        /// Joins the lines read now with the kept lines of the last analysis. <paramref name="read"/>: the complete lines read now.
        /// <paramref name="failedIds"/>: the lines whose read failed now. <paramref name="previous"/>: the lines of the last analysis.
        /// <paramref name="sourceFailed"/>: the whole source failed now. <paramref name="unread"/> is true when a line or the source
        /// failed now: the caller must not use the lines' routes as new, and must not close follow-ups from them (R1).
        /// </summary>
        public IReadOnlyList<TransitLine> Merge(IReadOnlyList<TransitLine> read, IReadOnlyCollection<int> failedIds,
            IReadOnlyList<TransitLine> previous, bool sourceFailed, out bool unread)
        {
            List<TransitLine> result = new(read ?? Array.Empty<TransitLine>());
            HashSet<int> readIds = new(result.Select(l => l.Id));
            HashSet<int> failed = new(failedIds ?? Array.Empty<int>());
            unread = sourceFailed || failed.Count > 0;

            foreach (int id in readIds)
            {
                _ = failures.Remove(id);
            }

            if (previous != null)
            {
                foreach (TransitLine old in previous)
                {
                    if (!failed.Contains(old.Id) || readIds.Contains(old.Id))
                    {
                        continue;
                    }
                    int count = (failures.TryGetValue(old.Id, out int c) ? c : 0) + 1;
                    failures[old.Id] = count;
                    if (count < MaxFailures)
                    {
                        result.Add(old);
                    }
                    else
                    {
                        _ = failures.Remove(old.Id);   // Three in a row: the old line is dropped, and the next failure starts again
                    }
                }
            }

            // A line that is neither read nor failed is gone from the game: nothing to count any more.
            foreach (int id in failures.Keys.Where(k => !readIds.Contains(k) && !failed.Contains(k)).ToList())
            {
                _ = failures.Remove(id);
            }
            return result;
        }
    }
}
