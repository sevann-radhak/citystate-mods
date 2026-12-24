using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>
    /// 1.8.1: the notice at the start of a city when another mod uses a key of City Advisor. Each set of shared keys is shown once.
    /// Pure logic.
    /// </summary>
    public static class KeyNotice
    {
        /// <summary>A game tool can close the notice this many times in a session. Then it waits for the next start.</summary>
        public const int MaxInterrupts = 2;

        /// <summary>The shared keys as one text, always in the same order: "F6=Fire It|F9=Other". Null when no key is shared.</summary>
        public static string Signature(IEnumerable<(string Key, string Owner)> clashes)
        {
            List<string> parts = (clashes ?? Enumerable.Empty<(string Key, string Owner)>())
                .Select(c => c.Key + "=" + c.Owner)
                .Distinct()
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToList();
            return parts.Count == 0 ? null : string.Join("|", parts);
        }

        /// <summary>True when the notice must open: a key is shared, and the player has not closed the notice of this same set.</summary>
        public static bool ShouldShow(string signature, string seen, int interrupts)
        {
            return signature != null && signature != seen && interrupts <= MaxInterrupts;
        }
    }
}
