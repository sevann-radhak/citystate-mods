using System;
using System.Collections.Generic;
using CityChallenges.Core;

namespace CityChallenges.Game
{
    /// <summary>
    /// Publishes the landmark protection of KeptRules on the AppDomain. The other mod reads it at each fire.
    /// Errors go to the log: one line for a wrong type, one line for the first error of a check.
    /// </summary>
    internal static class KeptLandmarks
    {
        private static bool logged;

        /// <summary>At mod load: puts or replaces only the entry of this mod. Another type under the key: nothing.</summary>
        internal static void Publish()
        {
            object existing = AppDomain.CurrentDomain.GetData(KeptRules.Key);
            bool created;
            IDictionary<string, Func<int, bool>> dictionary = KeptRules.DictionaryOf(existing, out created);
            if (dictionary == null)
            {
                ModLog.Warning("City Challenges: '" + KeptRules.Key + "' holds another type. Landmarks are not protected from fire.");
                return;
            }
            if (created) AppDomain.CurrentDomain.SetData(KeptRules.Key, dictionary);
            dictionary[KeptRules.ModId] = IsKept;
        }

        /// <summary>Is lot index N a landmark of the city? Never throws: no city or an error gives false.</summary>
        private static bool IsKept(int index)
        {
            try
            {
                RewardsState state = ChallengeRunner.Current == null ? null : ChallengeRunner.Current.PathState;
                return KeptRules.IsKept(state, index, LotIs);
            }
            catch (Exception error)
            {
                if (!logged)
                {
                    logged = true;
                    ModLog.Error("Landmark protection", error);
                }
                return false;
            }
        }

        /// <summary>The same matching as the landmark code: index, place within 1 m and kind, see Landmarks.Find.</summary>
        private static bool LotIs(LandmarkLot lot, int index)
        {
            LotUnit found = Landmarks.Find(lot);
            LotUnit[] lots = LotManager.lots;
            return found != null && lots != null && index >= 0 && index < lots.Length && lots[index] == found;
        }
    }
}
