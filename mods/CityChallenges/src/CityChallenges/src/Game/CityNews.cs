using System;
using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Logic;

namespace CityChallenges.Game
{
    /// <summary>
    /// Publishes the city news (key "citystate.events.v1") on the AppDomain, under this mod's id. The lines come from
    /// <see cref="NewsRules"/>. Same rules as the landmark protection: one entry of this mod, another type under the key
    /// gives nothing, and an error gives an empty list (one log line).
    /// </summary>
    internal static class CityNews
    {
        private static bool logged;

        /// <summary>At mod load: puts or replaces only the entry of this mod.</summary>
        internal static void Publish()
        {
            object existing = AppDomain.CurrentDomain.GetData(NewsRules.Key);
            var dictionary = existing as IDictionary<string, Func<int, int, IList<IDictionary<string, object>>>>;
            if (existing != null && dictionary == null)
            {
                ModLog.Warning("City Challenges: '" + NewsRules.Key + "' holds another type. The city news is not offered.");
                return;
            }
            if (dictionary == null)
            {
                dictionary = new Dictionary<string, Func<int, int, IList<IDictionary<string, object>>>>();
                AppDomain.CurrentDomain.SetData(NewsRules.Key, dictionary);
            }
            dictionary[KeptRules.ModId] = Lines;
        }

        /// <summary>The lines of the months first to last (both included). Never throws: no city or an error gives an empty list.</summary>
        internal static IList<IDictionary<string, object>> Lines(int first, int last)
        {
            var empty = new List<IDictionary<string, object>>();
            try
            {
                ChallengeRunner runner = ChallengeRunner.Current;
                CityRun run = runner == null ? null : runner.Run;
                RewardsState paths = runner == null ? null : runner.PathState;
                if (run == null || paths == null) return empty;

                int now = PathGame.TotalMonths();
                if (now < 0) return empty;

                bool benefits = (CityChallengesMod.Settings ?? new ModSettings()).benefits;
                return NewsRules.Build(run.State, paths, CityChallengesMod.Wonders, CityChallengesMod.Levels,
                    ModTexts.Table, now, first, last, benefits);
            }
            catch (Exception error)
            {
                if (!logged)
                {
                    logged = true;
                    ModLog.Error("City news", error);
                }
                return empty;
            }
        }
    }
}
