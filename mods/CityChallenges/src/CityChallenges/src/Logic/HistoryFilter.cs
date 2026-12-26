using System;
using System.Collections.Generic;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>
    /// Some challenges get nothing from the history.
    /// Run it after ChallengeEngine.CheckHistoryOnce and before ProcessMonth.
    /// </summary>
    public static class HistoryFilter
    {
        /// <summary>Challenge ids that never get a medal from the history.</summary>
        public static readonly IReadOnlyList<string> NotFromHistory = new[] { "smalllife" };

        /// <summary>
        /// For each id in NotFromHistory: removes its medal and its counters from the state,
        /// and removes its awards from the list. Returns the same list.
        /// </summary>
        public static List<MedalAward> Apply(CityState state, List<MedalAward> awards)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (awards == null) throw new ArgumentNullException("awards");

            foreach (string id in NotFromHistory)
            {
                state.Medals.Remove(id);
                Array.Clear(state.CountersFor(id), 0, 3);
                awards.RemoveAll(award => award.ChallengeId == id);
            }
            return awards;
        }
    }
}
