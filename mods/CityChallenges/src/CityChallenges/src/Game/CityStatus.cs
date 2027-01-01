using System;
using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Logic;

namespace CityChallenges.Game
{
    /// <summary>
    /// Publishes the status ("citystate.status.v1") and the yearly figures ("citystate.year.v1") of this city on the AppDomain,
    /// under this mod's id. The rows come from <see cref="StatusRules"/> and <see cref="YearRules"/>. Same rules as the
    /// other slots: another type under a key gives nothing; an error or no city gives an empty list (one log line).
    /// </summary>
    internal static class CityStatus
    {
        internal const string StatusKey = "citystate.status.v1";
        internal const string YearKey = "citystate.year.v1";

        private static bool logged;

        /// <summary>At mod load: puts or replaces only the entries of this mod.</summary>
        internal static void Publish()
        {
            PutEntry<Func<IList<IDictionary<string, object>>>>(StatusKey, Status);
            PutEntry<Func<int, int, IList<IDictionary<string, object>>>>(YearKey, Year);
        }

        private static void PutEntry<T>(string key, T function) where T : class
        {
            object existing = AppDomain.CurrentDomain.GetData(key);
            var dictionary = existing as IDictionary<string, T>;
            if (existing != null && dictionary == null)
            {
                ModLog.Warning("City Challenges: '" + key + "' holds another type. This city is not offered there.");
                return;
            }
            if (dictionary == null)
            {
                dictionary = new Dictionary<string, T>();
                AppDomain.CurrentDomain.SetData(key, dictionary);
            }
            dictionary[KeptRules.ModId] = function;
        }

        /// <summary>The rows of the city now. Never throws: no city or an error gives an empty list.</summary>
        internal static IList<IDictionary<string, object>> Status()
        {
            var empty = new List<IDictionary<string, object>>();
            try
            {
                ChallengeRunner runner = ChallengeRunner.Current;
                CityRun run = runner == null ? null : runner.Run;
                RewardsState paths = runner == null ? null : runner.PathState;
                if (run == null || paths == null) return empty;

                bool benefits = (CityChallengesMod.Settings ?? new ModSettings()).benefits;
                return StatusRules.Rows(paths, run.State, CityChallengesMod.Wonders, CityChallengesMod.Levels, ModTexts.Table,
                    ModTexts.Get(TextKeys.ModName), benefits, runner.PathPercentNow(), PathGame.TotalMonths(), PlaceOf);
            }
            catch (Exception error)
            {
                LogOnce("City status", error);
                return empty;
            }
        }

        /// <summary>The place (x, y, z) of the first object of a monument in the city, or null. Quiet: it runs at each call.</summary>
        private static float[] PlaceOf(string id)
        {
            DataManager data = DataManager._;
            if (data == null || data.allProps == null) return null;
            string key = WonderSlabs.ContentId(id);
            foreach (PropEntry entry in data.allProps)
            {
                if (entry.data.contentID != key) continue;
                var at = entry.data.position;
                return new[] { at.x, at.y, at.z };
            }
            return null;
        }

        /// <summary>The yearly rows for the months first to last (both included). Never throws.</summary>
        internal static IList<IDictionary<string, object>> Year(int first, int last)
        {
            var empty = new List<IDictionary<string, object>>();
            try
            {
                ChallengeRunner runner = ChallengeRunner.Current;
                CityRun run = runner == null ? null : runner.Run;
                RewardsState paths = runner == null ? null : runner.PathState;
                if (run == null || paths == null) return empty;

                return YearRules.Rows(paths, run.State, ModTexts.Table, first, last);
            }
            catch (Exception error)
            {
                LogOnce("City year figures", error);
                return empty;
            }
        }

        private static void LogOnce(string what, Exception error)
        {
            if (logged) return;
            logged = true;
            ModLog.Error(what, error);
        }
    }
}
