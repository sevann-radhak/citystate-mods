using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>
    /// Design 2.5: other mods' keys that are the same as one of City Advisor's keys. A press would do both. Pure: the game's
    /// KeyCode values come in as integers.
    /// </summary>
    public static class KeyClash
    {
        /// <summary>
        /// The names of the other mods that use <paramref name="ours"/>, once each, in their order. Keys of City Advisor itself
        /// (<c>Self</c>) never count. Empty when nothing clashes.
        /// </summary>
        public static IReadOnlyList<string> OwnersOf(int ours, IEnumerable<(string Owner, int Key, bool Self)> keys)
        {
            if (keys == null)
            {
                return Array.Empty<string>();
            }

            return keys
                .Where(k => !k.Self && k.Key == ours)
                .Select(k => PatchReport.CleanName(k.Owner))
                .Where(n => n != null)
                .Distinct()
                .ToList();
        }
    }
}
