using System;
using System.Collections.Generic;

namespace CityChallenges.Core
{
    /// <summary>
    /// The protection of landmarks for other mods. Key "citystate.keep.v1" in AppDomain.CurrentDomain: a dictionary
    /// from mod id to a function "is lot index N protected". Pure code: no game types.
    /// </summary>
    public static class KeptRules
    {
        /// <summary>The key in AppDomain.CurrentDomain.</summary>
        public const string Key = "citystate.keep.v1";

        /// <summary>The mod id of City Challenges, the entry of its dictionary.</summary>
        public const string ModId = "6ba638cea7dc4cdfa67d78b2cd7eabe2";

        /// <summary>
        /// The dictionary of the key. An empty slot gives a new dictionary, and created is true: the caller stores it.
        /// Null when the slot holds another type.
        /// </summary>
        public static IDictionary<string, Func<int, bool>> DictionaryOf(object existing, out bool created)
        {
            created = false;
            if (existing == null)
            {
                created = true;
                return new Dictionary<string, Func<int, bool>>();
            }
            return existing as IDictionary<string, Func<int, bool>>;
        }

        /// <summary>
        /// True when a landmark record of the city has a lot that matches lot index N. A record has its lot while it
        /// is built too, so the works are protected. No state (no city, or no path state) gives false.
        /// </summary>
        public static bool IsKept(RewardsState state, int index, Func<LandmarkLot, int, bool> lotMatches)
        {
            if (state == null || state.Wonders == null || lotMatches == null) return false;
            foreach (WonderRecord record in state.Wonders)
            {
                if (record == null || record.Lot == null) continue;
                if (lotMatches(record.Lot, index)) return true;
            }
            return false;
        }
    }
}
