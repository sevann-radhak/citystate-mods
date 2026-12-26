using System;
using System.Runtime.CompilerServices;
using CityChallenges.Core;
using CityChallenges.Logic;

namespace CityChallenges.Game
{
    /// <summary>
    /// Reads the game's statistics history of the city into history samples.
    /// Returns null when the read fails. The caller then tries again next month.
    /// </summary>
    internal static class HistoryReader
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static HistoryBuild Read(int totalMonths, bool withHelp)
        {
            try
            {
                StatsUI stats = StatsUI._;
                if (stats == null) return Fail("the statistics object is null");

                CityStatsHistory history = stats.history;
                int recorded = history.totalRecordedMonths;
                if (recorded < 0 || recorded > CityStatsHistory.MAX_MONTHS)
                    return Fail("the recorded month count is " + recorded);

                float[] data = history.data;
                if (data == null || data.Length < CityStatsHistory.TOTAL_VARIABLES * CityStatsHistory.MAX_MONTHS)
                    return Fail("the history array is too short");

                // The game has no bounds check. Only entries 0 to recorded - 1 are read.
                HistoryBuild build = HistoryBuilder.Build(
                    (variable, entry) => ReadEntry(history, recorded, variable, entry),
                    totalMonths, recorded, withHelp, null);

                Log(build, totalMonths, recorded);
                return build;
            }
            catch (Exception error)
            {
                return Fail("the read failed with " + error.GetType().Name);
            }
        }

        private static float ReadEntry(CityStatsHistory history, int recorded, int variable, int entry)
        {
            if (entry < 0 || entry >= recorded) throw new ArgumentOutOfRangeException("entry");
            return history.GetValue(variable, entry);
        }

        private static HistoryBuild Fail(string reason)
        {
            ModLog.Warning("City Challenges: the history could not be read (" + reason + "). It is tried again next month.");
            return null;
        }

        private static void Log(HistoryBuild build, int totalMonths, int recorded)
        {
            int withPopulation = 0;
            foreach (CitySample sample in build.Samples)
            {
                if (sample.Population > 0) withPopulation++;
            }

            if (build.Samples.Count == 0)
            {
                ModLog.Info("City Challenges history: no months (recorded " + recorded + ", total months " + totalMonths + ").");
                return;
            }

            ModLog.Info("City Challenges history: months " + build.FirstMonth + " to " + build.LastMonth
                + ", " + build.Samples.Count + " samples (" + withPopulation + " with population), recorded " + recorded
                + ", total months " + totalMonths + ".");

            if (build.LastMonth != totalMonths - 1)
                ModLog.Warning("City Challenges history: the last month built is " + build.LastMonth + ", expected " + (totalMonths - 1) + ".");
        }
    }
}
